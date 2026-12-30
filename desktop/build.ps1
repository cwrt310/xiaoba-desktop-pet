param([switch]$TestHarness)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$output = Join-Path $PSScriptRoot '../outputs/xiaoba/desktop'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$binary = Join-Path $output 'XiaobaDesktop.exe'
$compilerArgs = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
    '/codepage:65001', "/out:$binary", "/win32icon:$PSScriptRoot/art/xiaoba.ico")
$compilerArgs += "/reference:$framework/System.Runtime.dll"
$compilerArgs += "/reference:$framework/System.Net.Http.dll"
foreach ($name in 'Foundation','ApplicationModel','UI') {
    $compilerArgs += "/reference:$env:windir/System32/WinMetadata/Windows.$name.winmd"
}
foreach ($name in 'WindowsBase','PresentationCore','PresentationFramework') {
    $compilerArgs += "/reference:$framework/WPF/$name.dll"
}
foreach ($name in 'System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem') {
    $compilerArgs += "/reference:$framework/$name.dll"
}
$art = Join-Path $PSScriptRoot 'art'
$catalog = Join-Path $art 'animations.txt'
$required = 'idle','waving','jumping','running-left','running-right','running','waiting','failed','review'
$rows = @(Get-Content -LiteralPath $catalog)
if ($rows.Count -ne $required.Count) { throw 'Incomplete animation catalog.' }
Add-Type -AssemblyName System.Drawing
foreach ($row in $rows) {
    # The runtime parser expects exactly seven fields. Reject missing/empty
    # indices before PowerShell can silently coerce them to zero.
    if ($row -cnotmatch '^[a-z-]+ [1-9][0-9]* (88 95|132 143) [1-9][0-9]* 15 [0-9]+(,[0-9]+)*$') {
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
    $compilerArgs += "/resource:$($file.FullName),$name.png"
}
$compilerArgs += "/resource:$catalog,animations.txt"
$sources = 'Animation','Interaction','MessageCenter','MessageQuery','Messages','PetActivity','PetWindow','Profile','Program','RecentBubble'
$sources += 'CompanionCommand','CompanionWindow','Companion','FocusClock'
$sources += 'DesktopSignals','DesktopContext','MemoryBook','MindPane','QuickPanel','PanelTheme'
$sources += 'UpdateFeed','UpdateSwap','PetUpdates'
$sources += 'SourceRead','MessageMaintenance'
$sources += 'WindowsToasts','ChatNotifications','ChatPane'
$sources += 'LakeBook','LakeFish','LakeLandscape','LakeGame','LakeScene','LakePane'
$sources += 'ShoalGame','ShoalJournal','ShoalBoard','FishGarden','Playroom'
$sources += 'RoomArt','RoomScene','RoomPane','RoomJournal','RoomFloat','RoomPlacement','RoomWeather','RoomBed','RoomBloom','RoomWatering','RoomFocus'
$sources += 'RoomRoutine','RoomStarGame','RoomStarArt','RoomVolley','RoomStarScore'
$sources += 'RoomKeepsakes','RoomAlbum','RoomPostcard'
$sources += 'RoomWardrobe','RoomFurniture','PetLife','RoomLife','RoomDesign','RoomStyle'
$sources += 'RoomBounds','RoomLayers','RoomVisits','RoomDrag','RoomLayoutEditor'
$sources += 'RoomHabits','RoomNature','RoomDelight','RoomPersonality','RoomBond'
$sources += 'DesktopIntent','RoomSketch','RoomSketchArt','RoomFeelings'
$sources += 'DesktopStories','DesktopDay','DesktopLife','DesktopAside','DesktopCard','DesktopProps'
$sources += 'AssistantOptions','AssistantModel','AssistantPane','AssistantNotebook','BuildNotice','TodayBrief'
if ($TestHarness) {
    $sources += 'RuntimeChecks','MotionChecks','QueryChecks'
    $sources += 'CommandChecks','FocusChecks','ActivityChecks','CompanionChecks'
    $sources += 'SignalChecks','MemoryChecks','ContextChecks'
    $sources += 'FeedChecks','UpdateChecks','ReplyChecks','ChatChecks'
    $sources += 'LakeBookChecks','LakeRulesChecks','ShoalChecks'
    $sources += 'RoomJournalChecks','RoomPlacementChecks','RoomRoutineChecks','RoomStarScoreChecks'
    $sources += 'AssistantChecks','AssistantModelChecks','BuildNoticeChecks','TodayBriefChecks'
    $sources += 'RoomPostcardChecks','RoomAlbumChecks'
    $sources += 'RoomWardrobeChecks','RoomFurnitureChecks','PetLifeChecks','RoomLifeChecks','RoomDesignChecks'
    $sources += 'RoomDragChecks','RoomStyleChecks','RoomVisitsChecks'
    $sources += 'RoomHabitsChecks','RoomNatureChecks','RoomDelightChecks','RoomBondChecks'
    $sources += 'DesktopIntentChecks','RoomWalkChecks','RoomSketchChecks','DesktopDayChecks','DesktopAsideChecks'
    $compilerArgs += '/main:RuntimeChecks'
}
foreach ($source in $sources) { $compilerArgs += (Join-Path $PSScriptRoot "$source.cs") }
$compilerArgs += "/resource:$PSScriptRoot/MessageCenter.xaml,MessageCenter.xaml"
$compilerArgs += "/resource:$PSScriptRoot/CompanionWindow.xaml,CompanionWindow.xaml"
$compilerArgs += "/resource:$PSScriptRoot/QuickPanel.xaml,QuickPanel.xaml"
$compilerArgs += "/resource:$PSScriptRoot/PanelTheme.xaml,PanelTheme.xaml"
& (Join-Path $framework 'csc.exe') @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'XiaobaDesktop build failed.' }
Write-Output (Get-Item -LiteralPath $binary).FullName
