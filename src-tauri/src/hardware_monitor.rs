use serde_json::Value;
use std::sync::{Arc, Mutex};
use std::thread::JoinHandle;
use tauri::{Emitter, State};

pub const STATUS_EVENT: &str = "hardware-monitor-status";
pub const ERROR_EVENT: &str = "hardware-monitor-error";

#[derive(Default)]
pub struct HardwareMonitorState {
    runtime: Arc<Mutex<MonitorRuntime>>,
}

#[derive(Default)]
struct MonitorRuntime {
    started: bool,
    reader: Option<JoinHandle<()>>,
    stop_requested: Option<Arc<std::sync::atomic::AtomicBool>>,
}

#[tauri::command]
pub async fn start_hardware_monitor(
    app: tauri::AppHandle,
    state: State<'_, HardwareMonitorState>,
) -> Result<(), String> {
    let runtime = Arc::clone(&state.runtime);
    tauri::async_runtime::spawn_blocking(move || start_monitoring(app, runtime))
        .await
        .map_err(|error| format!("硬件监控启动任务失败：{error}"))?
}

#[tauri::command]
pub async fn stop_hardware_monitor(state: State<'_, HardwareMonitorState>) -> Result<(), String> {
    let runtime = Arc::clone(&state.runtime);
    tauri::async_runtime::spawn_blocking(move || stop_monitoring(&runtime))
        .await
        .map_err(|error| format!("硬件监控停止任务失败：{error}"))?
}

pub fn cleanup_on_exit(state: &HardwareMonitorState) -> Result<(), String> {
    stop_monitoring(&state.runtime)
}

fn parse_snapshot_line(line: &str) -> Result<Value, String> {
    let snapshot: Value = serde_json::from_str(line)
        .map_err(|error| format!("LHM snapshot JSON 解析失败：{error}"))?;

    if !snapshot.is_object() || snapshot["schemaVersion"].as_u64() != Some(1) {
        return Err("LHM snapshot 格式不受支持（需要 schemaVersion=1 对象）".to_string());
    }

    Ok(snapshot)
}

fn ensure_pipe_server_pid(expected: u32, actual: u32) -> Result<(), String> {
    if expected == actual {
        Ok(())
    } else {
        Err(format!(
            "命名管道服务端 PID 不匹配（期望 {expected}，实际 {actual}）"
        ))
    }
}

const MAX_SNAPSHOT_LINE_BYTES: usize = 1024 * 1024;

fn read_bounded_line<R: std::io::BufRead>(
    reader: &mut R,
    max_bytes: usize,
) -> std::io::Result<Option<Vec<u8>>> {
    let mut line = Vec::new();
    loop {
        let available = reader.fill_buf()?;
        if available.is_empty() {
            return if line.is_empty() {
                Ok(None)
            } else {
                Ok(Some(line))
            };
        }

        let newline = available.iter().position(|byte| *byte == b'\n');
        let chunk_length = newline.unwrap_or(available.len());
        if line.len().saturating_add(chunk_length) > max_bytes {
            return Err(std::io::Error::new(
                std::io::ErrorKind::InvalidData,
                "LHM snapshot line exceeds the maximum size",
            ));
        }

        line.extend_from_slice(&available[..chunk_length]);
        reader.consume(chunk_length + usize::from(newline.is_some()));
        if newline.is_some() {
            if line.last() == Some(&b'\r') {
                line.pop();
            }
            return Ok(Some(line));
        }
    }
}

