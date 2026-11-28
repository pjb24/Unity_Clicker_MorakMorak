param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
# Source inventory only. No C#/NUnit/Unity execution.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$previous=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_06_Step04Audit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($previous.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
$allowed=@('Assets/MorakMorak/Runtime/Contracts/FeatureAvailabilitySnapshot.cs','Assets/MorakMorak/Runtime/Core/FeatureAvailabilityEvaluator.cs','Assets/MorakMorak/Runtime/Core/FeatureConfigurationValidator.cs')
if (@(Compare-Object $allowed $changed).Count -gt 0) {$errors.Add('Unexpected prior source change set')}
$files=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$hashes=@($files | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$tests=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/FeatureItemAvailabilityTests.cs'))
$plain=[regex]::Matches($tests,'(?m)^\s*\[Test\]').Count
$cases=[regex]::Matches($tests,'(?m)^\s*\[TestCase\(').Count
[ordered]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step05';Status='CodeAndStaticPreparationOnly'
    PriorSourcesUnchanged=($previous.SourceHashes.Count-$changed.Count);IntentionalPriorSourceChanges=$changed
    CSharpSources=$files.Count;NewSources=($files.Count-$previous.CSharpSources);SourceHashes=$hashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -Filter '*.asmdef').Count
    NewPlainTests=$plain;NewParameterizedCases=$cases;NewPlannedNUnitCases=($plain+$cases)
    PlannedCombinedNUnitCases=($previous.PlannedCombinedNUnitCases+$plain+$cases)
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false
    QuantityExecutionVerified=$false;ProductContentSerializerImplemented=$false
    Errors=@($errors.ToArray());ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
} | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) {exit 1}
