param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$GraphPath = 'Assets/MorakMorak/Configuration/FeatureDependencies.json',
    [string]$ProfilePath = 'AI/00_Project/IDENTIFIER_POLICY.json',
    [switch]$StructureOnly
)

# Read-only host checks of the actual authored graph, not C# or NUnit execution.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
function Read-GraphJson([string]$Path) {
    $absolute = if ([IO.Path]::IsPathRooted($Path)) {$Path} else {Join-Path $ProjectRoot $Path}
    [IO.File]::ReadAllText($absolute) | ConvertFrom-Json
}
function Stop-Graph([string]$Code,[string]$Field,[string]$Target,[string]$Cause,[string[]]$Path = @()) {
    $errorValue = [InvalidOperationException]::new($Code)
    $errorValue.Data['Code']=$Code; $errorValue.Data['Field']=$Field
    $errorValue.Data['TargetId']=$Target; $errorValue.Data['CauseId']=$Cause; $errorValue.Data['DependencyPath']=$Path
    throw $errorValue
}
function Assert-GraphObject($Value,[string]$Field,[string[]]$Fields) {
    if ($null -eq $Value -or $Value -isnot [pscustomobject]) { Stop-Graph 'InvalidShape' $Field }
    foreach ($name in $Fields) {
        if ($Value.PSObject.Properties.Name -cnotcontains $name) { Stop-Graph 'MissingField' ($Field+'.'+$name) }
    }
    foreach ($name in $Value.PSObject.Properties.Name) {
        if ($Fields -cnotcontains $name) { Stop-Graph 'UnknownConfigurationField' ($Field+'.'+$name) }
    }
}
function Assert-GraphVersion($Value,[string]$Field) {
    if (($Value -isnot [int] -and $Value -isnot [long]) -or $Value -lt 1 -or $Value -gt [int]::MaxValue) { Stop-Graph 'InvalidVersion' $Field }
}
function Assert-GraphId($Value,[string]$Field) {
    if ($Value -isnot [string] -or $Value -cnotmatch '\Afeature-[0-9]{4}\z' -or $Value -ceq 'feature-0000') { Stop-Graph 'InvalidIdentifier' $Field $Value }
}
function New-OrdinalMap { return ,([Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)) }
function New-OrdinalSet { return ,([Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)) }

