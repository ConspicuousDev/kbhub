@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist bin mkdir bin
set "FLAGS=/nologo /codepage:65001 /platform:x64 /optimize+ /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xml.dll"
"%CSC%" %FLAGS% /target:winexe /out:bin\KBHub.exe src\*.cs || exit /b 1
"%CSC%" %FLAGS% /target:exe /main:Tests /out:bin\Tests.exe src\*.cs tests\Tests.cs || exit /b 1
bin\Tests.exe || exit /b 1
echo Ready: bin\KBHub.exe
