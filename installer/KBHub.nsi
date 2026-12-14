Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "x64.nsh"
!ifndef VERSION
!define VERSION "0.6.0"
!endif
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\KBHub"
Name "KBHub"
OutFile "..\bin\KBHub-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\KBHub"
SetCompressor /SOLID lzma
BrandingText "KBHub ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "KBHub"
VIAddVersionKey "CompanyName" "ConspicuousDev"
VIAddVersionKey "FileDescription" "KBHub Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "ConspicuousDev"
!define MUI_ICON "..\bin\KBHub.ico"
!define MUI_UNICON "..\bin\KBHub.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Install KBHub ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Setup installs KBHub for your Windows account and adds it to the Start menu.$\r$\n$\r$\nIf you have an older portable copy open, close it before continuing. Your profiles are kept."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\KBHub.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Open KBHub"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "KBHub requires 64-bit Windows."
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegDWORD $0 HKLM "Software\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "Install Microsoft .NET Framework 4.8 or newer, then run setup again."
    Abort
  ${EndIf}
FunctionEnd

!macro CloseRunning
  SetRegView 64
  SetShellVarContext current
  retry:
  System::Call 'kernel32::OpenEventW(i 2, i 0, w "Local\KBHub.Stop") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::SetEvent(p r0)'
    System::Call 'kernel32::CloseHandle(p r0)'
  ${EndIf}
  System::Call 'kernel32::OpenMutexW(i 0x100001, i 0, w "Local\KBHub.remapper") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::WaitForSingleObject(p r0,i 4000) i.r1'
    ${If} $1 == 0
    ${OrIf} $1 == 128
      System::Call 'kernel32::ReleaseMutex(p r0)'
      System::Call 'kernel32::CloseHandle(p r0)'
      Sleep 300
    ${Else}
      System::Call 'kernel32::CloseHandle(p r0)'
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Close any KBHub dialogs, then quit KBHub from the tray." /SD IDCANCEL IDRETRY retry
      Abort
    ${EndIf}
  ${EndIf}
!macroend

Section "KBHub"
  !insertmacro CloseRunning
  SetOutPath "$INSTDIR"
  File "..\bin\KBHub.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\KBHub.lnk" "$INSTDIR\KBHub.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "KBHub"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\KBHub.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "ConspicuousDev"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  !insertmacro CloseRunning
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "KBHub"
  ${If} $0 == '"$INSTDIR\KBHub.exe" --tray'
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "KBHub"
  ${EndIf}
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$SMPROGRAMS\KBHub.lnk"
  Delete "$INSTDIR\KBHub.exe"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
