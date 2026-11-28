param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
# Static source inventory, not product/NUnit execution.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$previous=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_07_Step05Audit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($previous.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
if ($changed.Count -gt 0) {$errors.Add('Prior source changes: '+($changed -join ','))}
$files=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$hashes=@($files | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$testCounts=@(foreach ($name in @('ConfigurationJsonCodecTests.cs','FeatureConfigurationWorkspaceTests.cs','ConfigurationStorageTests.cs')) {
    $text=[IO.File]::ReadAllText((Join-Path $ProjectRoot ('Assets/MorakMorak/Tests/EditMode/'+$name)))
    [pscustomobject]@{File=$name;Plain=[regex]::Matches($text,'(?m)^\s*\[Test\]').Count;Parameterized=[regex]::Matches($text,'(?m)^\s*\[TestCase\(').Count}
})
$newCases=0
foreach ($count in $testCounts) {$newCases+=$count.Plain+$count.Parameterized}
[ordered]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step06';Status='CodeAndStaticPreparationOnly'
    PriorSourcesPreserved=($previous.SourceHashes.Count-$changed.Count);PriorSourceChanges=$changed
    CSharpSources=$files.Count;NewSources=($files.Count-$previous.CSharpSources);SourceHashes=$hashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -Filter '*.asmdef').Count
    NewTestSources=$testCounts;NewPlannedNUnitCases=$newCases;PlannedCombinedNUnitCases=($previous.PlannedCombinedNUnitCases+$newCases)
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false
    PhysicalConfigurationIOExecutedByAI=$false;FullGameSessionImplemented=$false;ProgressStoreImplemented=$false
    Errors=@($errors.ToArray());ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
} | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) {exit 1}
