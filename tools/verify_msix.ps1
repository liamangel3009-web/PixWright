param(
    [string]$Msix = (Join-Path (Split-Path $PSScriptRoot -Parent) "dist\PixWright-1.0.0.0-x64.msix"),
    [string]$VerifyDir = (Join-Path (Split-Path $PSScriptRoot -Parent) "test-artifacts\msix-verify")
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$makeappx = Join-Path $root "test-artifacts\buildtools\bin\10.0.26100.0\x64\makeappx.exe"
$signtool = Join-Path $root "test-artifacts\buildtools\bin\10.0.26100.0\x64\signtool.exe"
if (Test-Path $VerifyDir) { Remove-Item -Recurse -Force $VerifyDir }
Write-Output "Unpacking $Msix ..."
& $makeappx unpack /p $Msix /d $VerifyDir | Select-Object -Last 2
Write-Output "--- package contents ---"
Get-ChildItem -Recurse $VerifyDir -File | ForEach-Object {
    "{0} ({1:N0} bytes)" -f $_.FullName.Substring($VerifyDir.Length + 1), $_.Length
}
Write-Output "--- manifest identity ---"
[xml]$manifest = Get-Content -Raw (Join-Path $VerifyDir "AppxManifest.xml")
$manifest.Package.Identity | Format-List Name, Publisher, Version, ProcessorArchitecture
Write-Output "--- signature check (self-signed dev certificate is not trusted automatically) ---"
& $signtool verify /pa /v $Msix 2>&1 | Select-Object -First 10
