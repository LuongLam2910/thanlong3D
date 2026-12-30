$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
& .\build.ps1
$outDir = Join-Path $PSScriptRoot "qa-pikachu"
$process = Start-Process -FilePath (Join-Path $PSScriptRoot "DesktopDragon.exe") -ArgumentList @("--qa-pikachu-animation", ('"' + $outDir + '"')) -PassThru -Wait
if ($process.ExitCode -ne 0) { throw "Animation QA failed (exit $($process.ExitCode))" }
if (-not (Test-Path (Join-Path $outDir "QA_RESULTS.txt"))) { throw "Missing QA report" }
Get-Content (Join-Path $outDir "QA_RESULTS.txt")
Write-Host "QA key poses saved to $outDir"
