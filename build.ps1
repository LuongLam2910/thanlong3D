$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $dir

$running = Get-Process -Name "DesktopDragon" -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 350
}

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$resArgs = @(
    "/nologo",
    "/optimize+",
    "/target:winexe",
    "/out:$dir\DesktopDragon.exe",
    "/win32icon:$dir\dragon.ico",
    "/debug-",
    "/unsafe",
    "/reference:System.dll,System.Core.dll,System.Security.dll,System.Drawing.dll,System.Windows.Forms.dll",
    "/resource:$dir\assets\body_meta.cfg,body_meta.cfg",
    "/resource:$dir\assets\cloud_nest.png,cloud_nest.png",
    "/resource:$dir\assets\shop_icons_atlas.png,shop_icons_atlas.png",
    "/resource:$dir\assets\breath_vfx_atlas.png,breath_vfx_atlas.png",
    "/resource:$dir\assets\pikachu_idle.png,pikachu_idle.png",
    "/resource:$dir\assets\pikachu_run.png,pikachu_run.png",
    "/resource:$dir\assets\pikachu_attack.png,pikachu_attack.png",
    "/resource:$dir\assets\pikachu_sleep.png,pikachu_sleep.png",
    "/resource:$dir\assets\pikachu_ketchup.png,pikachu_ketchup.png"
)

for ($p = 0; $p -lt 9; $p++) {
    $resArgs += "/resource:$dir\assets\head_tier$p.png,head_tier$p.png"
    $resArgs += "/resource:$dir\assets\head_sleep_tier$p.png,head_sleep_tier$p.png"
    $resArgs += "/resource:$dir\assets\head_roar_tier$p.png,head_roar_tier$p.png"
    $resArgs += "/resource:$dir\assets\body_tier$p.png,body_tier$p.png"
    $resArgs += "/resource:$dir\assets\leg_tier$p.png,leg_tier$p.png"
}

for ($i = 1; $i -le 4; $i++) {
    $resArgs += "/resource:$dir\assets\hat_$i.png,hat_$i.png"
    $resArgs += "/resource:$dir\assets\armor_$i.png,armor_$i.png"
}

for ($s = 1; $s -le 5; $s++) {
    foreach ($part in "head", "body", "wing", "tail", "leg", "portrait") {
        $resArgs += "/resource:$dir\assets\phoenix_${part}_$s.png,phoenix_${part}_$s.png"
    }
    if (Test-Path "$dir\assets\dragon_portrait_$s.png") {
        $resArgs += "/resource:$dir\assets\dragon_portrait_$s.png,dragon_portrait_$s.png"
    }
}

$resArgs += "$dir\AppVersion.cs"
$resArgs += "$dir\UpdateKey.cs"
$resArgs += "$dir\AppUpdater.cs"
$resArgs += "$dir\DragonModels.cs"
$resArgs += "$dir\FrameEngine.cs"
$resArgs += "$dir\PhoenixMascot.cs"
$resArgs += "$dir\CinematicLightning.cs"
$resArgs += "$dir\PortalSurface.cs"
$resArgs += "$dir\PortalEntrance.cs"
$resArgs += "$dir\SecurityVault.cs"
$resArgs += "$dir\CombatAndMultiplayer.cs"
$resArgs += "$dir\MultiplayerLobbyForm.cs"
$resArgs += "$dir\CloudAndHubForms.cs"
$resArgs += "$dir\ShopFittingRoomForm.cs"
$resArgs += "$dir\MascotRoomForm.cs"
$resArgs += "$dir\PikachuMotion.cs"
$resArgs += "$dir\PikachuAnimationQa.cs"
$resArgs += "$dir\PikachuPet.cs"
$resArgs += "$dir\DesktopDragon.cs"

Write-Host "Compiling v5 Pro HD Spine-Mesh DesktopDragon.exe..."
& $csc @resArgs

if ($LASTEXITCODE -eq 0) {
    Write-Host "Build succeeded: $dir\DesktopDragon.exe"
} else {
    throw "Build failed with exit code $LASTEXITCODE"
}
