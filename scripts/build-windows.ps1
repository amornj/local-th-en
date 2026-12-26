[CmdletBinding()]
param([switch]$Test, [switch]$TestPasteCompatibility, [string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:OS -ne 'Windows_NT') { throw 'This build requires Windows x64 and .NET Framework 4.8.' }
$projectRoot = Split-Path -Parent $PSScriptRoot
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Enable .NET Framework 4.8 before building.' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $projectRoot 'dist\LocalThEn-Windows-x64' }
elseif (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot $OutputDirectory }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$toolDirectory = Join-Path $projectRoot '.build\tools'
New-Item -ItemType Directory -Force -Path $toolDirectory | Out-Null
$iconTool = Join-Path $toolDirectory 'CreateIcon.exe'
& $compiler /nologo /target:exe "/out:$iconTool" "/reference:$frameworkRoot\System.Drawing.dll" (Join-Path $projectRoot 'windows\AppIcon.cs') (Join-Path $PSScriptRoot 'CreateIcon.cs')
if ($LASTEXITCODE -ne 0) { throw 'Icon tool build failed.' }
$iconPath = Join-Path $OutputDirectory 'LocalThEn.ico'
& $iconTool $iconPath
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'windows') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$references = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Net.Http.dll')
$common = @('/nologo','/platform:x64','/optimize+','/warn:4','/utf8output','/codepage:65001')
foreach ($reference in $references) { $common += "/reference:$frameworkRoot\$reference" }
foreach ($reference in @('UIAutomationClient.dll','UIAutomationTypes.dll','WindowsBase.dll')) { $common += "/reference:$frameworkRoot\WPF\$reference" }
& $compiler @common /target:winexe "/out:$OutputDirectory\LocalThEn.exe" "/win32manifest:$projectRoot\windows\app.manifest" "/win32icon:$iconPath" @sources
if ($LASTEXITCODE -ne 0) { throw 'Windows app build failed.' }
foreach ($name in @('speech_worker.py','pruksa.py','thai_text.py','thai_numbers.py','assets-lightweight.json','assets-pruksa.json','requirements.txt','THIRD-PARTY-NOTICES.md','START-HERE.txt')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot "windows\$name") -Destination $OutputDirectory -Force
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination (Join-Path $OutputDirectory 'README.md') -Force
$configuration = '<?xml version="1.0" encoding="utf-8"?><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" /></startup></configuration>'
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'LocalThEn.exe.config'), $configuration)
& $compiler @common /target:exe /main:LocalThEn.PortableSmoke "/out:$OutputDirectory\VerifyLocalThEn.exe" @sources (Join-Path $projectRoot 'Tests\PortableSmoke.cs')
if ($LASTEXITCODE -ne 0) { throw 'Portable verifier build failed.' }
Write-Output "Built $OutputDirectory\LocalThEn.exe"
if ($Test) {
    $testDirectory = Join-Path $projectRoot '.build\tests'
    New-Item -ItemType Directory -Force -Path $testDirectory | Out-Null
    & $compiler @common /target:exe /main:LocalThEn.WindowsTests "/out:$testDirectory\WindowsTests.exe" @sources (Join-Path $projectRoot 'Tests\WindowsTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & (Join-Path $testDirectory 'WindowsTests.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Windows tests failed.' }
}
if ($TestPasteCompatibility) {
    $testDirectory = Join-Path $projectRoot '.build\tests'
    New-Item -ItemType Directory -Force -Path $testDirectory | Out-Null
    & $compiler @common /target:exe /main:LocalThEn.PasteCompatibilityTests "/out:$testDirectory\PasteCompatibilityTests.exe" @sources (Join-Path $projectRoot 'Tests\PasteCompatibilityTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Compatibility paste test build failed.' }
    & (Join-Path $testDirectory 'PasteCompatibilityTests.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Compatibility paste integration tests failed.' }
}
