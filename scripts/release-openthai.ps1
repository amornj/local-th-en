[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not (Select-String -Quiet -LiteralPath windows/AppVersion.cs -SimpleMatch 'Number = "1.5.0"')) { throw 'Wrong Basic version.' }
gh release view v1.5.0 --json tagName 2>$null
if ($LASTEXITCODE -eq 0) { throw 'v1.5.0 already exists; refusing to overwrite it.' }
New-Item -ItemType Directory -Path .build/release -Force | Out-Null
gh release download v1.4.1 --pattern LocalThEn-Basic-v1.4.1-Windows-x64.zip --dir .build/release
if ($LASTEXITCODE -ne 0) { throw 'Previous runtime download failed.' }
$baseZip = '.build/release/LocalThEn-Basic-v1.4.1-Windows-x64.zip'
if ((Get-FileHash $baseZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'ffddd226871e1679267eb4b2542f5150bcdff73f4d8be6f20a463ea0943daf10') { throw 'Pinned Basic package checksum mismatch.' }
Expand-Archive $baseZip -DestinationPath .build/release/base
$base = (Resolve-Path .build/release/base/LocalThEn-Basic-v1.4.1-Windows-x64).Path
$app = Join-Path (Resolve-Path .build/release).Path 'LocalThEn-Basic-v1.5.0-Windows-x64'
New-Item -ItemType Directory -Path "$app/models" -Force | Out-Null
foreach ($folder in @('runtime','tools','licenses')) { Copy-Item -LiteralPath "$base/$folder" -Destination $app -Recurse -Force }
# Explicit allowlist: Typhoon is never copied into the new package.
foreach ($model in @('whisper-tiny','chinda')) { Copy-Item -LiteralPath "$base/models/$model" -Destination "$app/models" -Recurse -Force }
Copy-Item -LiteralPath .build/openthai-2.1-streaming-int8 -Destination "$app/models" -Recurse -Force
Copy-Item -LiteralPath licenses/OpenThai-exporter-Apache-2.0.txt -Destination "$app/licenses"
$python = "$app/runtime/python/python.exe"
& $python -I -B -c 'import sys; from pathlib import Path; sys.path.insert(0, "windows"); from openthai import verify_model; verify_model(Path(sys.argv[1]))' "$app/models/openthai-2.1-streaming-int8"
if ($LASTEXITCODE -ne 0) { throw 'Pathumma identity or checksum verification failed.' }
$lock = Get-Content windows/assets-lightweight.json -Raw | ConvertFrom-Json
foreach ($asset in @(@("$app/models/$($lock.chinda.file)", $lock.chinda.sha256), @("$app/models/whisper-tiny/model.bin", $lock.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath $asset[0] -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
foreach ($name in @('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','msvcp140_1.dll','vcomp140.dll')) {
    foreach ($folder in @('runtime/python','tools/llama')) { Copy-Item -LiteralPath "$env:WINDIR/System32/$name" -Destination "$app/$folder" -Force }
}
./scripts/build-windows.ps1 -Test -OutputDirectory $app
foreach ($test in @('SpeechUnitTests.py','OpenThaiUnitTests.py','OpenThaiTextTests.py')) {
    & $python -I -B "Tests/$test"
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed: $test" }
}
& "$app/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Portable integration verification failed.' }
& $python -I -B Tests/SpeechProtocolTests.py "$app/models/openthai-2.1-streaming-int8" "$app/models/whisper-tiny" "$app/speech_worker.py"
if ($LASTEXITCODE -ne 0) { throw 'Speech protocol verification failed.' }
& $python -I -B Tests/SpeechFixtureTests.py "$app/models/openthai-2.1-streaming-int8" "$app/models/whisper-tiny" "$app/speech_worker.py" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real speech fixtures failed.' }
& $python -I -B Tests/OpenThaiStreamingTests.py "$app/models/openthai-2.1-streaming-int8" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real incremental mixed speech failed.' }
if (@(Get-ChildItem "$app/models" -Recurse -Name; Get-ChildItem $app -File -Name) | Where-Object { $_ -match 'typhoon|pathumma' }) { throw 'Previous Thai model files remain in the Windows package.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$app.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
if ((Get-Item $zip).Length -ge 2GB) { throw 'Complete ZIP exceeds GitHub asset limit.' }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $([IO.Path]::GetFileName($zip))`n", [Text.Encoding]::ASCII)
Expand-Archive $zip -DestinationPath .build/release/verified
$verified = (Resolve-Path .build/release/verified/LocalThEn-Basic-v1.5.0-Windows-x64).Path
& "$verified/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Extracted package verification failed.' }
$modelZip = Join-Path (Resolve-Path .build/release).Path 'OpenThai-2.1-ASR-Streaming-560ms-int8.zip'
[IO.Compression.ZipFile]::CreateFromDirectory("$app/models/openthai-2.1-streaming-int8", $modelZip, [IO.Compression.CompressionLevel]::Optimal, $true)
$modelHash = (Get-FileHash $modelZip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$modelZip.sha256", "$modelHash  $([IO.Path]::GetFileName($modelZip))`n", [Text.Encoding]::ASCII)
gh release create v1.5.0 "$zip" "$zip.sha256" "$modelZip" "$modelZip.sha256" --target "$env:GITHUB_SHA" --title 'Local TH-EN Basic v1.5.0 - OpenThai 2.1 th-mix Streaming' --notes-file windows/RELEASE-NOTES.md --latest=false
if ($LASTEXITCODE -ne 0) { throw 'GitHub release creation failed.' }
