[CmdletBinding()]
param([string]$PythonPath = 'python')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    if (-not (Test-Path -LiteralPath '.venv\Scripts\python.exe')) {
        & $PythonPath -m venv .venv
        if ($LASTEXITCODE -ne 0) { throw 'Install 64-bit Python 3.14 before source setup.' }
    }
    $python = Join-Path $projectRoot '.venv\Scripts\python.exe'
    & $python -m pip install --only-binary=:all: --no-deps -r windows\requirements.txt
    if ($LASTEXITCODE -ne 0) { throw 'CPU speech dependency installation failed.' }
    & $python scripts\download-openthai-offline.py
    if ($LASTEXITCODE -ne 0) { throw 'OpenThai 2.1 model download/verification failed.' }
    $assets = Join-Path $projectRoot '.build\assets'
    & $python scripts\download-lightweight-assets.py $assets
    if ($LASTEXITCODE -ne 0) { throw 'English model/runtime download failed.' }
    Copy-Item -Path (Join-Path $assets 'models\*') -Destination (Join-Path $projectRoot 'models') -Recurse -Force
    $llama = Join-Path $projectRoot 'tools\llama'
    New-Item -ItemType Directory -Force -Path $llama | Out-Null
    Copy-Item -Path (Join-Path $assets 'llama-source\*') -Destination $llama -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $assets 'licenses') -Destination $projectRoot -Recurse -Force
    & (Join-Path $PSScriptRoot 'build-windows.ps1') -Test
    Write-Output 'Ready. Open dist\LocalThEn-Windows-x64\LocalThEn.exe, or run package-windows.ps1 for a portable ZIP.'
} finally { Pop-Location }
