use std::process::Command;

#[tauri::command]
pub async fn get_mole_status() -> Result<serde_json::Value, String> {
    tauri::async_runtime::spawn_blocking(|| {
        let mut command = Command::new(
            r"C:\Users\admin\AppData\Local\Programs\mole-cli\bin\status.exe"
        );
        command.arg("--json");

        // Windows GUI 程序启动命令行工具时，不显示黑色控制台窗口
        #[cfg(windows)]
        {
            use std::os::windows::process::CommandExt;
            command.creation_flags(0x0800_0000); // CREATE_NO_WINDOW
        }

        let output = command
            .output()
            .map_err(|e| format!("启动 Mole 状态程序失败：{e}"))?;

        if !output.status.success() {
            return Err(format!("Mole 状态程序退出异常：{}", output.status));
        }

        serde_json::from_slice::<serde_json::Value>(&output.stdout)
            .map_err(|e| format!("解析 Mole JSON 失败：{e}"))
    })
    .await
    .map_err(|e| format!("后台任务执行失败：{e}"))?
}
