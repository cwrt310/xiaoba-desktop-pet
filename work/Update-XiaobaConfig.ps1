function Get-XiaobaTomlKey {
    param([string]$Token, [string[]]$Reserved = @('desktop'))

    if ($Token.StartsWith("'")) { return $Token.Substring(1, $Token.Length - 2) }
    if (!$Token.StartsWith('"')) { return $Token }
    $key = $Token.Substring(1, $Token.Length - 2)
    if ($key.Contains('\')) {
        # Only ASCII Unicode escapes can alias our keys. Other escapes leave
        # non-key characters (including literal backslashes in Windows paths).
        $decoded = [regex]::Replace($key, '\\(?:x|u00|U000000)([0-7][0-9a-fA-F])', {
            param($escape)
            [char][Convert]::ToInt32($escape.Groups[1].Value, 16)
        })
        if ([array]::IndexOf($Reserved, $decoded) -ge 0) {
            throw 'Unsupported escaped TOML key; configuration was not changed.'
        }
    }
    return $key
}

function Update-XiaobaConfig {
    param([AllowEmptyString()][string]$Text)

    $newline = if ($Text.Contains("`r`n")) { "`r`n" } else { "`n" }
    # Odd elements hold the original line endings, even in mixed CRLF/LF files.
    $lines = [regex]::Split($Text, '(\r?\n)')
    $codeLines = New-Object 'System.Collections.Generic.List[int]'
    $comments = @{}
    $multiline = ''
    $depth = 0
    $continued = @{}
    for ($lineIndex = 0; $lineIndex -lt $lines.Count; $lineIndex += 2) {
        $line = $lines[$lineIndex]
        if (!$multiline -and !$depth) { $codeLines.Add($lineIndex) }
        for ($i = 0; $i -lt $line.Length;) {
            if ($multiline) {
                if ($multiline -eq '"""' -and $line[$i] -eq '\') { $i += 2; continue }
                if ($i + 2 -lt $line.Length -and $line.Substring($i, 3) -eq $multiline) {
                    $i += 3
                    # Four/five quote endings include one/two literal quotes.
                    while ($i -lt $line.Length -and $line[$i] -eq $multiline[0]) { $i++ }
                    $multiline = ''
                } else { $i++ }
                continue
            }
            $character = $line[$i]
            if ($character -eq '#') { $comments[$lineIndex] = $line.Substring($i); break }
            if ($character -eq '[' -or $character -eq '{') { $depth++; $i++; continue }
            if ($character -eq ']' -or $character -eq '}') {
                $depth--
                if ($depth -lt 0) { throw 'Unbalanced TOML brackets; configuration was not changed.' }
                $i++; continue
            }
            if ($character -eq '"' -or $character -eq "'") {
                $quote = [string]$character
                if ($i + 2 -lt $line.Length -and $line.Substring($i, 3) -eq ($quote * 3)) {
                    $multiline = $quote * 3
                    $i += 3
                } else {
                    $i++
                    $closed = $false
                    while ($i -lt $line.Length) {
                        if ($quote -eq '"' -and $line[$i] -eq '\') { $i += 2; continue }
                        if ([string]$line[$i] -eq $quote) { $closed = $true; $i++; break }
                        $i++
                    }
                    if (!$closed) { throw 'Unterminated TOML string; configuration was not changed.' }
                }
            } else { $i++ }
        }
        if ($depth -or $multiline) { $continued[$lineIndex] = $true }
    }
    if ($depth) { throw 'Unbalanced TOML brackets; configuration was not changed.' }
    if ($multiline) { throw 'Unterminated multiline TOML string; configuration was not changed.' }

    # Check path ownership before inserting either scalar. A table, array of
    # tables or dotted key can already own the path even without a direct '='.
    $atom = '(?:[a-zA-Z0-9_-]+|''[^'']*''|"(?:[^"\\]|\\.)*")'
    $path = [regex]('^\s*(?<header>\[\[?)?\s*(?<key>' + $atom + ')\s*(?<after>\.|=|\]\]?)')
    # TOML keys use exact spelling. PowerShell's -ceq can ignore characters
    # such as soft hyphens even when comparing case-sensitively.
    $values = [Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    $values['selected-avatar-id'] = '"xiaoba"'
    $values['avatar-overlay-pet-visible'] = 'true'
    $settings = @{}
    $inRoot = $true
    $inDesktop = $false
    $start = -1
    $end = $lines.Count
    foreach ($index in $codeLines) {
        $line = $lines[$index]
        $match = $path.Match($line)
        if (!$match.Success) { continue }
        $header = $match.Groups['header'].Value
        $after = $match.Groups['after'].Value
        if ($header) {
            if ($inDesktop) { $end = $index }
            $inRoot = $false
            $inDesktop = $false
        } elseif (!$inRoot -and !$inDesktop) { continue }
        if ($inDesktop) {
            $key = Get-XiaobaTomlKey $match.Groups['key'].Value $values.Keys
            if (!$values.Contains($key)) { continue }
            if ($after -ne '=') { throw "Conflicting desktop setting path: $key" }
            if ($settings.ContainsKey($key)) { throw "Duplicate desktop setting: $key" }
            if ($continued[$index]) { throw "Unsupported multiline desktop setting: $key" }
            $value = $line.Substring($match.Length).TrimStart()
            if ($value.StartsWith('{') -or $value.StartsWith('[')) {
                throw "Conflicting desktop setting path: $key"
            }
            $settings[$key] = $index
        } elseif ((Get-XiaobaTomlKey $match.Groups['key'].Value).Equals('desktop')) {
            if ($inRoot) {
                throw 'Desktop uses root dotted keys or an inline table; use a [desktop] table before installing.'
            }
            if ($after -eq '.') {
                $child = $path.Match($line.Substring($match.Length))
                if (!$child.Success) { throw 'Invalid desktop table path.' }
                $childKey = Get-XiaobaTomlKey $child.Groups['key'].Value $values.Keys
                if ($values.Contains($childKey)) { throw "Conflicting desktop setting path: $childKey" }
                continue
            }
            if ($header -eq '[[') { throw 'Desktop is an array of tables; use a [desktop] table before installing.' }
            if ($after -ne ']' -or $line.Substring($match.Length) -notmatch '^\s*(?:#.*)?$') {
                throw 'Invalid desktop table header.'
            }
            if ($start -ge 0) { throw 'Duplicate desktop tables; configuration was not changed.' }
            $start = $index
            $inDesktop = $true
        }
    }
    if ($start -lt 0) {
        $separator = if (!$Text) { '' } elseif ($Text.EndsWith("`n")) { $newline } else { $newline + $newline }
        return $Text + $separator + '[desktop]' + $newline + 'selected-avatar-id = "xiaoba"' + $newline + 'avatar-overlay-pet-visible = true' + $newline
    }

    $missing = New-Object 'System.Collections.Generic.List[string]'
    foreach ($key in $values.Keys) {
        $replacement = $key + ' = ' + $values[$key]
        if ($settings.ContainsKey($key)) {
            $index = $settings[$key]
            $indent = [regex]::Match($lines[$index], '^\s*').Value
            $lines[$index] = $indent + $replacement
            if ($comments.ContainsKey($index)) { $lines[$index] += ' ' + $comments[$index] }
        } else { $missing.Add($replacement) }
    }
    if ($missing.Count) {
        $insert = $missing -join $newline
        if ($end -lt $lines.Count) {
            $lines[$end] = $insert + $newline + $lines[$end]
        } elseif ($Text.EndsWith("`n")) {
            $lines[-1] = $insert + $newline
        } else {
            $lines[-1] += $newline + $insert
        }
    }
    return $lines -join ''
}
