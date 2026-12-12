[CmdletBinding()]
param([switch]$Publish)
# Advance uses the GPU package pipeline, separate from Basic CPU.
& (Join-Path $PSScriptRoot "release-advance-offline.ps1") -Publish:$Publish
