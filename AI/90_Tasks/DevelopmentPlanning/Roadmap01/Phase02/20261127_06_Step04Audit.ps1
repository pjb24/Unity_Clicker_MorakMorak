param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))

# Inventory and bounded test-source counts only; no C# or NUnit execution.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$previous=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_05_Step03Audit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$mismatches=@($previous.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
if ($mismatches.Count -gt 0) {$errors.Add('Prior C# source changes: '+($mismatches -join ','))}
$sources=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$hashes=@($sources | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$testText=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/FeatureAvailabilityEvaluatorTests.cs'))
$plain=[regex]::Matches($testText,'(?m)^\s*\[Test\]').Count
$parameterized=[regex]::Matches($testText,'(?m)^\s*\[TestCase\(').Count
$sourcesCount=[regex]::Matches($testText,'(?m)^\s*\[TestCaseSource\(').Count
$truthMatch=[regex]::Match($testText,'for\s*\(int mask = 0;\s*mask < (?<count>[0-9]+);\s*mask\+\+\)')
if ($sourcesCount -ne 1 -or -not $truthMatch.Success -or -not $testText.Contains('TestCaseSource(nameof(ChainTruthCases))')) {$errors.Add('Unrecognized bounded truth-table source')}
$truthCases=if ($truthMatch.Success) {[int]$truthMatch.Groups['count'].Value} else {0}
$newCases=$plain+$parameterized+$truthCases
[ordered]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step04';Status='CodeAndStaticPreparationOnly'
    PreviousSourcesPreserved=($previous.SourceHashes.Count-$mismatches.Count);PriorSourceMismatches=$mismatches
    CSharpSources=$sources.Count;NewSources=($sources.Count-$previous.CSharpSources);SourceHashes=$hashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -Filter '*.asmdef').Count
    PlainTests=$plain;ParameterizedCases=$parameterized;TruthTableSourceCases=$truthCases
    NewPlannedNUnitCases=$newCases;PlannedCombinedNUnitCases=($previous.PlannedCombinedNUnitCases+$newCases)
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    ProductSupport='Existing explicit empty registry unchanged; test support is isolated'
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false
    Errors=@($errors.ToArray());ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
} | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) {exit 1}
