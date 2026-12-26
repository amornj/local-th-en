[CmdletBinding()]
param([switch]$Publish)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not (Select-String -Quiet -LiteralPath windows/AppVersion.cs -SimpleMatch 'Number = "1.6.2"')) { throw 'Wrong Basic version.' }
gh release view v1.6.2 --json tagName 2>$null
if ($LASTEXITCODE -eq 0) { throw 'v1.6.2 already exists; refusing to overwrite it.' }
$releaseDirectory = '.build/release-paste'
New-Item -ItemType Directory -Path $releaseDirectory | Out-Null
gh release download v1.6.1 --pattern LocalThEn-Basic-v1.6.1-Windows-x64.zip --dir $releaseDirectory
if ($LASTEXITCODE -ne 0) { throw 'Previous complete offline bundle download failed.' }
$baseZip = "$releaseDirectory/LocalThEn-Basic-v1.6.1-Windows-x64.zip"
if ((Get-FileHash $baseZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'b222741c50483af6c2f737acc30b4b7a7b329600b0a2fed36d835680689fed67') { throw 'Pinned v1.6.1 package checksum mismatch.' }
Expand-Archive $baseZip -DestinationPath "$releaseDirectory/base"
$base = (Resolve-Path "$releaseDirectory/base/LocalThEn-Basic-v1.6.1-Windows-x64").Path
$app = Join-Path (Resolve-Path $releaseDirectory).Path 'LocalThEn-Basic-v1.6.2-Windows-x64'
New-Item -ItemType Directory -Path $app | Out-Null
foreach ($folder in @('runtime','tools','licenses','models')) { Copy-Item -LiteralPath "$base/$folder" -Destination $app -Recurse }
$python = "$app/runtime/python/python.exe"
& $python -I -B -c 'import sys; from pathlib import Path; sys.path.insert(0, "windows"); from pruksa import verify_model; verify_model(Path(sys.argv[1]))' "$app/models/pruksa-stream-v3-int8"
if ($LASTEXITCODE -ne 0) { throw 'Pruksa identity or checksum verification failed.' }
$lock = Get-Content windows/assets-lightweight.json -Raw | ConvertFrom-Json
foreach ($asset in @(@("$app/models/$($lock.chinda.file)", $lock.chinda.sha256), @("$app/models/whisper-tiny/model.bin", $lock.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath $asset[0] -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
./scripts/build-windows.ps1 -Test -TestPasteCompatibility -OutputDirectory $app
if ((Get-Item "$app/LocalThEn.exe").VersionInfo.FileVersion -ne '1.6.2.0') { throw 'Wrong executable version.' }
Copy-Item windows/RELEASE-NOTES.md $app
foreach ($test in @('SpeechUnitTests.py','PruksaUnitTests.py','OpenThaiTextTests.py')) {
    & $python -I -B "Tests/$test"
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed: $test" }
}
& "$app/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Portable model / translation verification failed.' }
& $python -I -B Tests/SpeechProtocolTests.py "$app/models/pruksa-stream-v3-int8" "$app/models/whisper-tiny" "$app/speech_worker.py"
if ($LASTEXITCODE -ne 0) { throw 'Speech protocol verification failed.' }
& $python -I -B Tests/SpeechFixtureTests.py "$app/models/pruksa-stream-v3-int8" "$app/models/whisper-tiny" "$app/speech_worker.py" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real speech fixtures failed.' }
& $python -I -B Tests/PruksaStreamingTests.py "$app/models/pruksa-stream-v3-int8" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real streaming mixed speech failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$app.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
if ((Get-Item $zip).Length -ge 2GB) { throw 'Complete ZIP exceeds GitHub asset limit.' }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $([IO.Path]::GetFileName($zip))`n", [Text.Encoding]::ASCII)
Expand-Archive $zip -DestinationPath "$releaseDirectory/verified"
$verified = (Resolve-Path "$releaseDirectory/verified/LocalThEn-Basic-v1.6.2-Windows-x64").Path
if ((Get-FileHash "$verified/LocalThEn.exe").Hash -ne (Get-FileHash "$app/LocalThEn.exe").Hash) { throw 'Extracted executable differs.' }
& "$verified/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Extracted package verification failed.' }
Write-Output "Verified complete Basic v1.6.2 ZIP: $hash"
if ($Publish) {
    gh release create v1.6.2 "$zip" "$zip.sha256" --draft --target "$env:GITHUB_SHA" --title 'Local TH-EN Basic v1.6.2 - Optional Ctrl+V compatibility mode' --notes-file windows/RELEASE-NOTES.md
    if ($LASTEXITCODE -ne 0) { throw 'GitHub draft release creation failed.' }
    gh release edit v1.6.2 --draft=false --latest=false
    if ($LASTEXITCODE -ne 0) { throw 'GitHub release publication failed.' }
}
