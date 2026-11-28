param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$baseline=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261128_02_LockLifecycleAudit.json')) | ConvertFrom-Json
$evidence=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261127_11_Step09Evidence.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
if($changed.Count -or $hashes.Count -ne $baseline.CSharpSources){$errors.Add('Current source differs from the latest user-verified snapshot')}
if($evidence.Status -cne 'Complete' -or $evidence.ActualAttempted -ne 782 -or $evidence.ActualPassed -ne 782){$errors.Add('Missing latest successful user report')}
if($evidence.MutationDetection.Count -ne 3 -or @($evidence.MutationDetection | Where-Object {!$_.ExpectedFailure -or !$_.ExactBytesRestoredUserReported}).Count){$errors.Add('Missing mutation failure/restore evidence')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Invoke-FeatureMutation.ps1') -ProjectRoot $ProjectRoot -Mode Inspect
$inspectCode=$LASTEXITCODE; $inspect=($raw -join "`n") | ConvertFrom-Json
if($inspectCode -ne 0 -or $inspect.Mode -cne 'None' -or $inspect.BackupExists){$errors.Add('Mutation state is not clean')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryCode=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if($inventoryCode -ne 0 -or $inventory.TotalPlannedCases -ne $evidence.ActualPassed){$errors.Add('Static test inventory does not match latest successful user count')}
$known=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/KnownFindings.json')) | ConvertFrom-Json
$inputPaths=@('AI/00_Project/IDENTIFIER_POLICY.json','Assets/MorakMorak/Configuration/FeatureDependencies.json','Tools/Validation/Phase02Verification.json','Tools/Validation/KnownFindings.json')
[pscustomobject]@{
    Date='2026-11-29';Task='Roadmap01.Phase02.Step10';Scope='Final source/evidence audit; no Unity or product C# execution'
    UserVerifiedSourceBaseline='20261128_02_LockLifecycleAudit.json';SourceChanges=$changed;CSharpSources=$hashes.Count;SourceHashes=$hashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
    Phase1PlannedCases=$inventory.Phase1PlannedCases;Phase2PlannedCases=$inventory.Phase2PlannedCases;PlannedCombinedNUnitCases=$inventory.TotalPlannedCases
    TestMethods=$inventory.Methods.Count;Suites=@($inventory.Methods | Group-Object File | ForEach-Object {[pscustomobject]@{File=$_.Name;Methods=$_.Count;PlannedCases=($_.Group | Measure-Object PlannedCases -Sum).Sum}})
    UserReportedAttempted=$evidence.ActualAttempted;UserReportedPassed=$evidence.ActualPassed;IndependentDiscovered=$null;IndependentFailed=$null;IndependentSkipped=$null
    UserReportedEditorVersion=$evidence.ReportedEditorVersion;Compilation=$evidence.ScriptCompilation;UI=$evidence.UIVerification;LockCleanup=$evidence.LockLifecycleCorrection.LatestUserUI
    MutationState=$inspect.Mode;MutationBackupExists=$inspect.BackupExists;UserReportedMutationFailuresAndExactRestores=$evidence.MutationDetection
    KnownFindings=@($known.findings | ForEach-Object {[pscustomobject]@{Id=$_.id;Status=$_.status;Owner=$_.owner;Followup=$_.followup;SourceTask=$_.sourceTask}})
    InputHashes=@($inputPaths | ForEach-Object {[pscustomobject]@{Path=$_;SHA256=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_) -Algorithm SHA256).Hash}})
    NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ProductSourcesModified=$false;Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
