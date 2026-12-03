!include "LogicLib.nsh"

!macro NSIS_HOOK_POSTINSTALL
  ExecWait "$SYSDIR\WindowsPowerShell\v1.0\powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File $\"$INSTDIR\installer\install-hardware-monitor.ps1$\" -InstallDir $\"$INSTDIR$\"" $0
  ${If} $0 != 0
    Abort "硬件监控服务安装失败。"
  ${EndIf}
!macroend

!macro NSIS_HOOK_PREUNINSTALL
  ExecWait "$SYSDIR\WindowsPowerShell\v1.0\powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $\"$INSTDIR\installer\uninstall-hardware-monitor.ps1$\" -InstallDir $\"$INSTDIR$\"" $0
  ${If} $0 != 0
    Abort "硬件监控服务未能正常停止和移除；取消卸载。"
  ${EndIf}
!macroend
