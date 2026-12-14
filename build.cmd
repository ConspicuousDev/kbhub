@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist bin mkdir bin
set "FLAGS=/nologo /codepage:65001 /platform:x64 /optimize+ /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Security.dll"
"%CSC%" %FLAGS% /out:bin\Icon.exe installer\Icon.cs || exit /b 1
bin\Icon.exe || exit /b 1
"%CSC%" %FLAGS% /win32icon:bin\KBHub.ico /target:winexe /out:bin\KBHub.exe src\*.cs || exit /b 1
"%CSC%" %FLAGS% /target:exe /main:Tests /out:bin\Tests.exe src\*.cs tests\Tests.cs || exit /b 1
bin\Tests.exe || exit /b 1
echo Ready: bin\KBHub.exe
if /i "%~1"=="shots" (
  "%CSC%" %FLAGS% /target:exe /main:Shots /out:bin\ShotTests.exe src\*.cs tests\Shots.cs || exit /b 1
  bin\ShotTests.exe || exit /b 1
)
if /i "%~1"=="ui" (
  "%CSC%" %FLAGS% /target:exe /main:Editor /out:bin\EditorTests.exe src\*.cs tests\Editor.cs || exit /b 1
  bin\EditorTests.exe || exit /b 1
)
