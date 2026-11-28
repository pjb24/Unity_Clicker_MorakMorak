param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))

# Step 1 evidence only: inspect documentation and immutable source fingerprints.
# Does not implement or execute the product FeatureAvailability evaluator.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
function Read-Text([string]$path) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $path)) }
$baseline = Read-Text 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_03_Step01Baseline.json' | ConvertFrom-Json
$profile = Read-Text 'AI/00_Project/IDENTIFIER_POLICY.json' | ConvertFrom-Json
$architecture = Read-Text 'AI/00_Project/ARCHITECTURE.md'
$errors = [Collections.Generic.List[string]]::new()
$registry = @{}
foreach ($entry in $profile.featureRegistry) {
    if ($registry.ContainsKey($entry.documentName)) { $errors.Add('Duplicate document mapping') }
    $registry[$entry.documentName] = $entry.id
    if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot ('AI/03_Features/'+$entry.documentName+'.md')))) { $errors.Add('Missing Feature document') }
}
if ($registry.Count -ne 30 -or @($profile.featureRegistry.id | Select-Object -Unique).Count -ne 30) { $errors.Add('Expected 30 unique features') }
$documents = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'AI/03_Features') -Filter *.md | Where-Object Name -ne 'README.md')
if ($documents.Count -ne 30) { $errors.Add('Unexpected Feature document count') }
$tree = [regex]::Match($architecture, '(?s)아래는 기능 의존성 트리이다.*?```text\r?\n(.*?)```').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($tree)) { throw 'Feature tree not found' }
$stack = @{}
$nodes = [Collections.Generic.List[string]]::new()
$edges = [Collections.Generic.List[object]]::new()
foreach ($line in ($tree -split '\r?\n')) {
    if ($line -notmatch '^(?<prefix>[ │├└─]*)(?<label>[^()]+)\((?<name>[A-Za-z]+)\)\s*$') { continue }
    $name = $Matches.name
    $depth = [int]($Matches.prefix.Length / 3)
    if ($name -eq 'Theme') { continue }
    if (-not $registry.ContainsKey($name)) { $errors.Add('Unknown tree node: '+$name) }
    if ($nodes.Contains($name)) { $errors.Add('Duplicate tree node: '+$name) }
    $nodes.Add($name)
    if ($depth -gt 0) {
        if (-not $stack.ContainsKey($depth-1)) { throw 'Missing parent for '+$name }
        $edges.Add([pscustomobject]@{Target=$name; Requires=$stack[$depth-1]; Kind='Parent'})
    }
    $stack[$depth] = $name
}
$additional = [regex]::Match($architecture, '(?s)일부 기능에는 트리의 부모 외에도.*?(?=다음 관계는)').Value
$foundation = [regex]::Match($architecture, '(?s)공통 조건을 사용하는 아래 기능은.*?(?=FeatureConfiguration은 판정 서비스)').Value
foreach ($section in @(@{Text=$additional;Kind='Additional'},@{Text=$foundation;Kind='Foundation'})) {
    $count = 0
    foreach ($line in ($section.Text -split '\r?\n')) {
        $links = [regex]::Matches($line, '\]\(\.\./03_Features/([A-Za-z]+)\.md\)')
        if ($links.Count -ne 2) { continue }
        $edges.Add([pscustomobject]@{Target=$links[0].Groups[1].Value;Requires=$links[1].Groups[1].Value;Kind=$section.Kind})
        $count++
    }
    if ($count -ne 4) { $errors.Add('Expected 4 '+$section.Kind+' dependencies') }
}
if ($nodes.Count -ne 28) { $errors.Add('Expected 28 selectable tree nodes') }
foreach ($name in $registry.Keys) {
    if ($name -notin @('FeatureConfiguration','Conditions') -and -not $nodes.Contains($name)) { $errors.Add('Unclassified feature: '+$name) }
}
$pairs = @{}
foreach ($edge in $edges) {
    if (-not $registry.ContainsKey($edge.Target) -or -not $registry.ContainsKey($edge.Requires)) { $errors.Add('Unknown dependency endpoint') }
    $key = $edge.Target+'|'+$edge.Requires
    if ($pairs.ContainsKey($key) -or $edge.Target -eq $edge.Requires) { $errors.Add('Duplicate/self dependency: '+$key) }
    $pairs[$key] = $true
}
$visited = @{}
while ($visited.Count -lt $registry.Count) {
    $ready = @($registry.Keys | Where-Object { -not $visited.ContainsKey($_) } | Where-Object {
        $name = $_
        @($edges | Where-Object { $_.Target -eq $name -and -not $visited.ContainsKey($_.Requires) }).Count -eq 0
    })
    if ($ready.Count -eq 0) { $errors.Add('Document dependency cycle'); break }
    foreach ($name in $ready) { $visited[$name] = $true }
}
$hashMismatches = @($baseline.assetHashes | Where-Object {
    if ($_.Path -match '\.(unity|scenetemplate)(\.meta)?$') { throw 'Scene fingerprint inspection is excluded' }
    (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -ne $_.SHA256
} | ForEach-Object Path)
if ($hashMismatches.Count -gt 0) { $errors.Add('Product asset fingerprint changed') }
$currentAssets = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File | Where-Object { $_.Name -notmatch '\.(unity|scenetemplate)(\.meta)?$' })
if ($currentAssets.Count -ne $baseline.assetHashes.Count) { $errors.Add('Product asset inventory changed') }
if (@($baseline.sourceChecks | Where-Object { -not $_.MatchesPhase01 }).Count -gt 0) { $errors.Add('Baseline differs from Phase01') }
if (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakPolicyMutation.json')) { $errors.Add('Active policy mutation backup') }
$result = [ordered]@{
    Scope='Step01 document/source survey; not product graph validation or NUnit execution'
    Date='2026-11-27'; FeatureMappings=$registry.Count; SelectableFeatures=$nodes.Count
    Foundations=@('FeatureConfiguration','Conditions'); Theme='Deferred to Phase03; no feature ID allocated'
    DependencyEdges=@($edges.ToArray()); DependencyCyclesDetected=($visited.Count -ne $registry.Count)
    ProductFilesUnchanged=$currentAssets.Count; SourceCount=$baseline.sourceCount; AsmdefCount=$baseline.asmdefCount
    Phase01SourceHashMatches=$baseline.sourceChecks.Count; HashMismatches=$hashMismatches
    PlannedNUnitRegressionCases=389; NUnitExecuted=$false; UnityExecuted=$false; BuildExecuted=$false; SceneOperations=$false
    Errors=@($errors.ToArray()); ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
}
$result | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) { exit 1 }