#[cfg(windows)]
fn start_monitoring(
    app: tauri::AppHandle,
    runtime: Arc<Mutex<MonitorRuntime>>,
) -> Result<(), String> {
    use std::fs::OpenOptions;
    use std::io::BufReader;
    use std::sync::atomic::{AtomicBool, Ordering};
    use std::time::{Duration, Instant};

    const PIPE_PATH: &str = r"\\.\pipe\QjMemoryHardwareMonitor";
    const PIPE_CONNECT_TIMEOUT: Duration = Duration::from_secs(15);

    let mut session = runtime
        .lock()
        .map_err(|_| "硬件监控状态锁已损坏".to_string())?;
    if session.started {
        return Ok(());
    }

    windows_service::start_service()?;
    let expected_service_pid = windows_service::service_process_id()?;

    let deadline = Instant::now() + PIPE_CONNECT_TIMEOUT;
    let pipe = loop {
        match OpenOptions::new().read(true).open(PIPE_PATH) {
            Ok(pipe) => {
                let actual_server_pid = match pipe_server_process_id(&pipe) {
                    Ok(pid) => pid,
                    Err(error) => {
                        drop(pipe);
                        return Err(format!("验证硬件监控命名管道服务端失败：{error}"));
                    }
                };
                if let Err(error) = ensure_pipe_server_pid(expected_service_pid, actual_server_pid)
                {
                    drop(pipe);
                    return Err(format!("拒绝连接非服务进程创建的硬件监控命名管道：{error}"));
                }
                break pipe;
            }
            Err(error) if matches!(error.raw_os_error(), Some(2 | 231)) => {
                if Instant::now() >= deadline {
                    let stop_error = windows_service::stop_service().err();
                    let detail = match stop_error {
                        Some(stop_error) => format!("；尝试停止服务也失败：{stop_error}"),
                        None => String::new(),
                    };
                    return Err(format!("等待硬件监控命名管道超时{detail}"));
                }
                std::thread::sleep(Duration::from_millis(200));
            }
            Err(error) => {
                let stop_error = windows_service::stop_service().err();
                let detail = match stop_error {
                    Some(stop_error) => format!("；尝试停止服务也失败：{stop_error}"),
                    None => String::new(),
                };
                return Err(format!("连接硬件监控命名管道失败：{error}{detail}"));
            }
        }
    };

    let stop_requested = Arc::new(AtomicBool::new(false));
    let reader_stop = Arc::clone(&stop_requested);
    let runtime_weak = Arc::downgrade(&runtime);
    let reader = match std::thread::Builder::new()
        .name("qj-hardware-monitor-pipe".to_string())
        .spawn(move || {
            let mut reader = BufReader::new(pipe);
            loop {
                if reader_stop.load(Ordering::Acquire) {
                    break;
                }

                let line = match read_bounded_line(&mut reader, MAX_SNAPSHOT_LINE_BYTES) {
                    Ok(Some(line)) => line,
                    Ok(None) => break,
                    Err(error) => {
                        if !reader_stop.load(Ordering::Acquire) {
                            let _ = app.emit(ERROR_EVENT, format!("读取硬件监控管道失败：{error}"));
                        }
                        break;
                    }
                };
                if line.iter().all(|byte| byte.is_ascii_whitespace()) {
                    continue;
                }

                let line = match String::from_utf8(line) {
                    Ok(line) => line,
                    Err(error) => {
                        let _ =
                            app.emit(ERROR_EVENT, format!("硬件监控管道包含无效 UTF-8：{error}"));
                        break;
                    }
                };
                match parse_snapshot_line(&line) {
                    Ok(snapshot) => {
                        let _ = app.emit(STATUS_EVENT, snapshot);
                    }
                    Err(error) => {
                        let _ = app.emit(ERROR_EVENT, error);
                    }
                }
            }

            if !reader_stop.load(Ordering::Acquire) {
                let _ = app.emit(ERROR_EVENT, "硬件监控服务的数据流已结束".to_string());
            }

            if let Some(runtime) = runtime_weak.upgrade() {
                if let Ok(mut session) = runtime.lock() {
                    session.started = false;
                    session.stop_requested = None;
                    session.reader = None;
                }
            }
        }) {
        Ok(reader) => reader,
        Err(error) => {
            let stop_error = windows_service::stop_service().err();
            let detail = match stop_error {
                Some(stop_error) => format!("；尝试停止服务也失败：{stop_error}"),
                None => String::new(),
            };
            return Err(format!("创建硬件监控读取线程失败：{error}{detail}"));
        }
    };

    session.started = true;
    session.stop_requested = Some(stop_requested);
    session.reader = Some(reader);
    Ok(())
}

#[cfg(windows)]
fn pipe_server_process_id(pipe: &std::fs::File) -> Result<u32, String> {
    use std::os::windows::io::AsRawHandle;
    use windows_sys::Win32::Foundation::{GetLastError, HANDLE};
    use windows_sys::Win32::System::Pipes::GetNamedPipeServerProcessId;

    let mut process_id = 0;
    if unsafe { GetNamedPipeServerProcessId(pipe.as_raw_handle() as HANDLE, &mut process_id) } == 0
    {
        let code = unsafe { GetLastError() };
        return Err(format!(
            "读取命名管道服务端进程失败：{} (Windows error {code})",
            std::io::Error::from_raw_os_error(code as i32)
        ));
    }
    Ok(process_id)
}

#[cfg(not(windows))]
fn start_monitoring(
    _app: tauri::AppHandle,
    _runtime: Arc<Mutex<MonitorRuntime>>,
) -> Result<(), String> {
    Err("LibreHardwareMonitor Windows 服务只支持 Windows。".to_string())
}

