param(
    [string]$Subject = "CN=PixWrightDevPlaceholder",
    [string]$Password = "PixWrightDevOnly!",
    [string]$OutDir = (Join-Path $PSScriptRoot "dev-cert")
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Add-Type -AssemblyName System.Security

$rsa = [System.Security.Cryptography.RSA]::Create(2048)
$request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
    $Subject,
    $rsa,
    [System.Security.Cryptography.HashAlgorithmName]::SHA256,
    [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)

$request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $false))
$request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true))
$oids = [System.Security.Cryptography.OidCollection]::new()
[void]$oids.Add([System.Security.Cryptography.Oid]::new("1.3.6.1.5.5.7.3.3")) # Code Signing
$request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($oids, $false))
$request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509SubjectKeyIdentifierExtension]::new($request.PublicKey, $false))

$cert = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1), [DateTimeOffset]::UtcNow.AddYears(5))
$pfxPath = Join-Path $OutDir "PixWrightDev.pfx"
$cerPath = Join-Path $OutDir "PixWrightDev.cer"
[System.IO.File]::WriteAllBytes($pfxPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $Password))
[System.IO.File]::WriteAllBytes($cerPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))

Write-Output "Created DEVELOPMENT-ONLY signing certificate (not trusted automatically):"
Write-Output "  Subject : $($cert.Subject)"
Write-Output "  Thumb   : $($cert.Thumbprint)"
Write-Output "  PFX     : $pfxPath"
Write-Output "  CER     : $cerPath"
Write-Output "This certificate is for local test packages only. Do not use it for a real Store submission."
