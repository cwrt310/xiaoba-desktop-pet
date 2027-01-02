# 右键选择“使用 PowerShell 运行”。命令行示例（Import 表示确认恢复）
# .\Transfer-Xiaoba.ps1 -Action Export -Path 'D:\小巴.xiaoba'
# .\Transfer-Xiaoba.ps1 -Action Import -Path 'D:\小巴.xiaoba'
param([ValidateSet('Export','Import')][string]$Action, [string]$Path, [switch]$IncludeMemories)
$ErrorActionPreference = 'Stop'
$interactive = $PSBoundParameters.Count -eq 0
$profileDir = [IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'), 'XiaobaDesktop')
$channel = 'Local\XiaobaDesktop-' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value

# 每项为 Int32 小端字节数（0 表示缺省）和原始内容，末尾为整个正文的 SHA-256。
# 包里没有路径、压缩数据或需要执行的代码。
$limits = [ordered]@{
    'room.json' = 2MB
    'fishing.json' = 4096
    'shoal.json' = 4096
    'room-star-best.txt' = 3
    'room-ribbon.txt' = 1
}
# v2 只在末尾新增外观。没有外观的存档仍按旧顺序打包，便于旧版工具读取。
$v1Keys = @($limits.Keys)
# 外观 v1 为七字节，v2 追加七组 |dx,dy，每组最多十字节。
$limits['room-style.txt'] = 77
$v2Keys = @($limits.Keys)
$limits['room-nature.json'] = 1024
$limits['room-habits.txt'] = 256
$limits['room-sketches.txt'] = 128
$v3Keys = @($limits.Keys)
# 仅在存过纪念品偏好时使用第四版。三个开关不包含天数、互动记录或解锁资格。
$limits['room-souvenir.txt'] = 5
$v4Keys = @($limits.Keys)
$memoryKeys = @('room-nature.json','room-habits.txt','room-sketches.txt')

function Assert-LocalPath([string]$file) {
    if ($file -notmatch '^[a-z]:\\' -or $file.Substring(2) -match '[:/*?"<>|\x00-\x1f]' -or
        [IO.DriveInfo]::new($file.Substring(0,3)).DriveType -notin 'Fixed','Removable') {
        throw '请选择本地硬盘或 U 盘上的完整路径。'
    }
    $part = $file.Substring(0,3)
    foreach ($leaf in $file.Substring(3).Split('\')) {
        if (!$leaf -or $leaf -match '[. ]$|^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])\s*(\.|$)') {
            throw '路径中有无效的文件名。'
        }
        $part = [IO.Path]::Combine($part, $leaf)
        try {
            if ([IO.File]::GetAttributes($part) -band [IO.FileAttributes]::ReparsePoint) {
                throw "请选择不经过链接或重解析点的路径。$part"
            }
        } catch [IO.FileNotFoundException] {} catch [IO.DirectoryNotFoundException] {}
    }
}

function Read-Limited([string]$file, [int]$limit) {
    Assert-LocalPath $file
    $stream = [IO.File]::OpenRead($file)
    try {
        if ($stream.Length -lt 1 -or $stream.Length -gt $limit) { throw "文件大小异常。$file" }
        $bytes = [IO.BinaryReader]::new($stream).ReadBytes($stream.Length)
        if ($bytes.Length -ne $stream.Length) { throw "文件读取不完整。$file" }
        return ,$bytes
    } finally { $stream.Dispose() }
}

function Write-NewFile([string]$file, [byte[]]$bytes) {
    Assert-LocalPath $file
    $stream = [IO.File]::Open($file, 'CreateNew', 'Write', 'None')
    try {
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Flush($true)
    } finally { $stream.Dispose() }
}

# 读取 JSON 的类型信息，避免 PowerShell 将字符串、布尔值或重复字段当作有效数字。
function Assert-Fields($node, [string[]]$keys) {
    if ($node.type -cne 'object' -or $node.Attributes.Count -ne 1 -or
        $node.ChildNodes.Count -ne $keys.Count) { throw '对象格式错误' }
    foreach ($key in $keys) {
        if ($null -eq $node[$key] -or $node[$key].NamespaceURI) { throw "缺少字段 $key" }
    }
}

function Read-Number($node, $max = [int]::MaxValue) {
    if ($node.type -cne 'number' -or $node.InnerText -cnotmatch '\A(0|[1-9][0-9]{0,9})\z' -or
        [long]$node.InnerText -gt $max) { throw '数字无效' }
    return [int]$node.InnerText
}

function Assert-Array($node, [int]$max) {
    if ($node.type -cne 'array' -or $node.ChildNodes.Count -gt $max) { throw '列表无效' }
}

function Assert-Room($data) {
    Assert-Fields $data Version,Nickname,Rug,Visits,Days
    $name = $data.Nickname.InnerText
    if ((Read-Number $data.Version) -ne 1 -or $data.Nickname.type -cne 'string' -or
        !$name -or $name.Length -gt 12 -or $name.Trim() -cne $name -or
        $name -match '[\p{Cc}\p{Cf}\u2028\u2029]') { throw '房间版本或昵称无效' }
    $null = $name.Normalize()
    $null = Read-Number $data.Rug 2
    Assert-Array $data.Visits 100000
    $visits = $data.Visits.ChildNodes
    $seen = @{}
    foreach ($stamp in $visits) {
        Assert-Fields $stamp Day,Events
        $seen.Add((Read-Number $stamp.Day 3652058), $true)
        $null = Read-Number $stamp.Events 15
    }
    Assert-Array $data.Days 30
    if ($data.Days.ChildNodes.Count -ne [Math]::Min($visits.Count,30)) { throw '日记天数无效' }
    $seen = @{}
    foreach ($row in $data.Days.ChildNodes) {
        Assert-Fields $row TotalDays,FocusMinutes,Species
        $n = Read-Number $row.TotalDays $visits.Count
        $seen.Add($n, $true)
        $null = Read-Number $row.Species 6
        if (!$n -or ((Read-Number $row.FocusMinutes) -gt 0 -and
            !((Read-Number $visits[$n-1].Events) -band 4))) { throw '日记记录无效' }
    }
}

function Assert-Fishing($data) {
    Assert-Fields $data Counts,BestCm
    foreach ($list in $data.Counts,$data.BestCm) {
        Assert-Array $list 6
        if ($list.ChildNodes.Count -ne 6) { throw '鱼类数量无效' }
    }
    $sum = 0L
    for ($i=0; $i -lt 6; $i++) {
        $count = Read-Number $data.Counts.ChildNodes[$i]
        $best = Read-Number $data.BestCm.ChildNodes[$i]
        $sum += $count
        if ((!$count -ne !$best) -or $sum -gt [int]::MaxValue) { throw '钓鱼记录无效' }
    }
}

# ShoalGame 的棋盘只依赖种子和点击序列。鱼的编号可以用 0..4 代替，只比较是否相等。
function Assert-Replay([long]$seed, $taps) {
    if (!$taps.Count) { return }
    $rng = @{state = ($seed * 2654435761L) -band 4294967295L}
    function Get-NextCell([int]$limit) {
        $rng.state = ($rng.state * 1664525L + 1013904223L) -band 4294967295L
        return [int](($rng.state * $limit) -shr 32)
    }
    function Mix-Board {
        for ($i=35; $i -gt 0; $i--) {
            $j = Get-NextCell ($i+1)
            $board[$i],$board[$j] = $board[$j],$board[$i]
        }
    }
    function Get-Group([int]$start) {
        $group = @($start)
        for ($i=0; $i -lt $group.Count; $i++) {
            $p = $group[$i]
            foreach ($q in (($p-6),($p+6),($p-1),($p+1))) {
                if ($q -ge 0 -and $q -lt 36 -and [Math]::Abs($p%6-$q%6) -lt 2 -and
                    $board[$q] -eq $board[$p] -and $q -notin $group) { $group += $q }
            }
        }
        return ,$group
    }
    function Test-Group([int]$size) {
        for ($i=0; $i -lt 36; $i++) { if ((Get-Group $i).Count -ge $size) { return $true } }
        return $false
    }
    $offset = Get-NextCell 5
    $board = foreach ($i in 0..35) { ($i+$offset)%5 }
    Mix-Board
    if (!(Test-Group 4)) {
        $corner = (Get-NextCell 5)*6 + (Get-NextCell 5)
        foreach ($d in 1,6,7) { $board[$corner+$d] = $board[$corner] }
    }
    foreach ($tap in $taps) {
        $p = Read-Number $tap 35
        $group = Get-Group $p
        if ($group.Count -lt 2) { throw '鱼群消除记录无法回放' }
        $color = $board[$p]
        foreach ($col in 0..5) {
            $to = 30+$col
            for ($i=$to; $i -ge 0; $i-=6) {
                if ($i -in $group -or ($group.Count -ge 5 -and $board[$i] -eq $color)) { continue }
                $board[$to] = $board[$i]
                $to -= 6
            }
            while ($to -ge 0) { $board[$to] = Get-NextCell 5; $to -= 6 }
        }
        if (Test-Group 2) { continue }
        Mix-Board
        if (Test-Group 2) { continue }
        :rescue for ($i=0; $i -lt 6; $i++) {
            for ($j=$i+2; $j -lt 6; $j++) {
                if ($board[$j] -eq $board[$i]) {
                    $board[$j],$board[$i+1] = $board[$i+1],$board[$j]
                    break rescue
                }
            }
        }
    }
}

function Assert-RoomStyle([string]$text) {
    # 与 RoomDesign.Decode 一致。只允许 ASCII，不能带 BOM 或换行。
    if ($text -cmatch '\A1\|[0-3][0-2]{3}[01]\z') { return }
    $fields = $text.Split('|')
    if ($fields.Count -ne 9 -or $fields[0] -cnotmatch '\A2\z' -or
        $fields[1] -cnotmatch '\A[0-3][0-2]{3}[01]\z') { throw '小屋外观无效' }

    # RoomBounds 的闭区间 [最小 X, 最大 X, 最小 Y, 最大 Y]，顺序与 Furnishing 相同。
    $desk = @(0,407,-36,23), @(0,448,-36,23), @(-36,397,-36,23)
    $tank = @(-420,28,-60,66), @(-420,28,-3,123), @(0,492,-12,128)
    $lamp = @(-560,0,-32,80), @(-103,445,-68,48), @(-158,174,-23,86)
    $bounds = @(
        $desk[[int]$text.Substring(3,1)],
        @(-407,0,-35,23),
        @(-350,155,-39,34),
        $tank[[int]$text.Substring(4,1)],
        $lamp[[int]$text.Substring(5,1)],
        @(-164,180,-54,0),
        @(-194,350,-98,91)
    )
    $number = '(0|-?[1-9][0-9]{0,2})'
    for ($i=0; $i -lt $bounds.Count; $i++) {
        if ($fields[$i+2] -cnotmatch "\A$number,$number\z") { throw '家具位置格式无效' }
        $x = [int]$Matches[1]
        $y = [int]$Matches[2]
        $left,$right,$top,$bottom = $bounds[$i]
        if ($x -lt $left -or $x -gt $right -or $y -lt $top -or $y -gt $bottom) {
            throw '家具位置超出小屋范围'
        }
    }
}

function Read-MemoryDate([string]$stamp) {
    if ($stamp -cnotmatch '\A[0-9]{8}\z') { throw '日期格式无效' }
    return [DateTime]::ParseExact($stamp,'yyyyMMdd',[Globalization.CultureInfo]::InvariantCulture)
}

function Assert-Habits([string]$text) {
    $f = $text.Split('|')
    if ($f.Count -lt 6 -or $f.Count -gt 13 -or $f[0] -cnotin '1','2' -or $f[1] -cnotin '0','1') { throw '习惯数据版本无效' }
    foreach ($i in 2,3) { if ($f[$i]) { $null = Read-MemoryDate $f[$i] } }
    $latest = $null
    foreach ($i in 4,5) {
        if (!$f[$i]) { continue }
        if ($f[$i] -cnotmatch '\A([0-9]{8}),(0|[1-9][0-9]{0,2}),(0|[1-9][0-9]?),([012])\z') { throw '布局数据无效' }
        $stamp = $Matches[1]
        $moves = [int]$Matches[2]
        $style = [int]$Matches[3]
        $rain = [int]$Matches[4]
        $day = Read-MemoryDate $stamp
        if ($moves -gt 127 -or ($style -band 57) -ne $style -or $moves+$style+$rain -eq 0) { throw '布局标记无效' }
        if ($i -eq 4) { $latest = $day }
        elseif (!$latest -or $latest -eq $day) { throw '布局日期无效' }
    }
    $digits = if ($f[0] -eq '1') { 7 } else { 14 }
    $first = $prev = $null
    for ($i=6; $i -lt $f.Count; $i++) {
        $r = $f[$i].Split(',')
        if ($r.Count -ne 2 -or $r[1].Length -ne $digits -or $r[1] -cnotmatch '\A[0-3]+\z' -or $r[1] -notmatch '[123]') { throw '互动统计无效' }
        $day = Read-MemoryDate $r[0]
        if (!$first) { $first = $day }
        if (($prev -and $day -le $prev) -or ($day-$first).Days -ge 7) { throw '互动日期无效' }
        $prev = $day
    }
}

function Assert-Nature($data) {
    Assert-Fields $data Version,ActiveDays,Totals,Recent
    $days = Read-Number $data.ActiveDays 3652059
    if ((Read-Number $data.Version) -ne 1 -or $days -eq 0) { throw '性格版本无效' }
    Assert-Array $data.Totals 3
    Assert-Array $data.Recent 14
    $n = [Math]::Min(14,$days)
    if ($data.Totals.ChildNodes.Count -ne 3 -or $data.Recent.ChildNodes.Count -ne $n) { throw '性格条目无效' }
    $older = $days - $n
    $prev = $older - 1
    $seen = @(0,0,0)
    foreach ($row in $data.Recent.ChildNodes) {
        Assert-Array $row 2
        if ($row.ChildNodes.Count -ne 2) { throw '性格行无效' }
        $stamp = Read-Number $row.ChildNodes[0] 3652058
        $bits = Read-Number $row.ChildNodes[1] 7
        if ($stamp -le $prev -or !$bits) { throw '性格日期无效' }
        $prev = $stamp
        for ($i=0;$i -lt 3;$i++) { $seen[$i] += ($bits -shr $i) -band 1 }
    }
    $sum = 0
    for ($i=0;$i -lt 3;$i++) {
        $diff = (Read-Number $data.Totals.ChildNodes[$i] $days) - $seen[$i]
        if ($diff -lt 0 -or $diff -gt $older) { throw '性格统计无效' }
        $sum += $diff
    }
    if ($sum -lt $older) { throw '历史统计不完整' }
}

function Assert-Progress($key, [byte[]]$bytes) {
    try {
        $text = [Text.UTF8Encoding]::new($false,$true).GetString($bytes)
        if ($key -eq 'room-habits.txt') { Assert-Habits $text; return }
        if ($key -eq 'room-sketches.txt') {
            if ($text -cnotmatch '\A1(\|[0-9]{8}[0-6][01]){1,7}\z') { throw '画夹格式无效' }
            $prev = $null
            foreach ($page in $text.Split('|') | Select-Object -Skip 1) {
                $day = Read-MemoryDate $page.Substring(0,8)
                if ($prev -and $day -ge $prev) { throw '画夹日期无效' }
                $prev = $day
            }
            return
        }
        if ($key -eq 'room-star-best.txt') {
            if ($text -cnotmatch '\A[1-9][0-9]{0,2}\z') { throw '星星纪录无效' }
            return
        }
        if ($key -eq 'room-ribbon.txt') {
            if ($text -cnotmatch '\A[01]\z') { throw '丝带记录无效' }
            return
        }
        if ($key -eq 'room-souvenir.txt') {
            if ($text -cnotmatch '\A1\|[01]{3}\z') { throw '纪念品偏好无效' }
            return
        }
        if ($key -eq 'room-style.txt') {
            Assert-RoomStyle $text
            return
        }
        if ($key -ne 'shoal.json') { $text = $text.TrimStart([char]0xfeff) }
        if (!$text.TrimStart().StartsWith('{')) { throw 'JSON 格式无效' }
        $quotas = [Xml.XmlDictionaryReaderQuotas]::new()
        $quotas.MaxDepth = 6
        $reader = [Runtime.Serialization.Json.JsonReaderWriterFactory]::CreateJsonReader(
            [Text.Encoding]::UTF8.GetBytes($text), $quotas)
        $doc = [xml]::new()
        try { $doc.Load($reader) } finally { $reader.Dispose() }
        $data = $doc.DocumentElement
        if ($key -eq 'room-nature.json') { Assert-Nature $data; return }
        if ($key -eq 'room.json') { Assert-Room $data; return }
        if ($key -eq 'fishing.json') { Assert-Fishing $data; return }
        Assert-Fields $data Version,Daily,DailyTaps,DailyUndo,Free,FreeTaps,FreeUndo,DayBest,FreeBest,Starfish
        if ((Read-Number $data.Version) -ne 1) { throw '鱼群版本无效' }
        $null = Read-Number $data.DayBest
        $null = Read-Number $data.FreeBest
        foreach ($flag in $data.DailyUndo,$data.FreeUndo,$data.Starfish) {
            if ($flag.type -cne 'boolean') { throw '标记无效' }
        }
        foreach ($mode in 'Daily','Free') {
            $list = $data[$mode+'Taps']
            Assert-Array $list 10
            Assert-Replay (Read-Number $data[$mode]) $list.ChildNodes
        }
    } catch { throw "$key 存档无效。$($_.Exception.Message)" }
}

function Read-Profile {
    $files = @{}
    foreach ($key in $limits.Keys) {
        if ($key -in $memoryKeys -and !$IncludeMemories) { continue }
        $file = [IO.Path]::Combine($profileDir, $key)
        Assert-LocalPath $file
        try { $bytes = Read-Limited $file $limits[$key] }
        catch [IO.FileNotFoundException] { continue }
        catch [IO.DirectoryNotFoundException] { continue }
        Assert-Progress $key $bytes
        $files[$key] = $bytes
    }
    return $files
}

function Save-Package($files, $file) {
    if (!$files.Count) { throw '没有找到可迁移的进度。' }
    $buffer = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($buffer)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        if ($files.ContainsKey('room-souvenir.txt')) {
            $version = 'XIAOBA04'
            $keys = $v4Keys
        } elseif (@($memoryKeys | Where-Object { $files.ContainsKey($_) }).Count) {
            $version = 'XIAOBA03'
            $keys = $v3Keys
        } elseif ($files.ContainsKey('room-style.txt')) {
            $version = 'XIAOBA02'
            $keys = $v2Keys
        } else {
            $version = 'XIAOBA01'
            $keys = $v1Keys
        }
        $writer.Write([Text.Encoding]::ASCII.GetBytes($version))
        foreach ($key in $keys) {
            $writer.Write([int]$files[$key].Length)
            if ($files[$key]) { $writer.Write($files[$key]) }
        }
        $writer.Write($sha.ComputeHash($buffer.ToArray()))
        Write-NewFile $file $buffer.ToArray()
    } finally { $writer.Dispose(); $sha.Dispose() }
}

function Read-Package($file) {
    $bytes = Read-Limited $file (2MB+12KB)
    $size = $bytes.Length - 32
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        if ($size -lt 28 -or [BitConverter]::ToString($sha.ComputeHash($bytes,0,$size)) -cne
            [BitConverter]::ToString($bytes,$size)) { throw '校验失败，迁移包可能已损坏。' }
    } finally { $sha.Dispose() }
    $reader = [IO.BinaryReader]::new([IO.MemoryStream]::new($bytes,0,$size))
    try {
        switch -CaseSensitive ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(8))) {
            'XIAOBA01' { $keys = $v1Keys }
            'XIAOBA02' { $keys = $v2Keys }
            'XIAOBA03' { $keys = $v3Keys }
            'XIAOBA04' { $keys = $v4Keys }
            default { throw '不支持此迁移包版本。' }
        }
        $files = @{}
        foreach ($key in $keys) {
            $length = $reader.ReadInt32()
            if (!$length) { continue }
            if ($length -lt 0 -or $length -gt $limits[$key]) { throw "长度无效。$key" }
            $payload = $reader.ReadBytes($length)
            if ($payload.Length -ne $length) { throw '迁移包不完整。' }
            Assert-Progress $key $payload
            $files[$key] = $payload
        }
        if (!$files.Count -or $reader.BaseStream.Position -ne $size) { throw '迁移包结构无效。' }
        return $files
    } finally { $reader.Dispose() }
}

