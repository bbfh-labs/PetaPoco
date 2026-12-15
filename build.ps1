# PowerShell 7 and Git for Windows (or Bash on Unix)
$ErrorActionPreference = 'Stop'
$bash = if ($IsWindows) {
    Join-Path (Split-Path (Split-Path (Get-Command git.exe).Source)) 'bin/bash.exe'
} else { 'bash' }
Push-Location $PSScriptRoot
try {
    & $bash ./build.sh
    if ($LASTEXITCODE) { throw "Validation failed ($LASTEXITCODE)" }
} finally { Pop-Location }
