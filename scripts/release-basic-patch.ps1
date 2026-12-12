[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not (Select-String -Quiet -LiteralPath windows/AppVersion.cs -SimpleMatch 'Number = "1.4.1"')) { throw 'Wrong Basic version.' }
gh release view v1.4.1 --json tagName 2>$null
if ($LASTEXITCODE -eq 0) { throw 'v1.4.1 already exists; refusing to overwrite it.' }
New-Item -ItemType Directory -Path .build/release -Force | Out-Null
gh release download v1.4.0 --pattern LocalThEn-Basic-v1.4.0-Windows-x64.zip --dir .build/release
if ($LASTEXITCODE -ne 0) { throw 'Previous runtime download failed.' }
$baseZip = '.build/release/LocalThEn-Basic-v1.4.0-Windows-x64.zip'
if ((Get-FileHash $baseZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne '4d00958b9d760180aba31711bcc1741abf3385e1e90caad90bb41fca46ff3473') { throw 'Pinned Basic package checksum mismatch.' }
Expand-Archive $baseZip -DestinationPath .build/release/base
$base = (Resolve-Path .build/release/base/LocalThEn-Basic-v1.4.0-Windows-x64).Path
$app = Join-Path (Resolve-Path .build/release).Path 'LocalThEn-Basic-v1.4.1-Windows-x64'
New-Item -ItemType Directory -Path $app -Force | Out-Null
# Reuse only the verified offline dependencies. Compile the app and copy workers/docs from this commit.
foreach ($folder in @('runtime','tools','licenses','models')) { Copy-Item -LiteralPath "$base/$folder" -Destination $app -Recurse -Force }
$python = "$app/runtime/python/python.exe"
& $python -I -B -c 'import sys; from pathlib import Path; sys.path.insert(0, "windows"); from pathumma import verify_model; verify_model(Path(sys.argv[1]))' "$app/models/pathumma-streaming-int8"
if ($LASTEXITCODE -ne 0) { throw 'Pathumma identity or checksum verification failed.' }
$lock = Get-Content windows/assets-lightweight.json -Raw | ConvertFrom-Json
foreach ($asset in @(@("$app/models/$($lock.chinda.file)", $lock.chinda.sha256), @("$app/models/whisper-tiny/model.bin", $lock.speech.model_sha256))) {
    if ((Get-FileHash -LiteralPath $asset[0] -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[1]) { throw "Checksum mismatch: $($asset[0])" }
}
./scripts/build-windows.ps1 -Test -OutputDirectory $app
if ((Get-Item "$app/LocalThEn.exe").VersionInfo.FileVersion -ne '1.4.1.0') { throw 'Wrong executable version.' }
foreach ($test in @('SpeechUnitTests.py','PathummaUnitTests.py')) {
    & $python -I -B "Tests/$test"
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed: $test" }
}
& "$app/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Portable integration verification failed.' }
& $python -I -B Tests/SpeechProtocolTests.py "$app/models/pathumma-streaming-int8" "$app/models/whisper-tiny" "$app/speech_worker.py"
if ($LASTEXITCODE -ne 0) { throw 'Speech protocol verification failed.' }
& $python -I -B Tests/SpeechFixtureTests.py "$app/models/pathumma-streaming-int8" "$app/models/whisper-tiny" "$app/speech_worker.py" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real speech fixtures failed.' }
& $python -I -B Tests/PathummaStreamingTests.py "$app/models/pathumma-streaming-int8" macos/Tests/fixtures/thai.wav macos/Tests/fixtures/english.wav
if ($LASTEXITCODE -ne 0) { throw 'Real incremental mixed speech failed.' }
if (Get-ChildItem $app -Recurse -Name | Where-Object { $_ -match 'typhoon' }) { throw 'Typhoon files remain in the Windows package.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$app.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
if ((Get-Item $zip).Length -ge 2GB) { throw 'Complete ZIP exceeds GitHub asset limit.' }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $([IO.Path]::GetFileName($zip))`n", [Text.Encoding]::ASCII)
Expand-Archive $zip -DestinationPath .build/release/verified
$verified = (Resolve-Path .build/release/verified/LocalThEn-Basic-v1.4.1-Windows-x64).Path
& "$verified/VerifyLocalThEn.exe"
if ($LASTEXITCODE -ne 0) { throw 'Extracted package verification failed.' }
Write-Output "Verified complete Basic v1.4.1 ZIP: $hash"
