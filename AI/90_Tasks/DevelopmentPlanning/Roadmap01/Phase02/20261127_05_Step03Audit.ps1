param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))

# Static inventory and source fingerprints; never executes product code or NUnit.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$previous=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_04_Step02Audit.json')) | ConvertFrom-Json
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_03_Step01Baseline.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$phase01Preserved=0
foreach ($file in $baseline.assetHashes) {
    if ($file.Path -match '\.(unity|scenetemplate)(\.meta)?$') {throw 'Scene inspection excluded'}
    if ((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $file.Path) -Algorithm SHA256).Hash -cne $file.SHA256) {$errors.Add('Phase01 file changed: '+$file.Path)}
    else {$phase01Preserved++}
}
$changed=@($previous.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
$allowed='Assets/MorakMorak/Runtime/Core/FeatureInputReader.cs'
if ($changed.Count -ne 1 -or $changed[0] -cne $allowed) {$errors.Add('Unexpected prior source changes: '+($changed -join ','))}
$reader=[IO.File]::ReadAllText((Join-Path $ProjectRoot $allowed))
if (-not $reader.Contains('MaximumFeatures = FeatureGraphLimits.MaximumFeatures;')) {$errors.Add('Expected shared feature-limit delegation not present')}
$sourceFiles=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$hashes=@($sourceFiles | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$testText=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/FeatureDependencyGraphTests.cs'))
$plain=[regex]::Matches($testText,'(?m)^\s*\[Test\]').Count
$cases=[regex]::Matches($testText,'(?m)^\s*\[TestCase\(').Count
$graph=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Configuration/FeatureDependencies.json')) | ConvertFrom-Json
[ordered]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step03';Status='CodeAndStaticVerificationComplete'
    Phase01ProductFilesPreserved=$phase01Preserved;PreviousSourcesUnchanged=($previous.SourceHashes.Count-$changed.Count)
    IntentionalPreviousSourceChanges=$changed;Reason='Single shared MaximumFeatures=256 constant; no selection semantics changed'
    CSharpSources=$sourceFiles.Count;NewSources=($sourceFiles.Count-$previous.CSharpSources);SourceHashes=$hashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -Filter '*.asmdef').Count
    GraphSource='Assets/MorakMorak/Configuration/FeatureDependencies.json';GraphSchema=$graph.graphSchema;GraphRevision=$graph.graphRevision;Edges=$graph.dependencies.Count
    NewPlainTests=$plain;NewParameterizedCases=$cases;NewPlannedNUnitCases=($plain+$cases);PlannedCombinedNUnitCases=($previous.PlannedCombinedCases+$plain+$cases)
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false
    Errors=@($errors.ToArray());ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
} | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) {exit 1}
