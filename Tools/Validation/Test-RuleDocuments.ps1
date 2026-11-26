param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..')
)

# Static document checks only. Does not inspect Scenes or launch Unity.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$issues = [Collections.Generic.List[string]]::new()
$ruleNames = @('AI_RULE', 'CODING_STYLE', 'EVENT_RULE', 'LOGGING_RULE',
    'INVESTIGATION_RULE', 'IMPLEMENTATION_RULE', 'VERIFICATION_RULE')
$pairs = @($ruleNames | ForEach-Object {
    [PSCustomObject]@{
        Document = "AI/01_Rules/$_.md"
        Template = "AI/01_Rules/$($_)_TEMPLATE.md"
    }
})
$pairs += [PSCustomObject]@{
    Document = 'AI/00_Project/PROJECT_MEMORY.md'
    Template = 'AI/00_Project/PROJECT_MEMORY_TEMPLATE.md'
}
$checkedLinks = 0
$checkedSections = 0
foreach ($pair in $pairs) {
    $documentPath = Join-Path $ProjectRoot $pair.Document
    $templatePath = Join-Path $ProjectRoot $pair.Template
    if (-not (Test-Path -LiteralPath $documentPath -PathType Leaf)) {
        $issues.Add("Missing document: $($pair.Document)")
        continue
    }
    if (-not (Test-Path -LiteralPath $templatePath -PathType Leaf)) {
        $issues.Add("Missing template: $($pair.Template)")
        continue
    }
    $body = [IO.File]::ReadAllText($documentPath)
    $templateBody = [IO.File]::ReadAllText($templatePath)
    # The template title describes the template, not a required section.
    $expected = @([regex]::Matches($templateBody, '(?m)^#{1,2} (.+?)\r?$') |
        ForEach-Object { $_.Value.TrimEnd() } | Select-Object -Skip 1)
    $actual = @([regex]::Matches($body, '(?m)^#{1,2} (.+?)\r?$') |
        ForEach-Object { $_.Value.TrimEnd() })
    foreach ($heading in $expected) {
        $checkedSections++
        if ($heading -notin $actual) { $issues.Add("Missing section in $($pair.Document): $heading") }
        if (@($actual | Where-Object { $_ -eq $heading }).Count -gt 1) {
            $issues.Add("Duplicate section in $($pair.Document): $heading")
        }
    }
    foreach ($section in [regex]::Matches($body, '(?ms)^#{1,2} [^\r\n]+\r?\n(?<text>.*?)(?=^#{1,2} |\z)')) {
        # A parent section containing child headings may have no direct prose.
        $remaining = $body.Substring($section.Index + $section.Length)
        $hasChildSection = $section.Value.StartsWith('# ') -and $remaining.StartsWith('## ')
        if ([string]::IsNullOrWhiteSpace($section.Groups['text'].Value) -and
            -not $hasChildSection) {
            $issues.Add("Empty section in $($pair.Document): $($section.Value.Trim())")
        }
    }
    $placeholderPattern = '프로젝트에 맞게 내용을 작성한 후|이 템플릿은 문서 구조만 정의한다|참조하는 Rules 문서를 작성한다|General Task Name'
    if ($body -match $placeholderPattern) { $issues.Add("Template instructions remain: $($pair.Document)") }
    if ($body -match '(?m)[\t ]+\r?$' -or -not $body.EndsWith("`n")) {
        $issues.Add("Whitespace issue: $($pair.Document)")
    }
    foreach ($link in [regex]::Matches($body, '\[[^\]]+\]\(([^)]+)\)')) {
        $target = $link.Groups[1].Value
        if ($target -match '^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|#)') { continue }
        $checkedLinks++
        $targetPath = Join-Path (Split-Path $documentPath -Parent) ($target -split '#', 2)[0]
        if (-not (Test-Path -LiteralPath $targetPath)) {
            $issues.Add("Broken link in $($pair.Document): $target")
        }
    }
}
[PSCustomObject]@{
    RequiredDocuments = $pairs.Count
    CheckedSections = $checkedSections
    CheckedLinks = $checkedLinks
    Errors = @($issues.ToArray())
    Limitations = @('Checks document structure and local links, not semantic consistency.',
        'Does not execute Unity, Test Runner, a build, or Scene operations.')
} | ConvertTo-Json -Depth 4
if ($issues.Count -gt 0) { exit 1 }