fn stop_monitoring(runtime: &Arc<Mutex<MonitorRuntime>>) -> Result<(), String> {
    let (reader, stop_requested) = {
        let mut session = runtime
            .lock()
            .map_err(|_| "硬件监控状态锁已损坏".to_string())?;
        if !session.started && session.reader.is_none() {
            return Ok(());
        }
        session.started = false;
        (session.reader.take(), session.stop_requested.take())
    };

    if let Some(stop_requested) = stop_requested {
        stop_requested.store(true, std::sync::atomic::Ordering::Release);
    }

    let stop_result = stop_service_platform();
    if stop_result.is_ok() {
        if let Some(reader) = reader {
            reader
                .join()
                .map_err(|_| "硬件监控读取线程异常退出".to_string())?;
        }
    }

    stop_result
}

#[cfg(windows)]
fn stop_service_platform() -> Result<(), String> {
    windows_service::stop_service()
}

#[cfg(not(windows))]
fn stop_service_platform() -> Result<(), String> {
    Ok(())
}

#[cfg(windows)]
mod windows_service {
    use std::iter::once;
    use std::ptr::null;
    use std::thread;
    use std::time::{Duration, Instant};
    use windows_sys::Win32::Foundation::{
        ERROR_SERVICE_ALREADY_RUNNING, ERROR_SERVICE_DOES_NOT_EXIST, ERROR_SERVICE_NOT_ACTIVE,
        GetLastError,
    };
    use windows_sys::Win32::System::Services::{
        CloseServiceHandle, ControlService, OpenSCManagerW, OpenServiceW, QueryServiceStatus,
        QueryServiceStatusEx, SC_HANDLE, SC_MANAGER_CONNECT, SC_STATUS_PROCESS_INFO,
        SERVICE_CONTROL_STOP, SERVICE_QUERY_STATUS, SERVICE_RUNNING, SERVICE_START,
        SERVICE_START_PENDING, SERVICE_STATUS, SERVICE_STATUS_PROCESS, SERVICE_STOP,
        SERVICE_STOP_PENDING, SERVICE_STOPPED, StartServiceW,
    };

    const SERVICE_NAME: &str = "QJMemoryHardwareMonitor";
    const SERVICE_WAIT_TIMEOUT: Duration = Duration::from_secs(15);
    const SERVICE_POLL_INTERVAL: Duration = Duration::from_millis(200);

    struct ServiceHandles {
        manager: SC_HANDLE,
        service: SC_HANDLE,
    }

    impl Drop for ServiceHandles {
        fn drop(&mut self) {
            unsafe {
                CloseServiceHandle(self.service);
                CloseServiceHandle(self.manager);
            }
        }
    }

    fn open_service(access: u32) -> Result<ServiceHandles, (u32, String)> {
        let service_name: Vec<u16> = SERVICE_NAME.encode_utf16().chain(once(0)).collect();
        let manager = unsafe { OpenSCManagerW(null(), null(), SC_MANAGER_CONNECT) };
        if manager.is_null() {
            let code = unsafe { GetLastError() };
            return Err((
                code,
                format_windows_error("连接 Windows 服务管理器失败", code),
            ));
        }

        let service = unsafe { OpenServiceW(manager, service_name.as_ptr(), access) };
        if service.is_null() {
            let code = unsafe { GetLastError() };
            unsafe { CloseServiceHandle(manager) };
            return Err((code, format_windows_error("打开硬件监控服务失败", code)));
        }

        Ok(ServiceHandles { manager, service })
    }

    fn query_state(service: SC_HANDLE) -> Result<u32, String> {
        let mut status = SERVICE_STATUS::default();
        if unsafe { QueryServiceStatus(service, &mut status) } == 0 {
            let code = unsafe { GetLastError() };
            return Err(format_windows_error("查询硬件监控服务状态失败", code));
        }
        Ok(status.dwCurrentState)
    }

    fn wait_for_state(service: SC_HANDLE, expected: u32, operation: &str) -> Result<(), String> {
        let deadline = Instant::now() + SERVICE_WAIT_TIMEOUT;
        loop {
            if query_state(service)? == expected {
                return Ok(());
            }
            if Instant::now() >= deadline {
                return Err(format!("等待硬件监控服务{operation}超时"));
            }
            thread::sleep(SERVICE_POLL_INTERVAL);
        }
    }

