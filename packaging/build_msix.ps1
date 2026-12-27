param(
    [string]$PublishDir = (Join-Path (Split-Path $PSScriptRoot -Parent) "dist\PixWright"),
    [string]$OutputDir = (Join-Path (Split-Path $PSScriptRoot -Parent) "dist"),
    [string]$IdentityName = "PixWright.DevPlaceholder",
    [string]$Publisher = "CN=PixWrightDevPlaceholder",
    [string]$PublisherDisplayName = "PixWright Development",
    [string]$DisplayName = "PixWright",
    [string]$Version = "1.0.0.0",
    [string]$ConfigPath = "",
    [string]$MakeAppxPath = "",
    [string]$SignToolPath = "",
    [string]$PfxPath = "",
    [string]$PfxPassword = "",
    [switch]$SkipSign
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$template = Join-Path $PSScriptRoot "AppxManifest.template.xml"
$stage = Join-Path $root "packaging\stage\PixWright.msix.layout"
$assetsSource = Join-Path $PSScriptRoot "Assets"

if (-not $ConfigPath) {
    $ConfigPath = Join-Path $PSScriptRoot "store-identity.json"
    if (-not (Test-Path $ConfigPath)) {
        $ConfigPath = Join-Path $PSScriptRoot "store-identity.example.json"
    }
}
$identity = Get-Content -Raw -Path $ConfigPath | ConvertFrom-Json
if ($IdentityName -eq "PixWright.DevPlaceholder" -and $identity.identityName -and $identity.identityName -notmatch "YOUR_") { $IdentityName = $identity.identityName }
if ($Publisher -eq "CN=PixWrightDevPlaceholder" -and $identity.publisher -and $identity.publisher -notmatch "YOUR_") { $Publisher = $identity.publisher }
if ($PublisherDisplayName -eq "PixWright Development" -and $identity.publisherDisplayName -and $identity.publisherDisplayName -notmatch "YOUR_") { $PublisherDisplayName = $identity.publisherDisplayName }
if ($DisplayName -eq "PixWright" -and $identity.displayName) { $DisplayName = $identity.displayName }
if ($Version -eq "1.0.0.0" -and $identity.version) { $Version = $identity.version }

function Find-BuildTool([string]$explicit, [string]$name) {
    if ($explicit -and (Test-Path $explicit)) { return $explicit }
    $candidates = @(
        (Join-Path $root "test-artifacts\buildtools\bin\10.0.26100.0\x64\$name"),
        (Join-Path $root "tools\buildtools\bin\10.0.26100.0\x64\$name"),
        (Join-Path $root "packaging\tools\bin\10.0.26100.0\x64\$name")
    )
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw "$name was not found. Download the Microsoft.Windows.SDK.BuildTools NuGet package (10.0.26100.1742) and pass -MakeAppxPath / -SignToolPath, or extract it to tools\buildtools."
}

$makeappx = Find-BuildTool $MakeAppxPath "makeappx.exe"
$signtool = if ($SkipSign) { "" } else { Find-BuildTool $SignToolPath "signtool.exe" }

if (-not (Test-Path (Join-Path $PublishDir "PixWright.exe"))) {
    throw "Published PixWright.exe not found in $PublishDir. Run the Release publish step first."
}

Write-Output "Staging MSIX layout..."
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets") | Out-Null

# Copy the application payload, excluding Visual Studio debug symbols and docs XML files.
Get-ChildItem -Path $PublishDir -File | Where-Object { $_.Extension -notin ".xml", ".pdb" } | ForEach-Object {
    Copy-Item $_.FullName -Destination $stage -Force
}
# If ADSJUMBO App ID / Store add-on ID are in store-identity.json, patch the packaged config copy only.
$packagedConfig = Join-Path $stage "pixwright.config.json"
if (Test-Path $packagedConfig) {
    $config = Get-Content -Raw -Path $packagedConfig | ConvertFrom-Json
    $changed = $false
    if ($identity.adsJumboAppId -and $identity.adsJumboAppId -notmatch "YOUR_") {
        $config.advertising.appId = $identity.adsJumboAppId
        if ($config.advertising.activationApproved -eq $false) {
            Write-Output "NOTE: AdsJumbo App ID was supplied, but activationApproved is still false in pixwright.config.json. Set it to true only after AdsJumbo approves activation."
        }
        $changed = $true
    }
    if ($identity.storeAddonProductId -and $identity.storeAddonProductId -notmatch "YOUR_") {
        $config.store.productId = $identity.storeAddonProductId
        $changed = $true
    }
    if ($identity.supportEmail -and $identity.supportEmail -notmatch "YOUR_") {
        $config.supportEmail = $identity.supportEmail
        $changed = $true
    }
    if ($changed) {
        $config | ConvertTo-Json -Depth 8 | Set-Content -Path $packagedConfig -Encoding UTF8
        Write-Output "Patched packaged pixwright.config.json with IDs from $ConfigPath"
    }
}
$licensesSource = Join-Path $PublishDir "Licenses"
if (Test-Path $licensesSource) {
    Copy-Item $licensesSource -Destination (Join-Path $stage "Licenses") -Recurse -Force
}
Copy-Item (Join-Path $assetsSource "*.png") -Destination (Join-Path $stage "Assets") -Force

# Expand manifest template.
$manifest = Get-Content -Raw -Path $template
$manifest = $manifest.Replace("{{IDENTITY_NAME}}", $IdentityName).Replace("{{PUBLISHER}}", $Publisher).Replace("{{PUBLISHER_DISPLAY_NAME}}", $PublisherDisplayName).Replace("{{DISPLAY_NAME}}", $DisplayName).Replace("{{VERSION}}", $Version)
Set-Content -Path (Join-Path $stage "AppxManifest.xml") -Value $manifest -Encoding UTF8

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$msixPath = Join-Path $OutputDir "PixWright-$Version-x64.msix"
Write-Output "Packing $msixPath ..."
& $makeappx pack /d $stage /p $msixPath /o
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed with exit code $LASTEXITCODE" }

if (-not $SkipSign) {
    if (-not $PfxPath) {
        $PfxPath = Join-Path $PSScriptRoot "dev-cert\PixWrightDev.pfx"
        if (-not $PfxPassword) { $PfxPassword = "PixWrightDevOnly!" }
    }
    if (-not (Test-Path $PfxPath)) { throw "Signing certificate not found: $PfxPath. Run packaging\new_dev_cert.ps1 or pass -PfxPath / -PfxPassword, or use -SkipSign." }
    Write-Output "Signing with $PfxPath ..."
    & $signtool sign /fd SHA256 /f $PfxPath /p $PfxPassword $msixPath
    if ($LASTEXITCODE -ne 0) { throw "signtool sign failed with exit code $LASTEXITCODE" }
}

$info = Get-Item $msixPath
Write-Output "MSIX ready: $($info.FullName) ($([math]::Round($info.Length / 1MB, 2)) MB)"
Write-Output "Identity: $IdentityName | Publisher: $Publisher | Version: $Version"
if ($IdentityName -match "DevPlaceholder" -or $Publisher -match "DevPlaceholder") {
    Write-Output "WARNING: This package uses DEVELOPMENT placeholder identity values and CANNOT be submitted to the Microsoft Store as-is. Use real Partner Center identity values (packaging\store-identity.json)."
}
