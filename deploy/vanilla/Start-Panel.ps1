[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$Listen = '127.0.0.2:8462',
    [string]$Lan = '127.0.0.0/8',
    [string]$DataDir = (Join-Path $env:LOCALAPPDATA 'Unified-Community\Server'),
    [ValidateRange(1024, 60000)][int]$FirstPort = 24642,
    [switch]$Check
)
$ErrorActionPreference = 'Stop'
$panel = Join-Path $PSScriptRoot 'vanilla-panel.exe'
$config = Join-Path $DataDir 'config.json'
if (-not (Test-Path -LiteralPath $config -PathType Leaf)) {
    if (-not $GameDir) { $GameDir = Read-Host 'Stardew Valley 1.6.15 game folder' }
    $game = (Resolve-Path -LiteralPath $GameDir).Path
    $secret = Read-Host 'Set the owner password (12 or more characters)' -AsSecureString
    $savedEncoding = $OutputEncoding
    try {
        $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
        ([pscredential]::new('owner',$secret)).GetNetworkCredential().Password |
            & $panel -init -game $game -config $config -listen $Listen -lan $Lan -first-port $FirstPort
        if ($LASTEXITCODE) { throw 'Panel setup failed.' }
    } finally {
        $OutputEncoding = $savedEncoding
        $secret.Dispose()
    }
} elseif ($PSBoundParameters.ContainsKey('Listen') -or $PSBoundParameters.ContainsKey('Lan') -or $PSBoundParameters.ContainsKey('FirstPort')) {
    throw 'The existing panel uses its private config.json. No network settings were changed.'
}
if ($Check) { & $panel -config $config -check } else { & $panel -config $config }
if ($LASTEXITCODE) { throw "Panel stopped with code $LASTEXITCODE." }
