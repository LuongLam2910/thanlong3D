# Releases a new version to every user:  .\release.ps1 1.2.0
# Write what changed in release\notes.txt first. See README, "Phat hanh ban moi".
param(
    [Parameter(Mandatory = $true, Position = 0)][string]$Version,
    [switch]$NoPush
)
$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $dir
. "$dir\release\signing.ps1"

function Invoke-Git {
    $out = & git @args
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed" }
    $out
}

$tag = "v$Version"
$exe = "$dir\DesktopDragon.exe"
$manifest = "$dir\release\update.txt"
$versionFile = "$dir\AppVersion.cs"
$notesFile = "$dir\release\notes.txt"
$keyPath = Get-SigningKeyPath

# --- Checks. Nothing is changed until all of them pass.
if ($Version -notmatch '^\d{1,4}\.\d{1,4}\.\d{1,4}$') { throw "Version must look like 1.2.0" }
if (-not (Test-Path $keyPath)) { throw "Signing key not found: $keyPath. Copy it back from your backup." }

$dirty = @(Invoke-Git status --porcelain --untracked-files=no | Where-Object { $_.Substring(3) -ne "release/notes.txt" })
if ($dirty.Count -gt 0) { throw "Commit your code first. Uncommitted files:`n$($dirty -join "`n")" }

$branch = Invoke-Git rev-parse --abbrev-ref HEAD
if ($branch -ne "main") { throw "Release from main (you are on '$branch')." }
Invoke-Git fetch --quiet --tags origin
if ([int](Invoke-Git rev-list --count "HEAD..origin/main") -gt 0) { throw "GitHub has newer commits. Run 'git pull' first." }
if (Invoke-Git tag --list $tag) { throw "$tag was already released." }

$versionSource = [IO.File]::ReadAllText($versionFile)
$current = [version]([regex]::Match($versionSource, 'AssemblyVersion\("(\d+\.\d+\.\d+)').Groups[1].Value)
if ([version]$Version -le $current) { throw "Version must be higher than $current." }

$notes = [IO.File]::ReadAllText($notesFile).Replace("`r`n", "`n").Trim()
if (-not $notes) { throw "release\notes.txt is empty. Write what changed." }
if (Test-Path $manifest) {
    $previous = [IO.File]::ReadAllText($manifest)
    if ($previous.EndsWith("`nnotes:`n$notes`n")) { throw "release\notes.txt still describes the previous version." }
}

# --- Build, sign, and let the new exe check its own manifest.
$committed = $false
try {
    [IO.File]::WriteAllText($versionFile, [regex]::Replace($versionSource, '"\d+\.\d+\.\d+\.0"', "`"$Version.0`""))
    & "$dir\build.ps1"
    New-SignedManifest $Version $exe $notes $keyPath $manifest
    $check = Start-Process $exe -ArgumentList "--verify-update `"$manifest`" `"$exe`"" -Wait -PassThru
    if ($check.ExitCode -ne 0) { throw "The new exe rejects its own update file. Is this the right signing key?" }

    Invoke-Git add -- AppVersion.cs DesktopDragon.exe release/update.txt release/notes.txt
    Invoke-Git commit --quiet -m "release: $tag"
    $committed = $true
    Invoke-Git tag -a $tag -m $tag
} finally {
    if (-not $committed) {
        & git reset --quiet -- AppVersion.cs DesktopDragon.exe release/update.txt
        & git checkout --quiet -- AppVersion.cs DesktopDragon.exe
        if (& git ls-files release/update.txt) { & git checkout --quiet -- release/update.txt }
        elseif (Test-Path $manifest) { Remove-Item $manifest }
    }
}

if ($NoPush) {
    Write-Host "Prepared $tag. To publish: git push --atomic origin main $tag"
    return
}
Invoke-Git push --atomic origin main $tag
Write-Host "Pushed $tag. GitHub publishes it in about a minute: https://github.com/LuongLam2910/thanlong3D/actions"
