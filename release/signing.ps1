# Shared by release.ps1. The private key stays on the release machine, outside the repo.

function Get-SigningKeyPath {
    Join-Path $env:USERPROFILE ".thanlong3d\update-signing-key.xml"
}

function New-SigningKey([string]$KeyPath, [string]$PublicSourcePath) {
    if (Test-Path $KeyPath) { throw "A signing key already exists: $KeyPath" }
    New-Item -ItemType Directory -Force (Split-Path -Parent $KeyPath) | Out-Null
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(3072)
    try {
        $rsa.PersistKeyInCsp = $false
        [IO.File]::WriteAllText($KeyPath, $rsa.ToXmlString($true))
        $public = $rsa.ToXmlString($false)
    } finally { $rsa.Dispose() }

    # Only the current Windows user may read it.
    & icacls.exe $KeyPath /inheritance:r /grant:r "$([Security.Principal.WindowsIdentity]::GetCurrent().Name):F" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Could not restrict access to $KeyPath" }

    $source = @"
namespace DesktopDragon3D
{
    // Public half of the release signing key. Installed apps only accept updates signed with the
    // matching private key, so changing this cuts off everyone who runs an older version.
    internal static class UpdateKey
    {
        public const string PublicXml = "$public";
    }
}
"@
    [IO.File]::WriteAllText($PublicSourcePath, $source.Replace("`r`n", "`n"))
}

function New-SignedManifest([string]$Version, [string]$ExePath, [string]$Notes, [string]$KeyPath, [string]$OutPath) {
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    $sha = (Get-FileHash -Algorithm SHA256 $ExePath).Hash.ToLowerInvariant()
    $size = (Get-Item $ExePath).Length

    # Where each embedded picture sits, so that installed apps can skip the ones they already have.
    $partsFile = [IO.Path]::GetTempFileName()
    try {
        Start-Process $ExePath -ArgumentList "--describe-parts `"$partsFile`"" -Wait
        $parts = [IO.File]::ReadAllText($partsFile)
    } finally { Remove-Item $partsFile }
    if (-not $parts) { throw "The new exe did not describe its parts." }

    $payload = "product=ThanLong3D`nversion=$Version`nsize=$size`nsha256=$sha`n${parts}notes:`n$Notes`n"
    $bytes = $utf8.GetBytes($payload)

    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
    try {
        $rsa.PersistKeyInCsp = $false
        $rsa.FromXmlString([IO.File]::ReadAllText($KeyPath))
        $signature = [Convert]::ToBase64String($rsa.SignData($bytes, "SHA256"))
    } finally { $rsa.Dispose() }
    [IO.File]::WriteAllBytes($OutPath, $utf8.GetBytes("TL3D-UPDATE 1`n$signature`n") + $bytes)
}
