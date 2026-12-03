# QJ-Memory Hardware Monitor Worker

A small, headless .NET Framework worker that reads sensors through `LibreHardwareMonitorLib` and writes newline-delimited JSON (NDJSON) to stdout. It does not launch the LibreHardwareMonitor GUI and never displays an install prompt.

## Requirements

- Windows x64, Windows 10 version 1803 or later (includes .NET Framework 4.7.2 or a compatible later .NET Framework 4.x version). The helper is currently pinned to `win-x64` to match the Tauri Windows target.
- .NET SDK/Visual Studio is needed on the development machine to build this project. The .NET SDK is not required on supported end-user Windows versions.

## Build

From the repository root:

```powershell
dotnet restore .\src-hardware-monitor\QjMemory.HardwareMonitor.csproj
dotnet build .\src-hardware-monitor\QjMemory.HardwareMonitor.csproj -c Release
```

The executable and NuGet dependencies are written to `src-hardware-monitor/bin/Release/`.

## Run

One snapshot for a smoke test:

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe --once
```

Continuous monitoring (default: one JSON line per second):

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe
```

Set a custom interval in milliseconds:

```powershell
.\src-hardware-monitor\bin\Release\QjMemory.HardwareMonitor.exe --interval-ms 2000
```

Each snapshot has `schemaVersion`, `capturedAt`, `pawnIo`, and `hardware` fields. Hardware records include identifiers, names, types, sensor values, and nested sub-hardware. A sensor whose reading is unavailable has `value: null`. Diagnostics go to stderr, so stdout remains parseable NDJSON.

## Windows Service and named pipe

`--service` starts the `QJMemoryHardwareMonitor` Windows Service host. The service streams the same NDJSON schema, one line per snapshot, through the local pipe `\\.\pipe\QjMemoryHardwareMonitor`. The pipe is one-way (service to Tauri): LocalSystem has full access and interactive users have read-only access. The service creates the first pipe instance and rejects remote clients; Tauri verifies that the pipe server PID matches the Service Control Manager's service PID and rejects snapshot lines larger than 1 MiB. The service stops after the client disconnects or if no client connects within 30 seconds; it does not reconnect automatically.

The executable does not install or register the service. The NSIS installer must register it as a demand-start service running as LocalSystem and grant the desktop user only service start/query/stop rights. Tauri then starts/stops the service through the Windows Service Control Manager. Do not run the Tauri GUI as administrator.

For an unprivileged local pipe test, `--pipe-console --pipe-name <unique-name> [--interval-ms 100..60000]` runs the same pipe server without registering a service. `tests/NamedPipeSmokeTest.ps1` verifies a JSON snapshot is received, the helper exits after client disconnect, and the server fails closed if another process already owns the pipe name.

## Current scope

This worker enables CPU, GPU, memory, and motherboard sensors. PawnIO installation is intentionally not performed by this worker; missing PawnIO is reported in the JSON and unsupported readings remain unavailable. Driver installation belongs in the Tauri installer flow, which must request the required Windows authorization and preserve PawnIO's separate license/source obligations.
