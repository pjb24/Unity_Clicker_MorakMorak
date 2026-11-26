param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$MapPath = 'AI/00_Project/ARCHITECTURE_MAP.json'
)

# Design validation only; no asmdef, Scene, Unity, build, or Test Runner access.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$issues = [Collections.Generic.List[string]]::new()
$mapFile = if ([IO.Path]::IsPathRooted($MapPath)) { $MapPath } else { Join-Path $ProjectRoot $MapPath }
$model = [IO.File]::ReadAllText($mapFile) | ConvertFrom-Json

function Test-Graph($Nodes, [string]$ReferenceField, [string]$Label) {
    $index = @{}
    foreach ($node in $Nodes) {
        if ([string]::IsNullOrWhiteSpace($node.id)) { $issues.Add("Empty ID in $Label"); continue }
        if ($index.ContainsKey($node.id)) { $issues.Add("Duplicate ID in ${Label}: $($node.id)") }
        $index[$node.id] = $node
    }
    foreach ($node in $Nodes) {
        foreach ($target in $node.$ReferenceField) {
            if (-not $index.ContainsKey($target)) { $issues.Add("Unknown reference in ${Label}: $($node.id) -> $target") }
            if ($target -eq $node.id) { $issues.Add("Self reference in ${Label}: $target") }
        }
    }
    $states = @{}
    function Visit-GraphNode([string]$Id) {
        if ($states[$Id] -eq 1) { $issues.Add("Cycle in ${Label}: $Id"); return }
        if ($states[$Id] -eq 2) { return }
        $states[$Id] = 1
        foreach ($target in $index[$Id].$ReferenceField) {
            if ($index.ContainsKey($target)) { Visit-GraphNode $target }
        }
        $states[$Id] = 2
    }
    foreach ($id in $index.Keys) { Visit-GraphNode $id }
}

if ($model.schemaVersion -ne 1 -or $model.status -ne 'design-only') { $issues.Add('Invalid design schema/status') }
if (@($model.systems).Count -eq 0 -or @($model.assemblies).Count -eq 0) { $issues.Add('Empty design graph') }
Test-Graph $model.systems 'dependsOn' 'Systems'
Test-Graph $model.assemblies 'references' 'Assemblies'
$assemblyIndex = @{}
foreach ($assembly in $model.assemblies) { $assemblyIndex[$assembly.id] = $assembly }
foreach ($assembly in $model.assemblies) {
    if ($assembly.kind -notin @('Runtime', 'Editor', 'Test')) { $issues.Add("Invalid assembly kind: $($assembly.id)") }
    foreach ($target in $assembly.references) {
        if ($assemblyIndex.ContainsKey($target)) {
            if ($assembly.kind -eq 'Runtime' -and $assemblyIndex[$target].kind -ne 'Runtime') {
                $issues.Add("Runtime depends on Editor/Test: $($assembly.id) -> $target")
            }
            if ($assembly.pure -and -not $assemblyIndex[$target].pure) {
                $issues.Add("Pure assembly depends on platform assembly: $($assembly.id) -> $target")
            }
        }
    }
}
$templatePath = Join-Path $ProjectRoot 'AI/99_Templates/SYSTEM_DOCUMENT_TEMPLATE.md'
$template = [IO.File]::ReadAllText($templatePath)
$headings = @([regex]::Matches($template, '(?m)^#{1,2} (.+?)\r?$') |
    ForEach-Object { $_.Value.TrimEnd() } | Select-Object -Skip 1)
$featureOwners = @{}
$sectionCount = 0
foreach ($system in $model.systems) {
    if (-not $assemblyIndex.ContainsKey($system.assembly)) { $issues.Add("Unknown system assembly: $($system.id)") }
    $docPath = Join-Path $ProjectRoot $system.document
    if (-not (Test-Path -LiteralPath $docPath -PathType Leaf)) { $issues.Add("Missing system document: $($system.document)"); continue }
    $body = [IO.File]::ReadAllText($docPath)
    $actualHeadings = @([regex]::Matches($body, '(?m)^#{1,2} (.+?)\r?$') | ForEach-Object { $_.Value.TrimEnd() })
    foreach ($heading in $headings) {
        $sectionCount++
        if (@($actualHeadings | Where-Object { $_ -eq $heading }).Count -ne 1) {
            $issues.Add("Missing or duplicate system section: $($system.id) / $heading")
        }
    }
    foreach ($match in [regex]::Matches($body, '\[[^\]]+\]\(([^)]+)\)')) {
        $target = $match.Groups[1].Value
        if ($target -match '^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|#)') { continue }
        if (-not (Test-Path -LiteralPath (Join-Path (Split-Path $docPath -Parent) ($target -split '#', 2)[0]))) {
            $issues.Add("Broken system document link: $($system.id) -> $target")
        }
    }
    foreach ($feature in $system.primaryFeatures) {
        if ($featureOwners.ContainsKey($feature)) { $issues.Add("Duplicate feature owner: $feature") }
        $featureOwners[$feature] = $system.id
        $featurePath = Join-Path $ProjectRoot "AI/03_Features/$feature.md"
        if (-not (Test-Path -LiteralPath $featurePath)) { $issues.Add("Unknown feature: $feature"); continue }
        $featureBody = [IO.File]::ReadAllText($featurePath)
        if (-not $featureBody.Contains("../02_Systems/$($system.id).md")) {
            $issues.Add("Feature owner link missing: $feature -> $($system.id)")
        }
    }
}
foreach ($featureDoc in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'AI/03_Features') -File -Filter '*.md') {
    if ($featureDoc.Name -ne 'README.md' -and -not $featureOwners.ContainsKey($featureDoc.BaseName)) {
        $issues.Add("Unassigned feature: $($featureDoc.BaseName)")
    }
}
[PSCustomObject]@{
    Systems = @($model.systems).Count
    PlannedAssemblies = @($model.assemblies).Count
    PrimaryFeatureMappings = $featureOwners.Count
    CheckedTemplateSections = $sectionCount
    Errors = @($issues.ToArray())
    Limitations = @('Planned graph and document consistency only; actual policy assemblies and sources are checked separately.',
        'No runtime behavior, actual asmdef references, Unity build or tests were executed.')
} | ConvertTo-Json -Depth 4
if ($issues.Count -gt 0) { exit 1 }
