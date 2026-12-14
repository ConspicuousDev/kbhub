param([string]$Tag = "")
$ErrorActionPreference = "Stop"
Set-Location (Split-Path -Parent $PSScriptRoot)
& .\build.cmd
if ($LASTEXITCODE -ne 0) { throw "Build or tests failed" }
$version = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path 'bin\KBHub.exe').Path).Version.ToString(3)
if ($Tag -and $Tag -cne "v$version") { throw "Expected tag v$version" }
$compiler = Get-Command makensis.exe -ErrorAction SilentlyContinue
if ($compiler) { $path = $compiler.Source }
else { $path = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
if (!(Test-Path $path)) { throw "Install NSIS 3 first." }
& $path "/DVERSION=$version" "installer\KBHub.nsi"
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed" }
Get-FileHash -Algorithm SHA256 'bin\KBHub-Setup-x64.exe'
