$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Update-XiaobaConfig.ps1')
$package = Join-Path $PSScriptRoot 'xiaoba\native'
$manifestFile = Join-Path $package 'pet.json'
$spriteFile = Join-Path $package 'spritesheet.webp'
if (!(Test-Path -LiteralPath $manifestFile) -or !(Test-Path -LiteralPath $spriteFile)) {
    throw 'Xiaoba package files are missing.'
}
function Test-XiaobaInteger($Value, [int]$Expected) {
    return ($Value -is [int] -or $Value -is [long]) -and $Value -eq $Expected
}
$manifestBytes = [IO.File]::ReadAllBytes($manifestFile)
$manifestText = [Text.UTF8Encoding]::new($false, $true).GetString($manifestBytes).TrimStart([char]0xFEFF)
$manifest = $manifestText | ConvertFrom-Json
$layout = $manifest.spritesheetLayout
if (!$manifestText.TrimStart().StartsWith('{') -or
    $manifest.id -isnot [string] -or !$manifest.id.Equals('xiaoba') -or
    $manifest.spritesheetPath -isnot [string] -or !$manifest.spritesheetPath.Equals('spritesheet.webp') -or
    !(Test-XiaobaInteger $manifest.spriteVersionNumber 2) -or
    !(Test-XiaobaInteger $layout.columns 8) -or !(Test-XiaobaInteger $layout.rows 11) -or
    !(Test-XiaobaInteger $layout.cellWidth 192) -or !(Test-XiaobaInteger $layout.cellHeight 208) -or
    !(Test-XiaobaInteger $layout.lookDirectionCount 16) -or
    $manifest.lookDirections -isnot [array] -or $manifest.lookDirections.Count -ne 16) {
    throw 'Invalid Xiaoba pet manifest.'
}
$spriteHash = '47B71F0720017CD4742D195F864C4499B30665B612A8F085BA97CE8CB45A4244'
function Get-XiaobaChecksum([string]$Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $stream = [IO.File]::OpenRead($Path)
        try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
        finally { $stream.Dispose() }
    } finally { $sha.Dispose() }
}
if ((Get-XiaobaChecksum $spriteFile) -ne $spriteHash) {
    throw 'Unexpected sprite checksum. Download the complete Xiaoba release.'
}
$codexRootInput = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $env:USERPROFILE '.codex' }
$codexRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($codexRootInput)
$petDir = Join-Path $codexRoot 'pets\xiaoba'
$configFile = Join-Path $codexRoot 'config.toml'
$backupFile = Join-Path $codexRoot 'config.before-xiaoba.toml'
$hadConfig = [IO.File]::Exists($configFile)
$configEncoding = [Text.UTF8Encoding]::new($false, $true)
if ($hadConfig) {
    $originalHash = Get-XiaobaChecksum $configFile
    $config = $configEncoding.GetString([IO.File]::ReadAllBytes($configFile))
    if ($config.Length -and $config[0] -eq [char]0xFEFF) {
        $config = $config.Substring(1)
        $configEncoding = [Text.UTF8Encoding]::new($true, $true)
    }
} else { $config = '' }
$updatedConfig = Update-XiaobaConfig -Text $config
if (!(Update-XiaobaConfig -Text $updatedConfig).Equals($updatedConfig)) {
    throw 'Unstable TOML update; no files were changed.'
}

# Resolve configuration errors before overwriting an installed pet.
[IO.Directory]::CreateDirectory($petDir) | Out-Null
$id = [guid]::NewGuid().ToString('N')
$targets = @((Join-Path $petDir 'spritesheet.webp'), (Join-Path $petDir 'pet.json'))
$changeConfig = !$updatedConfig.Equals($config)
if ($changeConfig) { $targets += $configFile }
$applied = [System.Collections.Generic.Stack[string]]::new()
$done = $false
try {
    [IO.File]::Copy($spriteFile, "$($targets[0]).$id.tmp")
    [IO.File]::WriteAllBytes("$($targets[1]).$id.tmp", $manifestBytes)
    if ((Get-XiaobaChecksum "$($targets[0]).$id.tmp") -ne $spriteHash) { throw 'Staging failed.' }
    if ($changeConfig) {
        [IO.File]::WriteAllText("$configFile.$id.tmp", $updatedConfig, $configEncoding)
    }
    foreach ($target in $targets) {
        $replace = [IO.File]::Exists($target)
        if ($target -eq $configFile -and ($hadConfig -ne $replace -or
            ($hadConfig -and (Get-XiaobaChecksum $target) -ne $originalHash))) {
            throw 'Config changed during installation. Please retry.'
        }
        if ($replace) {
            [IO.File]::Replace("$target.$id.tmp", $target, "$target.$id.bak")
        } else {
            [IO.File]::Move("$target.$id.tmp", $target)
        }
        $applied.Push($target)
    }
    # Back up the file actually replaced. A failed swap or no-op reinstall
    # must not create a misleading "before" copy of an already edited config.
    if ($hadConfig -and $changeConfig) {
        if ((Get-XiaobaChecksum "$configFile.$id.bak") -ne $originalHash) {
            throw 'Config changed during installation. Please retry.'
        }
        if (![IO.File]::Exists($backupFile)) {
            [IO.File]::Copy("$configFile.$id.bak", $backupFile)
        }
    }
    $done = $true
} catch {
    while ($applied.Count) {
        $target = $applied.Pop()
        if ([IO.File]::Exists("$target.$id.bak")) {
            [IO.File]::Replace("$target.$id.bak", $target, [NullString]::Value)
        } else { [IO.File]::Delete($target) }
    }
    throw
} finally {
    foreach ($target in $targets) {
        [IO.File]::Delete("$target.$id.tmp")
        if ($done) { [IO.File]::Delete("$target.$id.bak") }
    }
}
Write-Output 'Xiaoba installed; selected-avatar-id=xiaoba; avatar-overlay-pet-visible=true.'
Write-Output 'Refresh Settings > Pets if the app has not reloaded the local collection yet.'