$errors = @(); $order = @(); $tokens = 0; $edgeCount = 0; $nodeCount = 0
try {
    $profile = Read-GraphJson $ProfilePath
    $graph = Read-GraphJson $GraphPath
    Assert-GraphObject $graph 'graph' @('graphSchema','graphRevision','dependencies')
    Assert-GraphVersion $graph.graphSchema 'graph.graphSchema'
    if ($graph.graphSchema -ne 1) { Stop-Graph 'UnsupportedFeatureGraphSchema' 'graph.graphSchema' }
    Assert-GraphVersion $graph.graphRevision 'graph.graphRevision'
    if ($graph.dependencies -isnot [Array]) { Stop-Graph 'InvalidShape' 'graph.dependencies' }
    if ($profile.featureRegistry -isnot [Array]) { Stop-Graph 'InvalidShape' 'profile.featureRegistry' }
    $requirements = New-OrdinalMap; $dependents = New-OrdinalMap; $pending = New-OrdinalMap
    $names = New-OrdinalMap; $colors = New-OrdinalMap
    foreach ($entry in $profile.featureRegistry) {
        if ($requirements.Count -ge 256) { Stop-Graph 'FeatureEvaluationBudgetExceeded' 'graph.nodes' }
        Assert-GraphId $entry.id ('graph.nodes['+$requirements.Count+']')
        if ($requirements.ContainsKey($entry.id)) { Stop-Graph 'DuplicateFeatureNode' ('graph.nodes['+$requirements.Count+']') $entry.id }
        $requirements.Add($entry.id,[Collections.Generic.List[object]]::new())
        $dependents.Add($entry.id,[Collections.Generic.List[string]]::new())
        $pending.Add($entry.id,0); $colors.Add($entry.id,0)
        if ($null -eq $entry.documentName -or $names.ContainsKey($entry.documentName)) { Stop-Graph 'InvalidFeatureDocumentName' 'profile.featureRegistry' $entry.id }
        $names.Add($entry.documentName,$entry.id)
    }
    $nodeCount = $requirements.Count
    if ($graph.dependencies.Count -gt 2048) { Stop-Graph 'FeatureEvaluationBudgetExceeded' 'graph.dependencies' }
    $pairs = New-OrdinalSet; $triples = New-OrdinalSet
    for ($index = 0; $index -lt $graph.dependencies.Count; $index++) {
        $edge = $graph.dependencies[$index]; $field = 'graph.dependencies['+$index+']'
        Assert-GraphObject $edge $field @('featureId','requiredFeatureId','kind')
        Assert-GraphId $edge.featureId ($field+'.featureId')
        Assert-GraphId $edge.requiredFeatureId ($field+'.requiredFeatureId')
        if (@('Parent','Additional','Foundation') -cnotcontains $edge.kind -or $edge.kind -isnot [string]) { Stop-Graph 'InvalidRequirementKind' ($field+'.kind') $edge.featureId $edge.requiredFeatureId }
        if (-not $requirements.ContainsKey($edge.featureId)) { Stop-Graph 'UnknownFeature' ($field+'.featureId') $edge.featureId $edge.requiredFeatureId }
        if (-not $requirements.ContainsKey($edge.requiredFeatureId)) { Stop-Graph 'UnknownFeature' ($field+'.requiredFeatureId') $edge.featureId $edge.requiredFeatureId }
        if ($edge.featureId -ceq $edge.requiredFeatureId) { Stop-Graph 'SelfDependency' $field $edge.featureId $edge.requiredFeatureId @($edge.featureId,$edge.featureId) }
        if (-not $pairs.Add($edge.featureId+'|'+$edge.requiredFeatureId)) { Stop-Graph 'DuplicateDependency' $field $edge.featureId $edge.requiredFeatureId }
        $null = $triples.Add($edge.featureId+'|'+$edge.requiredFeatureId+'|'+$edge.kind)
        $requirements[$edge.featureId].Add([pscustomobject]@{Id=$edge.requiredFeatureId;Position=$index})
        $dependents[$edge.requiredFeatureId].Add($edge.featureId)
        $pending[$edge.featureId]++
    }
    $edgeCount = $graph.dependencies.Count
    # Sorted sets make topology independent of JSON input order and host culture.
    $ids = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    foreach ($id in $requirements.Keys) {$null=$ids.Add($id)}
    $active = [Collections.Generic.List[string]]::new()
    function Visit-Graph([string]$Id) {
        $colors[$Id]=1; $active.Add($Id)
        $targets = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
        foreach ($reference in $requirements[$Id]) {$null=$targets.Add($reference.Id)}
        foreach ($target in $targets) {
            if ($colors[$target] -eq 1) {
                $cycle = $active.GetRange($active.IndexOf($target),$active.Count-$active.IndexOf($target)); $cycle.Add($target)
                $closing = @($requirements[$Id] | Where-Object {$_.Id -ceq $target})[0]
                Stop-Graph 'DependencyCycle' ('graph.dependencies['+$closing.Position+']') $Id $target $cycle.ToArray()
            }
            if ($colors[$target] -eq 0) {Visit-Graph $target}
        }
        $active.RemoveAt($active.Count-1); $colors[$Id]=2
    }
    foreach ($id in $ids) {if ($colors[$id] -eq 0) {Visit-Graph $id}}
    $ready = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    foreach ($id in $ids) {if ($pending[$id] -eq 0) {$null=$ready.Add($id)}}
    $ordered = [Collections.Generic.List[string]]::new()
    $counts = New-OrdinalMap; $costs = New-OrdinalMap
    while ($ready.Count -gt 0) {
        $id=$ready.Min; $null=$ready.Remove($id); $ordered.Add($id)
        $count=1; $cost=1
        foreach ($reference in $requirements[$id]) {
            $contribution=$costs[$reference.Id]+$counts[$reference.Id]
            if ($contribution -gt 100000-$cost) {Stop-Graph 'FeatureEvaluationBudgetExceeded' 'graph.paths' $id}
            $cost+=$contribution; $count+=$counts[$reference.Id]
        }
        if ($cost -gt 100000-$tokens) {Stop-Graph 'FeatureEvaluationBudgetExceeded' 'graph.paths' $id}
        $tokens+=$cost; $counts.Add($id,$count); $costs.Add($id,$cost)
        foreach ($dependent in $dependents[$id]) {
            $pending[$dependent]--
            if ($pending[$dependent] -eq 0) {$null=$ready.Add($dependent)}
        }
    }
    $order=@($ordered.ToArray())
    if ($order.Count -ne $nodeCount) {Stop-Graph 'IncompleteGraphOrder' 'graph.dependencies'}
    if (-not $StructureOnly) {
        $architecture=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/ARCHITECTURE.md'))
        $tree=[regex]::Match($architecture,'(?s)아래는 기능 의존성 트리이다.*?```text\r?\n(.*?)```').Groups[1].Value
        if ([string]::IsNullOrWhiteSpace($tree)) {Stop-Graph 'MissingDocumentGraph' 'Architecture.tree'}
        $expected=New-OrdinalSet; $stack=@{}; $treeNodes=New-OrdinalSet
        foreach ($line in ($tree -split '\r?\n')) {
            if ($line -notmatch '^(?<prefix>[ │├└─]*)(?<label>[^()]+)\((?<name>[A-Za-z]+)\)\s*$') {continue}
            $name=$Matches.name; $depth=[int]($Matches.prefix.Length/3)
            if ($name -ceq 'Theme') {continue}
            if (-not $names.ContainsKey($name)) {Stop-Graph 'DocumentGraphMismatch' 'Architecture.tree' $name}
            if (-not $treeNodes.Add($name)) {Stop-Graph 'DocumentGraphMismatch' 'Architecture.tree' $name}
            if ($depth -gt 0) {$null=$expected.Add($names[$name]+'|'+$names[$stack[$depth-1]]+'|Parent')}
            $stack[$depth]=$name
        }
        foreach ($name in $names.Keys) {
            if ($name -cnotin @('FeatureConfiguration','Conditions') -and -not $treeNodes.Contains($name)) {Stop-Graph 'DocumentGraphMismatch' 'Architecture.tree' $name}
        }
        $sections=@(
            @{Kind='Additional';Text=[regex]::Match($architecture,'(?s)일부 기능에는 트리의 부모 외에도.*?(?=다음 관계는)').Value},
            @{Kind='Foundation';Text=[regex]::Match($architecture,'(?s)공통 조건을 사용하는 아래 기능은.*?(?=FeatureConfiguration은 판정 서비스)').Value}
        )
        foreach ($section in $sections) {
            if ([string]::IsNullOrWhiteSpace($section.Text)) {Stop-Graph 'MissingDocumentGraph' ('Architecture.'+$section.Kind)}
            foreach ($line in ($section.Text -split '\r?\n')) {
                $links=[regex]::Matches($line,'\]\(\.\./03_Features/([A-Za-z]+)\.md\)')
                if ($links.Count -ne 2) {continue}
                $target=$links[0].Groups[1].Value; $required=$links[1].Groups[1].Value
                if (-not $names.ContainsKey($target) -or -not $names.ContainsKey($required)) {Stop-Graph 'DocumentGraphMismatch' ('Architecture.'+$section.Kind) $target $required}
                $null=$expected.Add($names[$target]+'|'+$names[$required]+'|'+$section.Kind)
            }
        }
        if (-not $expected.SetEquals($triples)) {Stop-Graph 'DocumentGraphMismatch' 'graph.dependencies'}
    }
} catch {
    $errorValue=$_.Exception
    if ($errorValue.Data.Contains('Code')) {
        $errors=@([pscustomobject]@{Code=$errorValue.Data['Code'];Field=$errorValue.Data['Field'];TargetId=$errorValue.Data['TargetId'];CauseId=$errorValue.Data['CauseId'];DependencyPath=@($errorValue.Data['DependencyPath'])})
    } else {$errors=@([pscustomobject]@{Code='ToolFailure';Field=$GraphPath;Message=$errorValue.Message})}
}
$result=[ordered]@{GraphPath=$GraphPath;ProfilePath=$ProfilePath;DocumentationCompared=(-not $StructureOnly);Nodes=$nodeCount;Edges=$edgeCount;StructuralPathTokens=$tokens;EvaluationOrder=$order;Errors=$errors;Scope='Host graph/data/document checks only; no C# or Unity/NUnit execution'}
$result | ConvertTo-Json -Depth 12
if ($errors.Count -gt 0) {exit 1}
