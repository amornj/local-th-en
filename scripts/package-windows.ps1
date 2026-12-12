[CmdletBinding()]
param([string]$PythonPath = '', [string]$OutputDirectory = '', [string]$RuntimeDirectory = '', [switch]$ReuseRunningChinda)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$projectRoot = Split-Path -Parent $PSScriptRoot
if (-not $PythonPath) { $PythonPath = Join-Path $projectRoot '.venv\Scripts\python.exe' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $projectRoot 'dist\LocalThEn-Windows-x64' }
if (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot $OutputDirectory }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$archive = $OutputDirectory + '.zip'
if (Test-Path -LiteralPath $archive) { throw "Archive already exists: $archive. Choose a new output directory." }
$pythonOutput = Join-Path $OutputDirectory 'runtime\python'
if ((Test-Path -LiteralPath $pythonOutput) -and (Get-ChildItem -LiteralPath $pythonOutput -Force | Select-Object -First 1)) {
    throw 'Use a new output directory when packaging again; existing runtimes are never deleted automatically.'
}
$model = Join-Path $projectRoot 'models\openthai-2.1-offline-int8'
$lock = Get-Content -LiteralPath (Join-Path $model 'openthai-offline.json') -Raw | ConvertFrom-Json
foreach ($property in $lock.files.PSObject.Properties) {
    $path = Join-Path $model $property.Name
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing $path. Run scripts/setup.ps1." }
    if ((Get-Item -LiteralPath $path).Length -ne $property.Value.bytes) { throw "Wrong asset size: $path" }
    if ($property.Value.PSObject.Properties['sha256'] -and (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $property.Value.sha256) {
        throw "Model checksum mismatch: $path"
    }
}
$english = Get-Content -LiteralPath (Join-Path $projectRoot 'windows\assets-lightweight.json') -Raw | ConvertFrom-Json
foreach ($asset in @(@("models\$($english.chinda.file)", $english.chinda.sha256), @('models\whisper-tiny\model.bin', $english.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath (Join-Path $projectRoot $asset[0]) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
& (Join-Path $PSScriptRoot 'build-windows.ps1') -Test -OutputDirectory $OutputDirectory
if ($RuntimeDirectory) {
    # Optional reuse of an already assembled private runtime; the real smoke checks still run.
    New-Item -ItemType Directory -Force -Path $pythonOutput | Out-Null
    Copy-Item -Path (Join-Path $RuntimeDirectory '*') -Destination $pythonOutput -Recurse -Force
} else {
    & $PythonPath (Join-Path $PSScriptRoot 'package-python.py') $pythonOutput
    if ($LASTEXITCODE -ne 0) { throw 'Private Python packaging failed.' }
}
foreach ($name in @('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','msvcp140_1.dll','vcomp140.dll')) {
    $dll = Join-Path $env:WINDIR "System32\$name"
    if (-not (Test-Path -LiteralPath $dll)) { throw "Build machine is missing $name" }
    Copy-Item -LiteralPath $dll -Destination $pythonOutput -Force
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'licenses') -Destination $OutputDirectory -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $OutputDirectory 'models') | Out-Null
foreach ($modelName in @('openthai-2.1-offline-int8','whisper-tiny','chinda')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot "models/$modelName") -Destination (Join-Path $OutputDirectory 'models') -Recurse -Force
}
$llamaOutput = Join-Path $OutputDirectory 'tools\llama'
New-Item -ItemType Directory -Force -Path $llamaOutput | Out-Null
# This pinned modular build needs its CPU backend DLLs alongside the server executable.
foreach ($item in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'tools\llama') -File) {
    if ($item.Extension -eq '.dll' -or $item.Name -in @('llama-server.exe','LICENSE')) { Copy-Item -LiteralPath $item.FullName -Destination $llamaOutput -Force }
}
foreach ($name in @('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','msvcp140_1.dll','vcomp140.dll')) {
    Copy-Item -LiteralPath (Join-Path $env:WINDIR "System32\$name") -Destination $llamaOutput -Force
}
$verifyArgs = @()
if ($ReuseRunningChinda) { $verifyArgs += '--reuse-chinda' }
& (Join-Path $OutputDirectory 'VerifyLocalThEn.exe') @verifyArgs
if ($LASTEXITCODE -ne 0) { throw 'Portable CPU/cleanup smoke verification failed.' }
& (Join-Path $pythonOutput 'python.exe') -I -B (Join-Path $projectRoot 'Tests\SpeechProtocolTests.py') (Join-Path $OutputDirectory 'models\openthai-2.1-offline-int8') (Join-Path $OutputDirectory 'models\whisper-tiny') (Join-Path $OutputDirectory 'speech_worker.py')
if ($LASTEXITCODE -ne 0) { throw 'Portable speech protocol verification failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($OutputDirectory, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($archive + '.sha256', "$hash  $([IO.Path]::GetFileName($archive))`n", [Text.Encoding]::ASCII)
Write-Output ("Portable app ready: " + $archive + " (" + [math]::Round((Get-Item -LiteralPath $archive).Length / 1MB, 1) + " MiB)")
