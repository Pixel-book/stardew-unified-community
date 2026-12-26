[CmdletBinding()]
param(
    [string] $GameDir,
    [string] $StateDir = (Join-Path $env:LOCALAPPDATA 'StardewUnified\vanilla-farm'),
    [string] $FarmName = 'Acorn',
    [ValidateSet('Standard', 'Riverland', 'Forest', 'Hilltop', 'Wilderness', 'FourCorners', 'Beach', 'Meadowlands')]
    [string] $FarmType = 'Standard',
    [ValidateRange(1, 7)][int] $Cabins = 2,
    [Alias('ImportPath')][string] $ImportDir,
    [string] $RecoverFrom,
    [string] $ExportTo,
    [string] $ImportSlot,
    [switch] $PreviousDay,
    [switch] $RebuildInfo,
    [switch] $PrepareOnly,
    [ValidateRange(0, 7)][int] $MinCabins = 0,
    [switch] $RelocateDebris,
    [switch] $PlayableOwner,
    [string] $BindAddress = '127.0.0.1',
    [ValidateRange(1024, 65535)][int] $Port = 24642,
    [ValidateRange(1024, 65535)][int] $BackendPort = 24643,
    [string] $AllowIps = '127.0.0.1',
    [ValidateSet('pause', 'last-save')][string] $EmptyMode = 'pause',
    [ValidateRange(0, 86400)][int] $IdleSeconds = 300,
    [ValidateRange(0, 86400)][int] $QuitAfterSeconds = 0,
    [string] $StopFile,
    [string] $RelayUpstream
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$edge = Join-Path $PSScriptRoot 'vanilla-edge.exe'
if ($BindAddress -ne '127.0.0.1' -and !$PSBoundParameters.ContainsKey('AllowIps')) {
    throw 'Set -AllowIps to a comma-separated list of trusted IPv4 addresses.'
}
$edgeArgs = @('-listen', "$($BindAddress):$Port", '-allow', $AllowIps)
if ($StopFile) {
    if ($PrepareOnly -or $RecoverFrom -or $ExportTo) { throw 'Use -StopFile only when running the listener.' }
    $edgeArgs += @('-stop-file', $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StopFile))
}
if ($QuitAfterSeconds -gt 0) { $edgeArgs += @('-quit-after', "$($QuitAfterSeconds)s") }
if ($RelayUpstream) {
    if ($GameDir -or $ImportDir -or $PrepareOnly -or $PlayableOwner -or $RecoverFrom -or $ExportTo) { throw 'A relay must not be configured with a game or save.' }
    & $edge @edgeArgs -upstream $RelayUpstream
    exit $LASTEXITCODE
}
$statePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StateDir)
if ($PlayableOwner -and $MinCabins -gt 6) { throw 'A playable owner leaves room for at most six guest cabins.' }
$hostPath = Join-Path $PSScriptRoot 'host\Unified.VanillaHost.dll'
if (!(Test-Path -LiteralPath $hostPath)) { throw 'Install the full Windows server bundle.' }
$runtime = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
if ($PSBoundParameters.ContainsKey('ExportTo')) {
    if (!$ExportTo -or !$PSBoundParameters.ContainsKey('StateDir') -or $RecoverFrom -or $ImportDir -or $ImportSlot -or
        $PreviousDay -or $RebuildInfo -or $PrepareOnly -or $PSBoundParameters.ContainsKey('FarmName') -or $PSBoundParameters.ContainsKey('FarmType')) {
        throw 'Use -ExportTo with an offline -StateDir and no import or farm selection.'
    }
    $archivePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ExportTo)
    & $runtime $hostPath --export --state $statePath --output $archivePath
    exit $LASTEXITCODE
}
if ($RecoverFrom) {
    if (!$PSBoundParameters.ContainsKey('StateDir') -or $ImportDir -or $ImportSlot -or $PreviousDay -or $RebuildInfo -or
        $PSBoundParameters.ContainsKey('FarmName') -or $PSBoundParameters.ContainsKey('FarmType')) {
        throw 'Use -RecoverFrom with a new -StateDir and no farm or import selection.'
    }
    $oldState = (Resolve-Path -LiteralPath $RecoverFrom).ProviderPath
    & $runtime $hostPath --prepare --state $statePath --recover-from $oldState --playable-owner $PlayableOwner.IsPresent.ToString()
    exit $LASTEXITCODE
}
if (!$GameDir -or !(Test-Path -LiteralPath (Join-Path $GameDir 'Stardew Valley.dll')) -or
    !(Test-Path -LiteralPath (Join-Path $GameDir 'Content') -PathType Container)) {
    throw 'Pass -GameDir with your own installation containing Stardew Valley.dll and Content.'
}
$gamePath = (Resolve-Path -LiteralPath $GameDir).ProviderPath
$edgeArgs += @('-upstream', "127.0.0.1:$BackendPort", '--', $runtime, $hostPath,
               '--game', $gamePath, '--state', $statePath, '--port', "$BackendPort",
               '--empty-mode', $EmptyMode, '--idle-exit', "$IdleSeconds")
if ($ImportDir) {
    if ($PSBoundParameters.ContainsKey('FarmName') -or $PSBoundParameters.ContainsKey('FarmType')) {
        throw 'Use -ImportDir without -FarmName or -FarmType.'
    }
    $source = @('--import', $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ImportDir))
    if ($ImportSlot) { $source += @('--import-slot', $ImportSlot) }
    if ($PreviousDay) { $source += @('--import-day', 'previous') }
    if ($RebuildInfo) { $source += @('--rebuild-info', 'true') }
    if ($PrepareOnly) {
        if ($PlayableOwner) { $source += @('--playable-owner', 'true') }
        & $runtime $hostPath --prepare --state $statePath @source
        exit $LASTEXITCODE
    }
    $edgeArgs += $source
} elseif ($PrepareOnly -or $ImportSlot -or $PreviousDay -or $RebuildInfo) {
    throw 'Save preparation and selection require -ImportPath.'
} elseif ($PSBoundParameters.ContainsKey('FarmName') -or !(Test-Path -LiteralPath (Join-Path $statePath '.farm-slot'))) {
    if ($PlayableOwner) { throw 'Use -PlayableOwner with an imported or existing farm.' }
    $edgeArgs += @('--new-farm', $FarmName, '--cabins', "$Cabins", '--farm-type', $FarmType)
}
$edgeArgs += @('--min-cabins', "$MinCabins")
if ($PlayableOwner) { $edgeArgs += @('--playable-owner', 'true') }
if ($RelocateDebris) { $edgeArgs += @('--relocate-debris', 'true') }
$oldConserve = $env:DOTNET_GCConserveMemory
try {
    $env:DOTNET_GCConserveMemory = '5'
    & $edge @edgeArgs
    $exitCode = $LASTEXITCODE
} finally {
    $env:DOTNET_GCConserveMemory = $oldConserve
}
exit $exitCode
