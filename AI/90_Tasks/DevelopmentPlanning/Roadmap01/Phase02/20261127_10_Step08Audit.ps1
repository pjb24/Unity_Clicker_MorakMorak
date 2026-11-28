param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$previous=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261127_09_Step07Audit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($previous.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
if ($changed.Count) {$errors.Add('Prior C# changed: '+($changed -join ','))}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$toolHashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryCode=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if ($inventoryCode -ne 0) {$errors.Add('Contract inventory failed')}
$mutants=@(foreach ($id in @('ClearChildRequest','IgnoreAdditionalDependency','AllowUnimplementedOn')) {
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot -Mutation $id
    $code=$LASTEXITCODE; $report=($raw -join "`n") | ConvertFrom-Json
    if ($code -ne 0 -or !$report.MutationAppliedInMemory -or $report.Errors.Count -or $report.Warnings.Count) {$errors.Add('Mutation syntax/type preparation failed: '+$id)}
    [pscustomobject]@{Mutation=$id;ExitCode=$code;InMemory=$report.MutationAppliedInMemory;Errors=$report.Errors;Warnings=$report.Warnings;TestsExecuted=$false}
})
foreach ($hash in $hashes) {if ((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $hash.Path) -Algorithm SHA256).Hash -cne $hash.SHA256) {$errors.Add('C# modified during static analysis: '+$hash.Path)}}
$active=Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakFeatureMutation.json')
if ($active) {$errors.Add('Active product mutation backup remains')}
[pscustomobject]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step08';Status='StaticAndExecutionPreparationComplete'
    PriorSourcesPreserved=($previous.SourceHashes.Count-$changed.Count);PriorSourceChanges=$changed
    CSharpSources=$hashes.Count;SourceHashes=$hashes;ToolHashes=$toolHashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
    Phase1PlannedNUnitCases=$inventory.Phase1PlannedCases;Phase2PlannedNUnitCases=$inventory.Phase2PlannedCases;PlannedCombinedNUnitCases=$inventory.TotalPlannedCases
    Suites=@($inventory.Methods | Group-Object File | ForEach-Object {[pscustomobject]@{File=$_.Name;Methods=$_.Count;PlannedCases=($_.Group | Measure-Object PlannedCases -Sum).Sum}})
    MutationStaticDiagnostics=$mutants;ActiveProductFeatureMutation=$active
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false;ProductSourceMutationAppliedByAI=$false
    Errors=@($errors.ToArray());ExitCode=$(if($errors.Count){1}else{0})
} | ConvertTo-Json -Depth 10
if ($errors.Count) {exit 1}
