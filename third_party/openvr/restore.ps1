# Only -Download permits network access. With no parameters, validate the cached package.
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory,ParameterSetName='Local')][string]$Source,
    [Parameter(Mandatory,ParameterSetName='Online')][switch]$Download
)
$ErrorActionPreference = 'Stop'
$commit = '0924064316de3effbcd1acf1e309182a2deb1c05'
$root = Join-Path $PSScriptRoot '..\..\build'
function Test-OpenVRHash([string]$File, [string]$Hash) {
    if (!(Test-Path -LiteralPath $File -PathType Leaf)) {
        throw "Missing $File. Run third_party\openvr\restore.ps1 -Download or -Source <SDK cache> first."
    }
    if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Hash) {
        throw "Wrong OpenVR SDK SHA256 for $File"
    }
}
Test-OpenVRHash (Join-Path $PSScriptRoot 'openvr.h') '1e6ed57199896cc1f7c5484e50fa18955e97be15be690beb28d998c877ead7fd'
$files = @(
    @{arch='x64'; platform='win64'; local='openvr_api.dll'; hash='bab8ac6ef64e68a9ca53315b0014d131088584b2efdfa6db511d67ec03cfcb4a'},
    @{arch='x86'; platform='win32'; local='win32\openvr_api.dll'; hash='ab696e4f218a95b3e396bc310f9fe6485df48c99c0969762083212b1e1f025a6'}
)
foreach ($item in $files) {
    $dir = Join-Path $root $item.arch
    $dest = Join-Path $dir 'uni2vr_openvr.dll'
    if ($Source -or $Download) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        $temp = Join-Path $dir ([IO.Path]::GetRandomFileName())
        try {
            if ($Source) {
                Copy-Item -LiteralPath (Join-Path $Source $item.local) -Destination $temp
            } else {
                $url = "https://raw.githubusercontent.com/ValveSoftware/openvr/$commit/bin/$($item.platform)/openvr_api.dll"
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temp
            }
            Test-OpenVRHash $temp $item.hash
            Move-Item -LiteralPath $temp -Destination $dest -Force
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
        }
    }
    Test-OpenVRHash $dest $item.hash
    Write-Output "Verified OpenVR $($item.arch) at $commit"
}
