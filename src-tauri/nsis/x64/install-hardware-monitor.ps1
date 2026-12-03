param(
    [Parameter(Mandatory = $true)]
    [string] $InstallDir
)

$ErrorActionPreference = 'Stop'

$serviceName = 'QJMemoryHardwareMonitor'
$helperExe = Join-Path $InstallDir 'hardware-monitor\QjMemory.HardwareMonitor.exe'
$pawnIoExe = Join-Path $InstallDir 'pawnio\PawnIO_setup.exe'
$pawnIoInstallDir = 'C:\Program Files\PawnIO'
$scExe = Join-Path $env:SystemRoot 'System32\sc.exe'
$logPath = Join-Path $env:TEMP 'QJMemory-HardwareMonitor-install.log'
$stage = '初始化'

function Write-InstallLog {
    param([string] $Message)

    try {
        $line = '[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff'), $Message
        Add-Content -LiteralPath $logPath -Value $line -Encoding UTF8
    }
    catch {
        # 日志写入失败不能覆盖原始安装错误。
    }
}

function Invoke-Sc {
    param([string[]] $Arguments)

    $output = & $scExe @Arguments 2>&1
    $exitCode = $LASTEXITCODE
    Write-InstallLog ("sc.exe {0}; exit={1}; output={2}" -f ($Arguments -join ' '), $exitCode, ($output -join ' '))
    if ($exitCode -ne 0) {
        throw "sc.exe $($Arguments -join ' ') 失败，退出码：$exitCode；$($output -join ' ')"
    }
}

try {
    Write-InstallLog "开始安装；InstallDir=$InstallDir"
    $stage = '检查安装文件路径'
    if (-not (Test-Path -LiteralPath $helperExe -PathType Leaf)) {
        throw "找不到硬件监控程序：$helperExe"
    }
    if (-not (Test-Path -LiteralPath $pawnIoExe -PathType Leaf)) {
        throw "找不到 PawnIO 安装程序：$pawnIoExe"
    }

    # NSIS perMachine 安装已经以管理员权限运行；
    # 不要再加 -Verb RunAs，否则会额外弹 UAC。
    $stage = '检测 PawnIO 默认安装目录'
    $pawnIoInstallDirectoryExists = Test-Path -LiteralPath $pawnIoInstallDir -PathType Container
    $setupVersion = $null
    try {
        $setupVersion = [version](Get-Item -LiteralPath $pawnIoExe).VersionInfo.FileVersion
    }
    catch {
        # 版本仅用于日志；读取失败不影响 QJ-Memory 安装。
    }

    Write-InstallLog "PawnIO installDir=$pawnIoInstallDir; installDirExists=$pawnIoInstallDirectoryExists; setupVersion=$setupVersion"
    if ($pawnIoInstallDirectoryExists) {
        Write-Output "检测到 PawnIO 默认安装目录，跳过安装。"
        Write-InstallLog 'PawnIO 默认安装目录已存在，跳过安装。'
    }
    else {
        $stage = '运行 PawnIO 安装程序（失败不阻止 QJ-Memory 安装）'
        Write-InstallLog "启动 PawnIO 安装程序：$pawnIoExe -install"
        try {
            $pawnIoProcess = Start-Process `
                -FilePath $pawnIoExe `
                -ArgumentList '-install' `
                -Wait `
                -PassThru

            Write-InstallLog "PawnIO 安装程序退出码：$($pawnIoProcess.ExitCode)"
            if ($pawnIoProcess.ExitCode -notin @(0, 3010)) {
                Write-InstallLog "PawnIO 安装失败（退出码 $($pawnIoProcess.ExitCode)），按非致命错误处理并继续安装。"
                Write-Warning "PawnIO 安装未成功（退出码：$($pawnIoProcess.ExitCode)）；将继续安装 QJ-Memory。"
            }
            elseif ($pawnIoProcess.ExitCode -eq 3010) {
                Write-InstallLog 'PawnIO 安装成功，但报告需要重启；继续安装 QJ-Memory。'
            }
        }
        catch {
            $pawnIoError = ($_ | Out-String).Trim()
            Write-InstallLog "PawnIO 安装过程异常（非致命），继续 QJ-Memory 安装：$pawnIoError"
            Write-Warning "PawnIO 安装过程遇到问题；将继续安装 QJ-Memory。详情见日志：$logPath"
        }
    }

    # Windows Service 的 ImagePath 必须把 exe 路径用引号包起来；
    # --service 是 helper 进入 ServiceBase 模式的参数。
    $binPath = '"' + $helperExe + '" --service'
    $stage = '创建或更新 Windows Service'
    Write-InstallLog "配置服务 $serviceName，ImagePath=$binPath"

    $existingService = Get-Service `
        -Name $serviceName `
        -ErrorAction SilentlyContinue

    if ($existingService) {
        $stage = '停止旧服务以便升级'
        if ($existingService.Status -ne 'Stopped') {
            Stop-Service -Name $serviceName -Force
            $existingService.WaitForStatus(
                [System.ServiceProcess.ServiceControllerStatus]::Stopped,
                [TimeSpan]::FromSeconds(30)
            )
        }
        $existingService.Dispose()

        $stage = '删除旧服务注册'
        Invoke-Sc @('delete', $serviceName)
        $deleteDeadline = [DateTime]::UtcNow.AddSeconds(15)
        while (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
            if ([DateTime]::UtcNow -ge $deleteDeadline) {
                throw '旧服务仍未从 Service Control Manager 移除。'
            }
            Start-Sleep -Milliseconds 300
        }
    }

    # New-Service 未指定 -Credential 时使用 LocalSystem；
    # BinaryPathName 是单个字符串，避免 sc.exe 命令行拆分 --service 参数。
    $stage = '创建 LocalSystem 服务'
    $service = New-Service `
        -Name $serviceName `
        -BinaryPathName $binPath `
        -DisplayName 'QJ Memory Hardware Monitor' `
        -Description 'Streams LibreHardwareMonitor sensor snapshots to QJ-Memory.' `
        -StartupType Manual
    $service.Dispose()

    # SYSTEM 和本机管理员保留完整服务权限;
    # 交互式用户只获得 QueryStatus、Start、Stop。
    $stage = '设置服务权限'
    $serviceSddl = 'D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;LCRPWP;;;IU)'
    Invoke-Sc @('sdset', $serviceName, $serviceSddl)

    $stage = '完成'
    Write-InstallLog '安装步骤全部完成。'
    exit 0
}
catch {
    $errorText = ($_ | Out-String).Trim()
    Write-InstallLog "失败阶段：$stage；错误：$errorText"
    Write-Error "安装失败（阶段：$stage）。详情日志：$logPath。$errorText"
    exit 1
}
