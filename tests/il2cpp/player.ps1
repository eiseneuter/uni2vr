# Exercise the packaged launcher and a local, self-terminating synthetic Unity player.
[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(Mandatory,ParameterSetName='Run')][string]$Player,
    [Parameter(ParameterSetName='Run')][string]$Launcher = "$PSScriptRoot\..\..\build\Uni2VR.exe",
    [Parameter(Mandatory,ParameterSetName='Verify')][string]$Logs
)
$ErrorActionPreference = 'Stop'
if ($PSCmdlet.ParameterSetName -eq 'Run') {
    $exe = (Resolve-Path -LiteralPath $Player).Path
    if ([IO.Path]::GetFileName($exe) -ne 'UniProbe32.exe' -or
        !(Test-Path -LiteralPath (Join-Path (Split-Path $exe) 'GameAssembly.dll'))) {
        throw 'Use the synthetic Win32 IL2CPP player described in tests\il2cpp\README.md.'
    }
    if (Get-Process -Name Uni2VR*,UniProbe32 -ErrorAction SilentlyContinue) {
        throw 'Close existing launcher and test player sessions first.'
    }
    $root = (New-Item -ItemType Directory -Path "$PSScriptRoot\..\..\build\abi\player-$([guid]::NewGuid())" -Force).FullName
    $Logs = Join-Path $root 'logs'
    $old = $env:UNI2VR_DATA
    try {
        $env:UNI2VR_DATA = $root
        $run = Start-Process -FilePath (Resolve-Path -LiteralPath $Launcher).Path -WindowStyle Hidden -PassThru -ArgumentList @(
            '--start', ('"' + $exe + '"'), '1', '40', '"-screen-fullscreen 0 -screen-width 640 -screen-height 400"'
        )
        if (!$run.WaitForExit(50000) -or $run.ExitCode -ne 0) { throw "Launcher failed. See $Logs" }
    } finally {
        $env:UNI2VR_DATA = $old
    }
}
$log = Get-Content -Raw -LiteralPath (Join-Path $Logs 'UniProbe32.log')
foreach ($marker in @('simulate=1, 32 bit', 'x86 IL2CPP frame callbacks active', 'session ready', 'world cameras 1',
                    'sim panel at', 'x86 IL2CPP frame callbacks stopped')) {
    if (!$log.Contains($marker)) { throw "Missing '$marker' in $Logs" }
}
if ($log -match 'frame error:|host: |Exception|Error at startup') { throw "Runtime errors in $Logs" }
$left = Get-FileHash -LiteralPath (Join-Path $Logs 'sim_left.bmp')
$right = Get-FileHash -LiteralPath (Join-Path $Logs 'sim_right.bmp')
if ($left.Hash -eq $right.Hash) { throw 'The test scene should produce distinct eye captures.' }
Write-Output "PASS - packaged Win32 IL2CPP simulation, eye captures and shutdown ($Logs)"
