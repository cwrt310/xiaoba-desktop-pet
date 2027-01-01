param([switch]$TestHarness)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$output = Join-Path $PSScriptRoot '../outputs/xiaoba/desktop'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$binary = Join-Path $output 'XiaobaDesktop.exe'
$art = Join-Path $PSScriptRoot 'art'
$catalog = Join-Path $art 'animations.txt'
$required = 'idle','waving','jumping','running-left','running-right','running','waiting','failed','review'
$rows = @(Get-Content -LiteralPath $catalog)
if ($rows.Count -eq 10) { $required += 'gaze' }
if ($rows.Count -ne $required.Count) { throw 'Incomplete animation catalog.' }
Add-Type -AssemblyName System.Drawing
foreach ($row in $rows) {
    # The runtime parser expects exactly seven fields. Reject missing/empty
    # indices before PowerShell can silently coerce them to zero.
    if ($row -cnotmatch '^[a-z-]+ [1-9][0-9]* (88 95|132 143|192 208) [1-9][0-9]* 15 [0-9]+(,[0-9]+)*$') {
        throw 'Invalid animation catalog row.'
    }
    $name, $count, $width, $height, $cols, $step, $seq = $row.Split(' ')
    if ($name -cnotin $required) { throw "Unexpected or duplicate action: $name" }
    $required = @($required | Where-Object { $_ -cne $name })
    $file = Get-Item -LiteralPath (Join-Path $art "$name.png")
    $bitmap = [Drawing.Bitmap]::FromFile($file.FullName)
    try {
        $ids = [int[]]$seq.Split(',')
        $cells = $bitmap.Height / [int]$height * [int]$cols
        if ([int]$count -lt 2 -or
            $bitmap.Width -ne [int]$width * [int]$cols -or $bitmap.Height % [int]$height -ne 0 -or
            $ids.Count -ne [int]$count -or ($ids | Where-Object { $_ -lt 0 -or $_ -ge $cells })) {
            throw "Invalid animation sheet: $name"
        }
    } finally { $bitmap.Dispose() }
}
$project = Join-Path $PSScriptRoot 'XiaobaDesktop.csproj'
& (Join-Path $framework 'MSBuild.exe') $project /nologo /verbosity:quiet /t:Build "/p:TestHarness=$([bool]$TestHarness)"
if ($LASTEXITCODE -ne 0) { throw 'XiaobaDesktop build failed.' }
Write-Output (Get-Item -LiteralPath $binary).FullName
