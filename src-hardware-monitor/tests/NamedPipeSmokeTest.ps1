param(
    [Parameter(Mandatory = $true)]
    [string] $Executable
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Executable -PathType Leaf)) {
    throw "Hardware monitor executable not found: $Executable"
}

$pipeName = 'QjMemoryHardwareMonitorSmoke-' + [Guid]::NewGuid().ToString('N')
$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName = (Resolve-Path -LiteralPath $Executable).Path
$startInfo.Arguments = "--pipe-console --pipe-name $pipeName --interval-ms 100"
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.RedirectStandardError = $true
$process = [System.Diagnostics.Process]::Start($startInfo)
$client = $null

try {
    if ($process.WaitForExit(1500)) {
        $stderr = $process.StandardError.ReadToEnd()
        throw "Pipe console exited before accepting a client (exit=$($process.ExitCode)): $stderr"
    }

    $client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $pipeName, [System.IO.Pipes.PipeDirection]::In)
    $client.Connect(10000)
    $reader = New-Object System.IO.StreamReader($client, [System.Text.Encoding]::UTF8, $false, 4096, $true)
    $line = $reader.ReadLine()
    if ([string]::IsNullOrWhiteSpace($line)) {
        throw 'Named pipe returned an empty snapshot line'
    }

    try {
        $snapshot = $line | ConvertFrom-Json -ErrorAction Stop
    }
    catch {
        throw "Named pipe did not return valid JSON: $($_.Exception.Message)"
    }

    if ($snapshot.schemaVersion -ne 1) {
        throw "Expected schemaVersion 1, received '$($snapshot.schemaVersion)'"
    }
    if ([string]::IsNullOrWhiteSpace([string]$snapshot.capturedAt)) {
        throw 'capturedAt is missing'
    }
    if ($null -eq $snapshot.pawnIo -or $null -eq $snapshot.hardware) {
        throw 'Snapshot is missing pawnIo or hardware'
    }

    $client.Dispose()
    $client = $null
    if (-not $process.WaitForExit(5000)) {
        throw 'Pipe console did not stop after the client disconnected'
    }
    if ($process.ExitCode -ne 0) {
        throw "Pipe console exited with code $($process.ExitCode) after client disconnect"
    }

    Write-Output "PASS: named pipe delivered schemaVersion=1 snapshot and stopped after client disconnect"
}
finally {
    if ($null -ne $client) {
        $client.Dispose()
    }
    if ($null -ne $process -and -not $process.HasExited) {
        $process.Kill()
        $process.WaitForExit(5000) | Out-Null
    }
    if ($null -ne $process) {
        $process.Dispose()
    }
}

$squattedPipeName = 'QjMemoryHardwareMonitorSquat-' + [Guid]::NewGuid().ToString('N')
$blocker = New-Object System.IO.Pipes.NamedPipeServerStream(
    $squattedPipeName,
    [System.IO.Pipes.PipeDirection]::Out,
    1,
    [System.IO.Pipes.PipeTransmissionMode]::Byte,
    [System.IO.Pipes.PipeOptions]::None
)
$squatStartInfo = New-Object System.Diagnostics.ProcessStartInfo
$squatStartInfo.FileName = (Resolve-Path -LiteralPath $Executable).Path
$squatStartInfo.Arguments = "--pipe-console --pipe-name $squattedPipeName --interval-ms 100"
$squatStartInfo.UseShellExecute = $false
$squatStartInfo.CreateNoWindow = $true
$squatStartInfo.RedirectStandardError = $true
$squatProcess = [System.Diagnostics.Process]::Start($squatStartInfo)

try {
    if (-not $squatProcess.WaitForExit(5000)) {
        throw 'Pipe server did not fail closed when another process already owned the pipe name'
    }
    if ($squatProcess.ExitCode -eq 0) {
        throw 'Pipe server unexpectedly accepted a name that another process already owned'
    }

    Write-Output 'PASS: pipe server fails closed when another process already owns the pipe name'
}
finally {
    $blocker.Dispose()
    if (-not $squatProcess.HasExited) {
        $squatProcess.Kill()
        $squatProcess.WaitForExit(5000) | Out-Null
    }
    $squatProcess.Dispose()
}
