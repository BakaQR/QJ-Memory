# QJ-Memory 硬件监控辅助程序

这是一个无界面的 .NET Framework 辅助程序，通过 `LibreHardwareMonitorLib` 读取传感器，并将数据以逐行 JSON（NDJSON）写入标准输出。它不会启动 LibreHardwareMonitor 图形界面，也不会弹出安装提示。

## 环境要求

- Windows x64，Windows 10 版本 1803 或更高版本。该版本已包含 .NET Framework 4.7.2，或可使用兼容的更高版本 .NET Framework 4.x。辅助程序固定为 `win-x64`，以匹配 Tauri 的 Windows 目标架构。
- 开发此项目需要 .NET SDK 或 Visual Studio；支持的最终用户 Windows 系统不需要安装 .NET SDK。

## 构建

在仓库根目录运行：

```powershell
dotnet restore .\src-hardware-monitor\QjMemory.HardwareMonitor.csproj
dotnet build .\src-hardware-monitor\QjMemory.HardwareMonitor.csproj -c Release
```

可执行文件和 NuGet 依赖会输出到 `src-hardware-monitor/bin/Release/`。

## 运行

只采集一次快照（用于快速检查）：

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe --once
```

持续监控（默认每秒输出一行 JSON）：

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe
```

自定义采集间隔（毫秒）：

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe --interval-ms 2000
```

每条快照包含 `schemaVersion`、`capturedAt`、`pawnIo` 和 `hardware` 字段。硬件记录包含标识、名称、类型、传感器数值及子硬件。无法读取的传感器值为 `null`。诊断信息写入标准错误输出，标准输出因此保持为可解析的 NDJSON。

## Windows 服务与命名管道

使用 `--service` 启动 `QJMemoryHardwareMonitor` Windows 服务。服务通过本地命名管道 `\\.\pipe\QjMemoryHardwareMonitor`，以每秒一行的 NDJSON 格式持续输出快照。管道为单向数据流（服务发送给 Tauri）：LocalSystem 拥有完整权限，交互式用户只有读取权限。服务会创建第一个管道实例并拒绝远程客户端；Tauri 会核对管道服务端 PID 是否与服务控制管理器报告的服务 PID 一致，并拒绝超过 1 MiB 的快照行。客户端断开连接，或服务等待客户端超过 30 秒时，服务会停止；不会自动重新连接。

辅助程序本身不会安装或注册服务。NSIS 安装程序负责将服务注册为由 LocalSystem 运行的按需启动服务，并且只授予桌面用户查询、启动和停止服务的权限。随后由 Tauri 通过 Windows 服务控制管理器启动和停止服务。请勿以管理员身份运行 Tauri 图形界面。

可使用 `--pipe-console --pipe-name <唯一名称> [--interval-ms 100..60000]` 在不注册 Windows 服务的情况下，以普通用户权限测试相同的管道服务。`tests/NamedPipeSmokeTest.ps1` 会验证能否收到 JSON 快照、客户端断开后辅助程序是否退出，以及管道名称已被其他进程占用时服务是否会拒绝启动。

## 当前采集范围

辅助程序启用 CPU、GPU、内存、主板和 LHM Storage 传感器。Storage 设备可提供空间使用率、可用/总空间、温度和 SMART 等数据；具体传感器取决于硬盘、控制器、驱动及权限支持。辅助程序不会安装 PawnIO；若系统没有 PawnIO，会在 JSON 中报告相应状态，无法读取的传感器保持不可用。驱动安装由 Tauri 安装流程负责，并需请求相应的 Windows 授权，同时遵守 PawnIO 单独的许可证和源码义务。