    pub(super) fn service_process_id() -> Result<u32, String> {
        let handles = open_service(SERVICE_QUERY_STATUS).map_err(|(_, error)| error)?;
        let mut status = SERVICE_STATUS_PROCESS::default();
        let mut bytes_needed = 0;
        let result = unsafe {
            QueryServiceStatusEx(
                handles.service,
                SC_STATUS_PROCESS_INFO,
                (&mut status as *mut SERVICE_STATUS_PROCESS).cast(),
                std::mem::size_of::<SERVICE_STATUS_PROCESS>() as u32,
                &mut bytes_needed,
            )
        };
        if result == 0 {
            let code = unsafe { GetLastError() };
            return Err(format_windows_error("读取硬件监控服务进程失败", code));
        }
        if status.dwCurrentState != SERVICE_RUNNING || status.dwProcessId == 0 {
            return Err("硬件监控服务没有可验证的运行进程".to_string());
        }
        Ok(status.dwProcessId)
    }

    pub(super) fn start_service() -> Result<(), String> {
        let handles =
            open_service(SERVICE_QUERY_STATUS | SERVICE_START).map_err(|(code, error)| {
                if code == ERROR_SERVICE_DOES_NOT_EXIST {
                    "硬件监控服务尚未安装；请先完成 NSIS 服务安装步骤。".to_string()
                } else {
                    error
                }
            })?;

        match query_state(handles.service)? {
            SERVICE_RUNNING => return Ok(()),
            SERVICE_START_PENDING => {
                return wait_for_state(handles.service, SERVICE_RUNNING, "启动");
            }
            SERVICE_STOP_PENDING => wait_for_state(handles.service, SERVICE_STOPPED, "停止")?,
            _ => {}
        }

        if unsafe { StartServiceW(handles.service, 0, null()) } == 0 {
            let code = unsafe { GetLastError() };
            if code != ERROR_SERVICE_ALREADY_RUNNING {
                return Err(format_windows_error("启动硬件监控服务失败", code));
            }
        }

        wait_for_state(handles.service, SERVICE_RUNNING, "启动")
    }

    pub(super) fn stop_service() -> Result<(), String> {
        let handles = match open_service(SERVICE_QUERY_STATUS | SERVICE_STOP) {
            Ok(handles) => handles,
            Err((ERROR_SERVICE_DOES_NOT_EXIST, _)) => return Ok(()),
            Err((_, error)) => return Err(error),
        };

        match query_state(handles.service)? {
            SERVICE_STOPPED => return Ok(()),
            SERVICE_STOP_PENDING => {
                return wait_for_state(handles.service, SERVICE_STOPPED, "停止");
            }
            _ => {}
        }

        let mut status = SERVICE_STATUS::default();
        if unsafe { ControlService(handles.service, SERVICE_CONTROL_STOP, &mut status) } == 0 {
            let code = unsafe { GetLastError() };
            if code == ERROR_SERVICE_NOT_ACTIVE {
                return Ok(());
            }
            return Err(format_windows_error("停止硬件监控服务失败", code));
        }

        wait_for_state(handles.service, SERVICE_STOPPED, "停止")
    }

    fn format_windows_error(action: &str, code: u32) -> String {
        let detail = std::io::Error::from_raw_os_error(code as i32);
        format!("{action}：{detail} (Windows error {code})")
    }
}

#[cfg(not(windows))]
mod windows_service {
    pub(super) fn start_service() -> Result<(), String> {
        Err("LibreHardwareMonitor Windows 服务只支持 Windows。".to_string())
    }

    pub(super) fn stop_service() -> Result<(), String> {
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::{ensure_pipe_server_pid, parse_snapshot_line, read_bounded_line};

    #[test]
    fn parses_a_version_one_hardware_snapshot() {
        let parsed = parse_snapshot_line(
            r#"{"schemaVersion":1,"capturedAt":"2026-12-03T00:00:00Z","pawnIo":{"installed":true},"hardware":[]}"#,
        )
        .expect("valid hardware snapshot should parse");

        assert_eq!(parsed["schemaVersion"], 1);
        assert_eq!(parsed["hardware"].as_array().map(Vec::len), Some(0));
    }

    #[test]
    fn rejects_invalid_json_snapshots() {
        let error = parse_snapshot_line("not-json").expect_err("invalid JSON should be rejected");
        assert!(error.contains("JSON"));
    }

    #[test]
    fn rejects_oversized_snapshot_lines_before_parsing() {
        use std::io::{BufReader, Cursor, ErrorKind};

        let input = Cursor::new(b"12345\n".to_vec());
        let mut reader = BufReader::new(input);
        let error =
            read_bounded_line(&mut reader, 4).expect_err("oversized line should be rejected");

        assert_eq!(error.kind(), ErrorKind::InvalidData);
    }

    #[test]
    fn rejects_a_named_pipe_owned_by_a_different_process() {
        let error =
            ensure_pipe_server_pid(42, 43).expect_err("unexpected server PID should be rejected");
        assert!(error.contains("PID"));
    }
}
