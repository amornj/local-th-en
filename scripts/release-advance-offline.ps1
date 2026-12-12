[CmdletBinding()]
param([switch]$Publish)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Set-Location (Split-Path -Parent $PSScriptRoot)
if (-not (Select-String -Quiet -LiteralPath windows/AppVersion.cs -SimpleMatch 'Number = "2.2.0"')) { throw 'Wrong Advance version.' }
if ($Publish) {
    gh release view advance-v2.2.0 --json tagName 2>$null
    if ($LASTEXITCODE -eq 0) { throw 'advance-v2.2.0 already exists; refusing to overwrite.' }
}
$releaseDirectory = '.build/release-advance22'
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
$baseZip = "$releaseDirectory/LocalThEn-Basic-v1.6.0-Windows-x64.zip"
if (-not (Test-Path -LiteralPath $baseZip)) {
    gh release download v1.6.0 --pattern LocalThEn-Basic-v1.6.0-Windows-x64.zip --dir $releaseDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Could not download pinned Basic v1.6.0 dependencies.' }
}
if ((Get-FileHash $baseZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne '5f0883dde7ec0308ac1e76ab8ea97866cdcc622640adc8317a417619409337b0') { throw 'Basic v1.6.0 checksum mismatch.' }
if (-not (Test-Path "$releaseDirectory/base")) { Expand-Archive $baseZip -DestinationPath "$releaseDirectory/base" }
$base = (Resolve-Path "$releaseDirectory/base/LocalThEn-Basic-v1.6.0-Windows-x64").Path
$app = Join-Path (Resolve-Path $releaseDirectory).Path 'LocalThEn-Advance-v2.2.0-Windows-x64'
New-Item -ItemType Directory -Path $app -Force | Out-Null
foreach ($folder in @('runtime','models','licenses')) {
    if (-not (Test-Path "$app/$folder")) { Copy-Item -LiteralPath "$base/$folder" -Destination $app -Recurse }
}
$llamaLock = Get-Content windows/assets-advance-gpu.json -Raw | ConvertFrom-Json
$llamaZip = "$releaseDirectory/llama-vulkan.zip"
if (-not (Test-Path $llamaZip)) { Invoke-WebRequest -Uri $llamaLock.url -OutFile $llamaZip }
if ((Get-FileHash $llamaZip).Hash.ToLowerInvariant() -ne $llamaLock.sha256) { throw 'Vulkan translator checksum mismatch.' }
if (-not (Test-Path "$releaseDirectory/llama-vulkan")) { Expand-Archive $llamaZip -DestinationPath "$releaseDirectory/llama-vulkan" }
$llama = Get-ChildItem "$releaseDirectory/llama-vulkan" -Filter llama-server.exe -Recurse | Select-Object -First 1
New-Item -ItemType Directory -Path "$app/tools/llama" -Force | Out-Null
Copy-Item -Path "$($llama.DirectoryName)/*" -Destination "$app/tools/llama" -Recurse -Force
foreach ($name in @('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','msvcp140_1.dll','vcomp140.dll')) {
    Copy-Item -LiteralPath "$base/runtime/python/$name" -Destination "$app/tools/llama/$name" -Force
}
./scripts/build-windows.ps1 -Test -OutputDirectory $app
if ((Get-Item "$app/LocalThEn.exe").VersionInfo.FileVersion -ne '2.2.0.0') { throw 'Wrong executable version.' }
python scripts/package-cuda-runtime.py $app
if ($LASTEXITCODE -ne 0) { throw 'CUDA runtime packaging failed.' }
$python = "$app/runtime/python/python.exe"
foreach ($test in @('SpeechUnitTests.py','OpenThaiOfflineUnitTests.py','OpenThaiTextTests.py','GPURuntimeUnitTests.py')) {
    & $python -I -X utf8 -B "Tests/$test"
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed: $test" }
}
& $python -I -B -c 'import sys; from pathlib import Path; sys.path.insert(0,sys.argv[1]); from openthai_offline import verify_model; from gpu_runtime import verify_cuda_bundle; root=Path(sys.argv[1]); verify_model(root/"models/openthai-2.1-offline-int8"); verify_cuda_bundle(root/"runtime/cuda")' $app
if ($LASTEXITCODE -ne 0) { throw 'Packaged model/CUDA provenance validation failed.' }
$lock = Get-Content windows/assets-lightweight.json -Raw | ConvertFrom-Json
foreach ($asset in @(@("$app/models/$($lock.chinda.file)", $lock.chinda.sha256), @("$app/models/whisper-tiny/model.bin", $lock.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath $asset[0]).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
if (Get-ChildItem "$app/models" -Directory | Where-Object Name -match 'streaming|pathumma|typhoon|bark') { throw 'Obsolete speech model remains.' }
python scripts/archive-advance-offline.py $app
if ($LASTEXITCODE -ne 0) { throw 'Archive verification failed.' }
if ($Publish) {
    $assets = @(Get-ChildItem "$releaseDirectory/publish" -File | ForEach-Object FullName)
    gh release create advance-v2.2.0 @assets --draft --target "$env:GITHUB_SHA" --title 'Local TH-EN Advance v2.2.0 - OpenThai Offline GPU and Shift+Enter' --notes-file windows/RELEASE-NOTES.md
    if ($LASTEXITCODE -ne 0) { throw 'Draft release creation failed.' }
    gh release edit advance-v2.2.0 --draft=false --latest=false
    if ($LASTEXITCODE -ne 0) { throw 'Release publication failed.' }
}