function Restore-Profile($old, $new) {
    $null = [IO.Directory]::CreateDirectory($profileDir)
    $id = [guid]::NewGuid().ToString('N')
    $backup = ''
    if ($old.Count) {
        $backup = [IO.Path]::Combine($profileDir, "before-import-$id.xiaoba")
        Save-Package $old $backup
        $null = Read-Package $backup
    }
    $done = [Collections.Stack]::new()
    try {
        foreach ($key in $limits.Keys) {
            if (!$new[$key]) { continue }
            $file = [IO.Path]::Combine($profileDir,$key)
            $temp = "$file.$id.tmp"
            Write-NewFile $temp $new[$key]
            try {
                Assert-LocalPath $file
                if ($old[$key]) {
                    $current = Read-Limited $file $limits[$key]
                    if (![Collections.StructuralComparisons]::StructuralEqualityComparer.Equals($old[$key],$current)) {
                        throw '本机存档已变化，请重新操作。'
                    }
                    [IO.File]::Replace($temp,$file,"$file.$id.old")
                } else { [IO.File]::Move($temp,$file) }
                $done.Push($key)
            } finally { [IO.File]::Delete($temp) }
        }
    } catch {
        $problem = $_.Exception.Message
        $failed = @()
        foreach ($key in $done) {
            $file = [IO.Path]::Combine($profileDir,$key)
            try {
                Assert-LocalPath $file
                if ($old[$key]) {
                    Assert-LocalPath "$file.$id.old"
                    [IO.File]::Replace("$file.$id.old",$file,"$file.$id.tmp")
                    [IO.File]::Delete("$file.$id.tmp")
                } else { [IO.File]::Delete($file) }
            } catch { $failed += $key }
        }
        if ($failed.Count) { throw "恢复中断，以下文件未能回滚：$failed。备份：$backup。$problem" }
        throw "恢复中断，已保留原进度。$problem"
    }
    foreach ($key in $done) {
        if ($old[$key]) { [IO.File]::Delete([IO.Path]::Combine($profileDir,"$key.$id.old")) }
    }
    if ($backup) { return "原进度已备份到 $backup" }
}

