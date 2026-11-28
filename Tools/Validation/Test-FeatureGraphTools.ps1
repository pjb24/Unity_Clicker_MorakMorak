param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Isolated CLI fixtures verify diagnostics and exit codes without executing product C#.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$fixtureRoot = Join-Path $ProjectRoot ('.utmp/FeatureGraphFixtures-'+[Guid]::NewGuid().ToString('N'))
$graphTool = Join-Path $PSScriptRoot 'Test-FeatureGraph.ps1'
$utf8 = [Text.UTF8Encoding]::new($false)
function Id([int]$Number) {'feature-'+$Number.ToString('D4',[Globalization.CultureInfo]::InvariantCulture)}
function Edge([int]$Target,[int]$Required,[string]$Kind='Parent') {
    [pscustomobject]@{featureId=(Id $Target);requiredFeatureId=(Id $Required);kind=$Kind}
}
function Nodes([int]$Count) {for ($index=1;$index -le $Count;$index++) {Id $index}}
function Chain([int]$Count) {for ($index=2;$index -le $Count;$index++) {Edge $index ($index-1)}}
function Case([string]$Name,[string[]]$Nodes,[object[]]$Edges,[string]$Code='',[string]$Field='') {
    [pscustomobject]@{Name=$Name;Nodes=$Nodes;Edges=$Edges;Code=$Code;Field=$Field}
}
$cases=@(
    (Case 'Empty' @() @()),
    (Case 'Single' @(Id 1) @()),
    (Case 'Independent256' @(Nodes 256) @()),
    (Case 'LongChain64' @(Nodes 64) @(Chain 64)),
    (Case 'PathBudgetChain83' @(Nodes 83) @(Chain 83)),
    (Case 'Diamond' @(Nodes 4) @((Edge 2 1),(Edge 3 1),(Edge 4 2),(Edge 4 3 'Additional'))),
    (Case 'Self' @(Id 1) @((Edge 1 1)) 'SelfDependency' 'graph.dependencies[0]'),
    (Case 'Cycle' @(Nodes 3) @((Edge 1 2),(Edge 2 3),(Edge 3 1)) 'DependencyCycle' 'graph.dependencies[2]'),
    (Case 'DisconnectedCycle' @(Nodes 4) @((Edge 3 4),(Edge 4 3)) 'DependencyCycle' 'graph.dependencies[1]'),
    (Case 'MissingTarget' @(Id 1) @((Edge 2 1)) 'UnknownFeature' 'graph.dependencies[0].featureId'),
    (Case 'MissingRequirement' @(Id 1) @((Edge 1 2)) 'UnknownFeature' 'graph.dependencies[0].requiredFeatureId'),
    (Case 'DuplicateEdge' @(Nodes 2) @((Edge 2 1),(Edge 2 1)) 'DuplicateDependency' 'graph.dependencies[1]'),
    (Case 'DuplicatePairDifferentKind' @(Nodes 2) @((Edge 2 1),(Edge 2 1 'Additional')) 'DuplicateDependency' 'graph.dependencies[1]'),
    (Case 'BadKind' @(Nodes 2) @((Edge 2 1 'parent')) 'InvalidRequirementKind' 'graph.dependencies[0].kind'),
    (Case 'NodeBudget257' @(Nodes 257) @() 'FeatureEvaluationBudgetExceeded' 'graph.nodes'),
    (Case 'PathBudgetChain84' @(Nodes 84) @(Chain 84) 'FeatureEvaluationBudgetExceeded' 'graph.paths'),
    (Case 'MalformedId' @('feature-001') @() 'InvalidIdentifier' 'graph.nodes[0]')
)
$cases+=(Case 'DuplicateNode' @((Id 1),(Id 1)) @() 'DuplicateFeatureNode' 'graph.nodes[1]')
$cases+=(Case 'SchemaUnsupported' @(Id 1) @() 'UnsupportedFeatureGraphSchema' 'graph.graphSchema')
$cases+=(Case 'RevisionWrongType' @(Id 1) @() 'InvalidVersion' 'graph.graphRevision')
$cases+=(Case 'MissingDependencies' @(Id 1) @() 'MissingField' 'graph.dependencies')
$cases+=(Case 'DocumentMissingEdges' @() @() 'DocumentGraphMismatch' 'graph.dependencies')
$cases+=(Case 'DocumentWrongKind' @() @() 'DocumentGraphMismatch' 'graph.dependencies')
$exactEdges=@(Chain 83)+@((Edge 84 48))
$cases+=(Case 'ExactPathBudget100000' @(Nodes 89) $exactEdges)
$cases+=(Case 'PathBudget100001' @(Nodes 90) $exactEdges 'FeatureEvaluationBudgetExceeded' 'graph.paths')
$manyEdges=[Collections.Generic.List[object]]::new()
for ($target=2;$target -le 256 -and $manyEdges.Count -lt 2049;$target++) {
    for ($required=1;$required -lt $target -and $manyEdges.Count -lt 2049;$required++) {$manyEdges.Add((Edge $target $required))}
}
$cases+=(Case 'EdgeBudget2049' @(Nodes 256) $manyEdges.ToArray() 'FeatureEvaluationBudgetExceeded' 'graph.dependencies')
$results=[Collections.Generic.List[object]]::new()
$errors=[Collections.Generic.List[string]]::new()
$productPaths=@('Assets/MorakMorak/Configuration/FeatureDependencies.json','AI/00_Project/IDENTIFIER_POLICY.json')
$originalHashes=@($productPaths | ForEach-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_) -Algorithm SHA256).Hash})
try {
    [IO.Directory]::CreateDirectory($fixtureRoot) | Out-Null
    foreach ($case in $cases) {
        $graphPath=Join-Path $fixtureRoot ($case.Name+'-graph.json')
        $profilePath=Join-Path $fixtureRoot ($case.Name+'-profile.json')
        $registry=@($case.Nodes | ForEach-Object {[pscustomobject]@{id=$_;documentName=('Node'+$_.Substring(8))}})
        $graphValue=[ordered]@{graphSchema=1;graphRevision=1;dependencies=@($case.Edges)}
        $profileValue=[ordered]@{featureRegistry=$registry}
        $compareDocuments=$case.Name.StartsWith('Document',[StringComparison]::Ordinal)
        switch ($case.Name) {
            'SchemaUnsupported' {$graphValue.graphSchema=2}
            'RevisionWrongType' {$graphValue.graphRevision='1'}
            'MissingDependencies' {$graphValue.Remove('dependencies')}
            'DocumentMissingEdges' {$profileValue=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/IDENTIFIER_POLICY.json')) | ConvertFrom-Json}
            'DocumentWrongKind' {
                $profileValue=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/IDENTIFIER_POLICY.json')) | ConvertFrom-Json
                $graphValue=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Configuration/FeatureDependencies.json')) | ConvertFrom-Json
                $graphValue.dependencies[0].kind='Additional'
            }
        }
        [IO.File]::WriteAllText($graphPath,($graphValue | ConvertTo-Json -Depth 12),$utf8)
        [IO.File]::WriteAllText($profilePath,($profileValue | ConvertTo-Json -Depth 12),$utf8)
        $before=(Get-FileHash -LiteralPath $graphPath).Hash+(Get-FileHash -LiteralPath $profilePath).Hash
        $arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',$graphTool,'-ProjectRoot',$ProjectRoot,'-GraphPath',$graphPath,'-ProfilePath',$profilePath)
        if (-not $compareDocuments) {$arguments+='-StructureOnly'}
        $raw=@(& powershell @arguments)
        $exitCode=$LASTEXITCODE
        $report=($raw -join [Environment]::NewLine) | ConvertFrom-Json
        $after=(Get-FileHash -LiteralPath $graphPath).Hash+(Get-FileHash -LiteralPath $profilePath).Hash
        $actualCode=if (@($report.Errors).Count -gt 0) {$report.Errors[0].Code} else {''}
        $actualField=if (@($report.Errors).Count -gt 0) {$report.Errors[0].Field} else {''}
        $expectedExit=if ($case.Code) {1} else {0}
        $passed=$exitCode -eq $expectedExit -and $actualCode -ceq $case.Code -and $actualField -ceq $case.Field -and $before -ceq $after -and $report.DocumentationCompared -eq $compareDocuments
        if ($case.Name -ceq 'Diamond') {$passed=$passed -and ($report.EvaluationOrder -join ',') -ceq 'feature-0001,feature-0002,feature-0003,feature-0004' -and $report.StructuralPathTokens -eq 18}
        if ($case.Name -ceq 'PathBudgetChain83') {$passed=$passed -and $report.StructuralPathTokens -eq 98770}
        if ($case.Name -ceq 'ExactPathBudget100000') {$passed=$passed -and $report.StructuralPathTokens -eq 100000}
        if ($case.Name -ceq 'Cycle') {$passed=$passed -and ($report.Errors[0].DependencyPath -join ',') -ceq 'feature-0001,feature-0002,feature-0003,feature-0001'}
        $results.Add([pscustomobject]@{Name=$case.Name;Passed=$passed;ExitCode=$exitCode;ExpectedCode=$case.Code;ActualCode=$actualCode;ActualField=$actualField;InputsPreserved=($before -ceq $after)})
        if (-not $passed) {$errors.Add('FeatureGraph fixture failed: '+$case.Name)}
    }
    for ($index=0;$index -lt $productPaths.Count;$index++) {
        if ((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $productPaths[$index]) -Algorithm SHA256).Hash -cne $originalHashes[$index]) {$errors.Add('Product input changed by fixtures: '+$productPaths[$index])}
    }
} catch {$errors.Add('ToolFailure: '+$_.Exception.Message)}
finally {
    $cleanupPath=[IO.Path]::GetFullPath($fixtureRoot)
    $allowedPrefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if (-not $cleanupPath.StartsWith($allowedPrefix,[StringComparison]::OrdinalIgnoreCase)) {throw 'Fixture cleanup escaped workspace temporary directory'}
    if (Test-Path -LiteralPath $cleanupPath) {Remove-Item -LiteralPath $cleanupPath -Recurse -Force}
}
[ordered]@{Cases=$cases.Count;Passed=@($results | Where-Object Passed).Count;Failed=@($results | Where-Object {-not $_.Passed}).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());Scope='Isolated CLI fixtures only; no product C#/NUnit/Unity execution'} | ConvertTo-Json -Depth 12
if ($errors.Count -gt 0) {exit 1}
