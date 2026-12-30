# Windows PowerShell x64. Load the compiled launcher as a library, never call Main or Engine.Launch.
param([Parameter(Mandatory)][string]$Launcher)
$ErrorActionPreference = "Stop"
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Launcher).Path))
$plan = $assembly.GetType("GUVR.App.LaunchPlan", $true)
$game = $assembly.GetType("GUVR.App.Game", $true)
# Keep the fixture independent of any installed Steam cache.
$game.GetField("vrKnown", "NonPublic,Static").SetValue($null, [Collections.Generic.HashSet[string]]::new())
$root = Join-Path $PSScriptRoot ([Guid]::NewGuid().ToString("N"))
$steam = Join-Path $root "steamapps"
$dir = Join-Path $steam "common\Sample Game"
$exe = Join-Path $dir "Play Me.exe"
$data = Join-Path $dir "Play Me_Data\globalgamemanagers"

function Assert-Uni2VRBlocked($result) {
    if (!$result.Error -or $result.Url -or $result.Player) { throw "Expected a refused launch" }
}

try {
    [IO.Directory]::CreateDirectory((Split-Path $data)) | Out-Null
    [IO.File]::WriteAllText((Join-Path $steam "appmanifest_421.acf"),
        '"AppState" { "appid" "421" "name" "Test Title" "installdir" "Sample Game" }')
    [IO.File]::WriteAllText($data, "2022.3.15f1")
    $image = [byte[]]::new(512)
    $image[0] = 77
    $image[1] = 90
    $image[60] = 128
    $image[128] = 80
    $image[129] = 69
    $image[132] = 0x64
    $image[133] = 0x86
    $image[150] = 2
    $image[152] = 11
    $image[153] = 2
    [IO.File]::WriteAllBytes($exe, $image)
    $target = $plan::PrefixGame($exe)
    if (!$target.Ok -or $target.AppId -ne "421" -or $target.Name -ne "Test Title" -or $target.Unity -ne "2022.3.15f1") {
        throw "Did not recognize synthetic Steam player"
    }
    foreach ($plain in $false, $true) {
        $normal = $plan::For($exe, $target.AppId, "", $plain, $false, $null)
        if ($normal.Url -ne "steam://rungameid/421" -or $normal.Player) { throw "Normal Steam launch changed" }
        $direct = $plan::For($exe, $target.AppId, "stale-store-id", $plain, $false, $target)
        if ($direct.Error -or $direct.Url -or $direct.Player.Exe -cne $exe -or $direct.Player.StoreApp -or $direct.Player.AppId) {
            throw "Expected only the exact player with Steam's inherited environment"
        }
    }
    $forced = $plan::For($exe, "421", "", $false, $true, $null)
    if ($forced.Player.AppId -ne "421" -or $forced.Url) { throw "Normal Force11 launch changed" }
    $other = Join-Path $dir "Other\Play Me.exe"
    [IO.Directory]::CreateDirectory((Join-Path $dir "Other\Play Me_Data")) | Out-Null
    [IO.File]::Copy($exe, $other)
    [IO.File]::Copy($data, (Join-Path $dir "Other\Play Me_Data\globalgamemanagers"))
    Assert-Uni2VRBlocked ($plan::For($other, "421", "", $false, $false, $target))
    foreach ($marker in "EasyAntiCheat", "EasyAntiCheat_EOS", "BattlEye") {
        $folder = Join-Path $dir $marker
        [IO.Directory]::CreateDirectory($folder) | Out-Null
        if (!$plan::Problem($plan::PrefixGame($exe))) { throw "Allowed protected game" }
        Assert-Uni2VRBlocked ($plan::For($exe, "421", "", $false, $false, $target))
        [IO.Directory]::Delete($folder)
    }
    $image[132] = 0x4c
    $image[133] = 1
    $image[153] = 1
    [IO.File]::WriteAllBytes($exe, $image)
    [IO.File]::WriteAllBytes((Join-Path $dir "GameAssembly.dll"), [byte[]]::new(0))
    Assert-Uni2VRBlocked ($plan::For($exe, "421", "", $false, $false, $target))
    [IO.File]::Delete((Join-Path $dir "GameAssembly.dll"))
    [IO.File]::Delete($data)
    Assert-Uni2VRBlocked ($plan::For($exe, "421", "", $false, $false, $target))
    Write-Output "OK same-prefix and Windows launch plans for synthetic Steam manifest"
}
finally {
    if ((Test-Path -LiteralPath $root) -and (Split-Path (Resolve-Path -LiteralPath $root).Path) -eq $PSScriptRoot) {
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
