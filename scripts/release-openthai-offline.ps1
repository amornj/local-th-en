[CmdletBinding()]
param([switch]$Publish)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not (Select-String -Quiet -LiteralPath windows/AppVersion.cs -SimpleMatch 'Number = "1.6.0"')) { throw 'Wrong Basic version.' }
gh release view v1.6.0 --json tagName 2>$null
if ($LASTEXITCODE -eq 0) { throw 'v1.6.0 already exists; refusing to overwrite it.' }
$releaseDirectory = '.build/release-offline'
New-Item -ItemType Directory -Path $releaseDirectory | Out-Null
gh release download v1.5.1 --pattern LocalThEn-Basic-v1.5.1-Windows-x64.zip --dir $releaseDirectory
if ($LASTEXITCODE -ne 0) { throw 'Previous offline dependencies could not be downloaded.' }
$baseZip = "$releaseDirectory/LocalThEn-Basic-v1.5.1-Windows-x64.zip"
if ((Get-FileHash $baseZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'b71e53842ae6cf9357218a66cd235ebacdf44ae7d889841895ad5ab30ac05055') { throw 'Pinned v1.5.1 package checksum mismatch.' }
Expand-Archive $baseZip -DestinationPath "$releaseDirectory/base"
$base = (Resolve-Path "$releaseDirectory/base/LocalThEn-Basic-v1.5.1-Windows-x64").Path
$app = Join-Path (Resolve-Path $releaseDirectory).Path 'LocalThEn-Basic-v1.6.0-Windows-x64'
New-Item -ItemType Directory -Path "$app/models" -Force | Out-Null
foreach ($folder in @('runtime','tools','licenses')) { Copy-Item -LiteralPath "$base/$folder" -Destination $app -Recurse }
foreach ($model in @('whisper-tiny','chinda')) { Copy-Item -LiteralPath "$base/models/$model" -Destination "$app/models" -Recurse }
Copy-Item -LiteralPath .build/openthai-2.1-offline-int8 -Destination "$app/models" -Recurse
$python = "$app/runtime/python/python.exe"
& $python -I -B -c 'import sys; from pathlib import Path; sys.path.insert(0, "windows"); from openthai_offline import verify_model; verify_model(Path(sys.argv[1]))' "$app/models/openthai-2.1-offline-int8"
if ($LASTEXITCODE -ne 0) { throw 'OpenThai identity or checksum verification failed.' }
$lock = Get-Content windows/assets-lightweight.json -Raw | ConvertFrom-Json
foreach ($asset in @(@("$app/models/$($lock.chinda.file)", $lock.chinda.sha256), @("$app/models/whisper-tiny/model.bin", $lock.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath $asset[0] -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
./scripts/build-windows.ps1 -Test -OutputDirectory $app
if ((Get-Item "$app/LocalThEn.exe").VersionInfo.FileVersion -ne '1.6.0.0') { throw 'Wrong executable version.' }
foreach ($test in @('SpeechUnitTests.py','OpenThaiOfflineUnitTests.py','OpenThaiTextTests.py')) {
    & $python -I -B "Tests/$test"
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed: $test" }
}
& "$app/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Portable raw transcript / translation verification failed.' }
& $python -I -B Tests/SpeechProtocolTests.py "$app/models/openthai-2.1-offline-int8" "$app/models/whisper-tiny" "$app/speech_worker.py"
if ($LASTEXITCODE -ne 0) { throw 'Speech protocol verification failed.' }
& $python -I -B Tests/SpeechFixtureTests.py "$app/models/openthai-2.1-offline-int8" "$app/models/whisper-tiny" "$app/speech_worker.py" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real speech fixtures failed.' }
& $python -I -B Tests/OpenThaiOfflineFixtureTests.py "$app/models/openthai-2.1-offline-int8" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real offline mixed speech failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$app.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
if ((Get-Item $zip).Length -ge 2GB) { throw 'Complete ZIP exceeds GitHub asset limit.' }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $([IO.Path]::GetFileName($zip))`n", [Text.Encoding]::ASCII)
Expand-Archive $zip -DestinationPath "$releaseDirectory/verified"
$verified = (Resolve-Path "$releaseDirectory/verified/LocalThEn-Basic-v1.6.0-Windows-x64").Path
if ((Get-FileHash "$verified/LocalThEn.exe").Hash -ne (Get-FileHash "$app/LocalThEn.exe").Hash) { throw 'Extracted executable differs.' }
& "$verified/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Extracted package verification failed.' }
Write-Output "Verified complete Basic v1.6.0 ZIP: $hash"
$modelZip = Join-Path (Resolve-Path $releaseDirectory).Path 'OpenThai-2.1-ASR-Offline-int8.zip'
[IO.Compression.ZipFile]::CreateFromDirectory("$app/models/openthai-2.1-offline-int8", $modelZip, [IO.Compression.CompressionLevel]::Optimal, $true)
$modelHash = (Get-FileHash $modelZip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$modelZip.sha256", "$modelHash  $([IO.Path]::GetFileName($modelZip))`n", [Text.Encoding]::ASCII)
if (Get-ChildItem "$app/models" -Directory | Where-Object Name -match 'streaming|pathumma|typhoon') { throw 'Previous Thai model remains in the new package.' }
if ($Publish) {
    gh release create v1.6.0 "$zip" "$zip.sha256" "$modelZip" "$modelZip.sha256" --draft --target "$env:GITHUB_SHA" --title 'Local TH-EN Basic v1.6.0 - OpenThai 2.1 Offline and Ctrl+Enter' --notes-file windows/RELEASE-NOTES.md
    if ($LASTEXITCODE -ne 0) { throw 'GitHub draft release creation failed.' }
    gh release edit v1.6.0 --draft=false --latest=false
    if ($LASTEXITCODE -ne 0) { throw 'GitHub release publication failed.' }
}