function Invoke-Transfer {
    if ($interactive) {
        $choice = [Windows.Forms.MessageBox]::Show(
            "请先退出小巴。选择「是」导出进度，选择「否」恢复进度。`n`n包含小屋昵称和日记、钓鱼、鱼群、接星星纪录、丝带，以及已保存的服装和小屋布置。请妥善保管迁移包。", '小巴 · 进度迁移','YesNoCancel','Question')
        if ($choice -eq 'Cancel') { return }
        if ($choice -eq 'Yes') {
            $Action = 'Export'
            $IncludeMemories = [Windows.Forms.MessageBox]::Show(
                "额外带上培养的性格、互动习惯和画夹吗？含互动日期，请仅在自己的设备之间传输。不会导出消息、授权或自定义笔记。",
                '小巴 · 可选记忆','YesNo','Question','Button2') -eq 'Yes'
            $dialog = [Windows.Forms.SaveFileDialog]::new()
            $dialog.FileName = "小巴-$(Get-Date -Format yyyyMMdd-HHmmss).xiaoba"
            $dialog.OverwritePrompt = $false
        } else {
            $Action = 'Import'
            $dialog = [Windows.Forms.OpenFileDialog]::new()
        }
        try {
            $dialog.Filter = '小巴进度包 (*.xiaoba)|*.xiaoba'
            $dialog.DereferenceLinks = $false
            if ($dialog.ShowDialog() -ne 'OK') { return }
            $Path = $dialog.FileName
        } finally { $dialog.Dispose() }
    }
    if (!$Action -or !$Path -or [IO.Path]::GetExtension($Path) -ne '.xiaoba') {
        throw '请指定 -Action Export 或 Import，并通过 -Path 指定 .xiaoba 文件的完整路径。'
    }
    Assert-LocalPath $Path
    if ($Action -eq 'Import') {
        $incoming = Read-Package $Path
        $hasMemory = @($memoryKeys | Where-Object { $incoming.ContainsKey($_) }).Count -gt 0
        if ($hasMemory -and $interactive) {
            $IncludeMemories = [Windows.Forms.MessageBox]::Show(
                '包内有性格、互动习惯或画夹。要一起恢复吗？选择否只导入普通进度。','小巴 · 可选记忆','YesNo','Question','Button2') -eq 'Yes'
        }
        if (!$IncludeMemories) { foreach ($key in $memoryKeys) { $incoming.Remove($key) } }
        if (!$incoming.Count) { throw '没有选中的项目。恢复记忆需明确勾选或指定 -IncludeMemories。' }
        $items = ($incoming.Keys | Sort-Object) -join '、'
        if ($interactive -and [Windows.Forms.MessageBox]::Show(
            "仅恢复自己导出的进度。确认用这个包覆盖本机对应项目吗？`n$Path`n`n将恢复 $items 。先自动备份已有进度。包中缺少的项目保持不变。",
            '小巴 · 确认恢复','YesNo','Warning','Button2') -ne 'Yes') { return }
    }
    $mutex = [Threading.Mutex]::new($false,$channel)
    try {
        try { $locked = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
        if (!$locked) { throw '请先从托盘退出小巴，并关闭其他迁移窗口。' }
        Assert-LocalPath $profileDir
        $old = Read-Profile
        if ($Action -eq 'Export') {
            if ([IO.File]::Exists($Path)) { throw '不会覆盖已有迁移包，请换一个文件名。' }
            Save-Package $old $Path
            $tip = if ($old.ContainsKey('room-souvenir.txt')) { '含纪念品偏好，请使用同版或更新的迁移工具恢复。' }
                elseif ($old.ContainsKey('room-style.txt')) { '含小屋外观，请使用新版迁移工具恢复。' }
                else { '请将这个文件带到新电脑。' }
            return "已导出 $($old.Count) 项进度。$tip`n$Path"
        }
        # An import cannot override a local choice to pause learning.
        if ($incoming.ContainsKey('room-habits.txt') -and $old.ContainsKey('room-habits.txt')) {
            $raw = [Text.Encoding]::UTF8.GetString($incoming['room-habits.txt'])
            if ([Text.Encoding]::UTF8.GetString($old['room-habits.txt'])[2] -eq '0') {
                $incoming['room-habits.txt'] = [Text.Encoding]::UTF8.GetBytes($raw.Remove(2,1).Insert(2,'0'))
            }
        }
        $note = Restore-Profile $old $incoming
        return "已恢复 $($incoming.Count) 项进度。可以重新启动小巴了。`n$note"
    } finally {
        if ($locked) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

try {
    if ($interactive) { Add-Type -AssemblyName System.Windows.Forms }
    Add-Type -AssemblyName System.Runtime.Serialization
    $result = Invoke-Transfer
    if ($interactive -and $result) { $null = [Windows.Forms.MessageBox]::Show($result,'小巴 · 迁移完成') }
    else { $result }
} catch {
    if ($interactive) { $null = [Windows.Forms.MessageBox]::Show($_.Exception.Message,'小巴 · 迁移失败','OK','Error') }
    else { [Console]::Error.WriteLine($_.Exception.Message) }
    exit 1
}
