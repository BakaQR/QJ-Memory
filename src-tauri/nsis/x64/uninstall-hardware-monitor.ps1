param(
    [Parameter(Mandatory = $true)]
    [string] $InstallDir
)

$ErrorActionPreference = 'Stop'
$serviceName = 'QJMemoryHardwareMonitor'
$scExe = Join-Path $env:SystemRoot 'System32\sc.exe'

try {
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue

    if ($service) {
        if ($service.Status -ne 'Stopped') {
            Stop-Service -Name $serviceName -Force

            $controller = New-Object System.ServiceProcess.ServiceController `
                -ArgumentList $serviceName
            $controller.WaitForStatus(
                [System.ServiceProcess.ServiceControllerStatus]::Stopped,
                [TimeSpan]::FromSeconds(30)
            )
            $controller.Dispose()
        }

        & $scExe delete $serviceName
        if ($LASTEXITCODE -ne 0) {
            throw "删除服务失败，退出码：$LASTEXITCODE"
        }

        # 等待 SCM 确认服务已移除，再让 NSIS 删除 exe 和 DLL。
        $deadline = [DateTime]::UtcNow.AddSeconds(15)
        while (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
            if ([DateTime]::UtcNow -ge $deadline) {
                throw '服务仍存在或正在被 Windows 标记删除。'
            }
            Start-Sleep -Milliseconds 300
        }
    }

    # 刻意不卸载 PawnIO：它可能被其他程序使用。
    exit 0
}
catch {
    Write-Error $_
    exit 1
}
