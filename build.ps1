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
    "/resource:$dir\assets\shop_icons_atlas.png,shop_icons_atlas.png",
    "/resource:$dir\assets\shop_icons_phoenix.png,shop_icons_phoenix.png",
    "/resource:$dir\assets\shop_icons_wukong.png,shop_icons_wukong.png"
)

for ($p = 0; $p -lt 9; $p++) {
    $resArgs += "/resource:$dir\assets\head_tier$p.png,head_tier$p.png"
    $resArgs += "/resource:$dir\assets\head_sleep_tier$p.png,head_sleep_tier$p.png"
    $resArgs += "/resource:$dir\assets\head_roar_tier$p.png,head_roar_tier$p.png"
    $resArgs += "/resource:$dir\assets\body_tier$p.png,body_tier$p.png"
    $resArgs += "/resource:$dir\assets\leg_tier$p.png,leg_tier$p.png"
}

for ($s = 1; $s -le 5; $s++) {
    foreach ($part in "head", "body", "wing", "tail", "leg", "portrait") {
        $resArgs += "/resource:$dir\assets\phoenix_${part}_$s.png,phoenix_${part}_$s.png"
    }
    if (Test-Path "$dir\assets\dragon_portrait_$s.png") {
        $resArgs += "/resource:$dir\assets\dragon_portrait_$s.png,dragon_portrait_$s.png"
    }
}

for ($s = 1; $s -le 5; $s++) {
    foreach ($part in "head", "body", "tail", "leg_front", "leg_back", "portrait") {
        $resArgs += "/resource:$dir\assets\goat_${part}_$s.png,goat_${part}_$s.png"
    }
}
$resArgs += "/resource:$dir\assets\goat_armor_5.png,goat_armor_5.png"
foreach ($file in "pikachu_idle_1.jpg", "pikachu_idle_1_alpha.png") { $resArgs += "/resource:$dir\assets\$file,$file" }
for ($s = 1; $s -le 5; $s++) {
    foreach ($file in "pikachu_portrait_$s.png", "pikachu_fly_$s.jpg", "pikachu_fly_${s}_alpha.png",
        "pikachu_sleep_$s.jpg", "pikachu_sleep_${s}_alpha.png", "pikachu_thunder_$s.jpg", "pikachu_thunder_${s}_alpha.png",
        "wukong_idle_$s.png", "wukong_skin_$s.png", "wukong_mask_$s.png") {
        $resArgs += "/resource:$dir\assets\$file,$file"
    }
}
$resArgs += "/resource:$dir\assets\arena_thienvandai.jpg,arena_thienvandai.jpg"
$resArgs += "/resource:$dir\assets\arena_thienvandai_small.jpg,arena_thienvandai_small.jpg"
foreach ($s in 1, 2, 4, 5) { $resArgs += "/resource:$dir\assets\demon_skin_$s.png,demon_skin_$s.png"; $resArgs += "/resource:$dir\assets\demon_look_$s.png,demon_look_$s.png" }     # nobody has drawn star 3 yet

$resArgs += "$dir\AppVersion.cs"
$resArgs += "$dir\UpdateKey.cs"
$resArgs += "$dir\AppUpdater.cs"
$resArgs += "$dir\DragonModels.cs"
$resArgs += "$dir\FrameEngine.cs"
$resArgs += "$dir\Gear3D.cs"
$resArgs += "$dir\GearModels.cs"
$resArgs += "$dir\MascotEffects.cs"
$resArgs += "$dir\MascotSkins.cs"
$resArgs += "$dir\MascotWardrobe.cs"
$resArgs += "$dir\MascotTurn.cs"
$resArgs += "$dir\ShopIcons.cs"
$resArgs += "$dir\PhoenixMascot.cs"
$resArgs += "$dir\GoatFur.cs"
$resArgs += "$dir\GoatMascot.cs"
$resArgs += "$dir\PictureMascot.cs"
$resArgs += "$dir\PikachuMascot.cs"
$resArgs += "$dir\CloudBank.cs"
$resArgs += "$dir\NestCloud.cs"
$resArgs += "$dir\DragonStroll.cs"
$resArgs += "$dir\WukongRig.cs"
$resArgs += "$dir\WukongGear.cs"
$resArgs += "$dir\WukongBody.cs"
$resArgs += "$dir\WukongMoves.cs"
$resArgs += "$dir\WukongMascot.cs"
$resArgs += "$dir\WukongFlight.cs"
$resArgs += "$dir\WukongAttack.cs"
$resArgs += "$dir\WukongArts.cs"
$resArgs += "$dir\WukongSkills.cs"
$resArgs += "$dir\WukongPeaches.cs"
$resArgs += "$dir\RavenGear.cs"
$resArgs += "$dir\RavenBody.cs"
$resArgs += "$dir\RavenMascot.cs"
$resArgs += "$dir\DemonAtlas.cs"
$resArgs += "$dir\DemonShape.cs"
$resArgs += "$dir\DemonBody.cs"
$resArgs += "$dir\DemonAura.cs"
$resArgs += "$dir\DemonMascot.cs"
$resArgs += "$dir\MascotCatalog.cs"
$resArgs += "$dir\GiftCodes.cs"
$resArgs += "$dir\PortalSurface.cs"
$resArgs += "$dir\PortalEntrance.cs"
$resArgs += "$dir\SecurityVault.cs"
$resArgs += "$dir\CombatAndMultiplayer.cs"
$resArgs += "$dir\MascotSkills.cs"
$resArgs += "$dir\PkStage.cs"
$resArgs += "$dir\PkArena.cs"
$resArgs += "$dir\GoatSkills.cs"
$resArgs += "$dir\RockArt.cs"
$resArgs += "$dir\PkEffects.cs"
$resArgs += "$dir\PkVolt.cs"
$resArgs += "$dir\PkScene.cs"
$resArgs += "$dir\PkArenaForm.cs"
$resArgs += "$dir\UiKit.cs"
$resArgs += "$dir\ChatMediaAndStickers.cs"
$resArgs += "$dir\TikTokMiniApp.cs"
$resArgs += "$dir\SecureBox.cs"
$resArgs += "$dir\FriendWire.cs"
$resArgs += "$dir\FriendHub.cs"
$resArgs += "$dir\FriendsForm.cs"
$resArgs += "$dir\MultiplayerLobbyForm.cs"
$resArgs += "$dir\CloudAndHubForms.cs"
$resArgs += "$dir\ShopFittingRoomForm.cs"
$resArgs += "$dir\MascotRoomForm.cs"
$resArgs += "$dir\DesktopDragon.cs"

Write-Host "Compiling v5 Pro HD Spine-Mesh DesktopDragon.exe..."
& $csc @resArgs

if ($LASTEXITCODE -eq 0) {
    Write-Host "Build succeeded: $dir\DesktopDragon.exe"
} else {
    throw "Build failed with exit code $LASTEXITCODE"
}
