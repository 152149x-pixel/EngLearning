param(
    [string]$SourceDirectory = (Join-Path $PSScriptRoot "..\wordbanks"),
    [string]$OutputFile = (Join-Path $PSScriptRoot "import-wordbanks.sql"),
    [object]$Recursive = $true
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Convert-ToBoolean {
    param([object]$Value)

    if ($Value -is [bool]) {
        return $Value
    }

    $text = [string]$Value
    if ([string]::IsNullOrWhiteSpace($text)) {
        return $false
    }

    switch ($text.Trim().ToLowerInvariant()) {
        "1" { return $true }
        "0" { return $false }
        "true" { return $true }
        "false" { return $false }
        default { return [System.Convert]::ToBoolean($Value) }
    }
}

function Get-ObjectPropertyValue {
    param(
        [object]$InputObject,
        [string]$PropertyName
    )

    if ($null -eq $InputObject) {
        return $null
    }

    $property = $InputObject.PSObject.Properties[$PropertyName]
    if ($null -eq $property) {
        return $null
    }

    return $property.Value
}

function Normalize-RelativePath {
    param([string]$Path)

    return $Path.Replace('\', '/').Trim()
}

function Get-RelativePathCompat {
    param(
        [string]$RootFolder,
        [string]$TargetPath
    )

    $root = [System.IO.Path]::GetFullPath($RootFolder)
    if (-not $root.EndsWith([System.IO.Path]::DirectorySeparatorChar.ToString())) {
        $root += [System.IO.Path]::DirectorySeparatorChar
    }

    $target = [System.IO.Path]::GetFullPath($TargetPath)
    $rootUri = New-Object System.Uri($root)
    $targetUri = New-Object System.Uri($target)
    $relativeUri = $rootUri.MakeRelativeUri($targetUri)
    return [System.Uri]::UnescapeDataString($relativeUri.ToString()).Replace('/', '\')
}

function Escape-SqlLiteral {
    param([AllowNull()][string]$Value)

    if ($null -eq $Value -or $Value.Length -eq 0) {
        return "NULL"
    }

    $escaped = $Value.Replace('\', '\\').Replace("`r", '\r').Replace("`n", '\n').Replace("'", "''")
    return "'$escaped'"
}

function Get-LibraryName {
    param(
        [string]$RootFolder,
        [string]$FilePath
    )

    $relativePath = Normalize-RelativePath (Get-RelativePathCompat -RootFolder $RootFolder -TargetPath $FilePath)
    $relativeDirectory = [System.IO.Path]::GetDirectoryName($relativePath)
    if ($null -ne $relativeDirectory) {
        $relativeDirectory = $relativeDirectory.Replace('\', '/').Trim('/')
    }

    $name = [System.IO.Path]::GetFileNameWithoutExtension($FilePath).Trim()
    $parts = $name.Split('-', [System.StringSplitOptions]::RemoveEmptyEntries) | ForEach-Object { $_.Trim() }
    $baseName = $name

    if ($parts.Length -ge 3) {
        $baseName = [string]::Join('-', $parts[1..($parts.Length - 2)])
    }
    elseif ($parts.Length -eq 2) {
        $firstPart = 0
        if ([long]::TryParse($parts[0], [ref]$firstPart)) {
            $baseName = $parts[1]
        }
    }

    if ([string]::IsNullOrWhiteSpace($relativeDirectory)) {
        return $baseName
    }

    return "$relativeDirectory - $baseName"
}

function Build-ChineseText {
    param($Translations)

    $values = New-Object System.Collections.Generic.List[string]
    foreach ($translation in @($Translations)) {
        if ($null -eq $translation) {
            continue
        }

        $text = [string](Get-ObjectPropertyValue -InputObject $translation -PropertyName "translation")
        if ([string]::IsNullOrWhiteSpace($text)) {
            continue
        }

        $type = [string](Get-ObjectPropertyValue -InputObject $translation -PropertyName "type")
        if ([string]::IsNullOrWhiteSpace($type)) {
            $values.Add($text.Trim())
        }
        else {
            $values.Add(("{0}. {1}" -f $type.Trim(), $text.Trim()))
        }
    }

    if ($values.Count -eq 0) {
        return "No definition available"
    }

    return [string]::Join("; ", $values)
}

function Build-PartOfSpeechText {
    param($Translations)

    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    $values = New-Object System.Collections.Generic.List[string]

    foreach ($translation in @($Translations)) {
        if ($null -eq $translation) {
            continue
        }

        $type = [string](Get-ObjectPropertyValue -InputObject $translation -PropertyName "type")
        if ([string]::IsNullOrWhiteSpace($type)) {
            continue
        }

        $normalized = $type.Trim()
        if ($seen.Add($normalized)) {
            $values.Add($normalized)
        }
    }

    if ($values.Count -eq 0) {
        return $null
    }

    return [string]::Join(",", $values)
}

function Convert-WordbankFile {
    param([string]$FilePath)

    $raw = Get-Content -LiteralPath $FilePath -Raw -Encoding UTF8
    $items = $raw | ConvertFrom-Json

    $records = New-Object System.Collections.Generic.List[object]

    foreach ($item in @($items)) {
        if ($null -eq $item) {
            continue
        }

        $word = [string](Get-ObjectPropertyValue -InputObject $item -PropertyName "word")
        if ([string]::IsNullOrWhiteSpace($word)) {
            continue
        }

        $phrasesJson = $null
        $phrases = Get-ObjectPropertyValue -InputObject $item -PropertyName "phrases"
        if ($null -ne $phrases -and @($phrases).Count -gt 0) {
            $phrasesJson = @($phrases) | ConvertTo-Json -Compress -Depth 10
        }

        $translations = Get-ObjectPropertyValue -InputObject $item -PropertyName "translations"

        $records.Add([pscustomobject]@{
            English      = $word.Trim()
            Chinese      = Build-ChineseText $translations
            PartOfSpeech = Build-PartOfSpeechText $translations
            PhraseJson   = $phrasesJson
        })
    }

    return $records
}

$rootFolder = [System.IO.Path]::GetFullPath($SourceDirectory)
if (-not (Test-Path -LiteralPath $rootFolder -PathType Container)) {
    throw "Source directory does not exist: $rootFolder"
}

$recursiveEnabled = Convert-ToBoolean $Recursive
$searchOption = if ($recursiveEnabled) { [System.IO.SearchOption]::AllDirectories } else { [System.IO.SearchOption]::TopDirectoryOnly }
$files = [System.IO.Directory]::GetFiles($rootFolder, "*.json", $searchOption) |
    Sort-Object

if ($files.Count -eq 0) {
    throw "No JSON word-bank files were found in: $rootFolder"
}

$outputPath = [System.IO.Path]::GetFullPath($OutputFile)
$outputDirectory = [System.IO.Path]::GetDirectoryName($outputPath)
if (-not [string]::IsNullOrWhiteSpace($outputDirectory)) {
    [System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
}

$builder = New-Object System.Text.StringBuilder

[void]$builder.AppendLine("-- Generated by scripts/generate-wordbank-import-sql.ps1")
[void]$builder.AppendLine("-- Source directory: $rootFolder")
[void]$builder.AppendLine("-- Generated at (UTC): $([DateTime]::UtcNow.ToString("yyyy-MM-dd HH:mm:ss"))")
[void]$builder.AppendLine("SET NAMES utf8mb4;")
[void]$builder.AppendLine("START TRANSACTION;")
[void]$builder.AppendLine("")
[void]$builder.AppendLine("-- Drop legacy unique index so duplicate words in one library can be preserved")
[void]$builder.AppendLine("SET @drop_words_unique_index_sql = (")
[void]$builder.AppendLine("    SELECT IF(")
[void]$builder.AppendLine("        EXISTS(")
[void]$builder.AppendLine("            SELECT 1")
[void]$builder.AppendLine("            FROM information_schema.STATISTICS")
[void]$builder.AppendLine("            WHERE TABLE_SCHEMA = DATABASE()")
[void]$builder.AppendLine("              AND TABLE_NAME = 'words'")
[void]$builder.AppendLine("              AND INDEX_NAME = 'uq_words_library_english'")
[void]$builder.AppendLine("        ),")
[void]$builder.AppendLine("        'ALTER TABLE ``words`` DROP INDEX ``uq_words_library_english``',")
[void]$builder.AppendLine("        'SELECT 1'")
[void]$builder.AppendLine("    )")
[void]$builder.AppendLine(");")
[void]$builder.AppendLine("PREPARE drop_words_unique_index_stmt FROM @drop_words_unique_index_sql;")
[void]$builder.AppendLine("EXECUTE drop_words_unique_index_stmt;")
[void]$builder.AppendLine("DEALLOCATE PREPARE drop_words_unique_index_stmt;")
[void]$builder.AppendLine("")
[void]$builder.AppendLine("-- Remove existing libraries and dependent word data")
[void]$builder.AppendLine('DELETE FROM `word_libraries`;')
[void]$builder.AppendLine('ALTER TABLE `word_libraries` AUTO_INCREMENT = 1;')
[void]$builder.AppendLine('ALTER TABLE `words` AUTO_INCREMENT = 1;')

foreach ($file in $files) {
    $sourceFile = Normalize-RelativePath (Get-RelativePathCompat -RootFolder $rootFolder -TargetPath $file)
    $libraryName = Get-LibraryName -RootFolder $rootFolder -FilePath $file
    $records = Convert-WordbankFile -FilePath $file

    if ($records.Count -eq 0) {
        continue
    }

    [void]$builder.AppendLine("")
    [void]$builder.AppendLine(("-- Library: {0}" -f $libraryName))
    [void]$builder.AppendLine((
        'INSERT INTO `word_libraries` (`name`, `source_file`, `total_words`, `created_at`) VALUES ({0}, {1}, {2}, UTC_TIMESTAMP(6));' -f
        (Escape-SqlLiteral $libraryName),
        (Escape-SqlLiteral $sourceFile),
        $records.Count))
    [void]$builder.AppendLine("SET @library_id = LAST_INSERT_ID();")

    $batch = New-Object System.Collections.Generic.List[string]
    for ($index = 0; $index -lt $records.Count; $index++) {
        $record = $records[$index]
        $batch.Add((
            "(@library_id, {0}, {1}, {2}, {3}, {4}, UTC_TIMESTAMP(6))" -f
            (Escape-SqlLiteral $record.English),
            (Escape-SqlLiteral $record.Chinese),
            (Escape-SqlLiteral $record.PartOfSpeech),
            (Escape-SqlLiteral $record.PhraseJson),
            ($index + 1)))

        if ($batch.Count -ge 500) {
            [void]$builder.AppendLine('INSERT INTO `words` (`library_id`, `english`, `chinese`, `part_of_speech`, `phrase_json`, `order_index`, `created_at`) VALUES')
            [void]$builder.AppendLine(([string]::Join(",`n", $batch) + ";"))
            $batch.Clear()
        }
    }

    if ($batch.Count -gt 0) {
        [void]$builder.AppendLine('INSERT INTO `words` (`library_id`, `english`, `chinese`, `part_of_speech`, `phrase_json`, `order_index`, `created_at`) VALUES')
        [void]$builder.AppendLine(([string]::Join(",`n", $batch) + ";"))
        $batch.Clear()
    }
}

[void]$builder.AppendLine("")
[void]$builder.AppendLine("COMMIT;")

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($outputPath, $builder.ToString(), $utf8NoBom)

Write-Host "Generated SQL file: $outputPath"
Write-Host "Imported libraries from: $rootFolder"
Write-Host "Detected JSON files: $($files.Count)"
