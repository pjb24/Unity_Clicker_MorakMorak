param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
# Synthetic sources only. The sole real-source probe changes a comment in memory.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'FeatureMutation.Manifest.ps1')
$fixtureRoot=Join-Path $ProjectRoot ('.utmp/Phase2MutationBackend-'+[Guid]::NewGuid().ToString('N'))
$results=[Collections.Generic.List[object]]::new(); $errors=[Collections.Generic.List[string]]::new()
$utf8=[Text.UTF8Encoding]::new($false)
$sourceRelative='Assets/MorakMorak/Runtime/Core/PrototypePolicyMath.cs'
$manifestRelative='Tools/Validation/CaseMutations.json'
$phase3ManifestRelative='Tools/Validation/CasePhase3Mutations.json'
$originalBytes=[byte[]](@(239,187,191)+@($utf8.GetBytes("alpha`r`nomega`r`n")))
$cli=Join-Path $PSScriptRoot 'Invoke-FeatureMutation.ps1'
function Write-Bytes([string]$Path,[byte[]]$Bytes) {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path)) | Out-Null
    [IO.File]::WriteAllBytes($Path,$Bytes)
}
function Save-Model($Case,$Model) {Write-Bytes $Case.Manifest ($utf8.GetBytes(($Model | ConvertTo-Json -Depth 10)))}
function New-Case([string]$Name) {
    $root=Join-Path $fixtureRoot $Name
    $case=[pscustomobject]@{Root=$root;Target=(Join-Path $root $sourceRelative);Manifest=(Join-Path $root $manifestRelative);State=(Join-Path $root 'Library/MorakMorakFeatureMutation.json')}
    Write-Bytes $case.Target $originalBytes
    Save-Model $case @{schemaVersion=1;roadmap=2;phase=2;mutations=@(@{
        id='P2SyntheticFixture';path=$sourceRelative;sourceSha256=(Get-MutationHash $originalBytes);from='alpha';to='beta';
        test='MorakMorak.Tests.EditMode.AutomationPurchaseTransitionTests.ExactBoundary_RejectsOnlyShortage';expected='Synthetic host fixture only'
    })}
    Write-Bytes (Join-Path $root $phase3ManifestRelative) ($utf8.GetBytes('{"schemaVersion":1,"roadmap":2,"phase":3,"mutations":[]}'))
    return $case
}
function Read-Model($Case) {return ([IO.File]::ReadAllText($Case.Manifest) | ConvertFrom-Json)}
function Run-Case($Case,[string]$Mode,[string]$Id='P2SyntheticFixture') {
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File $cli -ProjectRoot $Case.Root -Phase2ManifestPath $manifestRelative -Phase3ManifestPath $phase3ManifestRelative -Mode $Mode -Mutation $Id)
    $code=$LASTEXITCODE
    $report=($raw -join "`n") | ConvertFrom-Json
    return [pscustomobject]@{Code=$code;Report=$report}
}
function Check([string]$Name,[bool]$Passed,$Details=$null) {
    $results.Add([pscustomobject]@{Name=$Name;Passed=$Passed;Details=$Details})
    if (!$Passed) {$errors.Add('Phase2 backend fixture failed: '+$Name)}
}
function Reject($Case,[string]$Message,[string]$Id='P2SyntheticFixture') {
    $before=[IO.File]::ReadAllBytes($Case.Target); $manifestBefore=Get-MutationHash ([IO.File]::ReadAllBytes($Case.Manifest))
    $run=Run-Case $Case 'Apply' $Id
    Check ([IO.Path]::GetFileName($Case.Root)) ($run.Code -eq 1 -and @($run.Report.Errors).Count -gt 0 -and
        (($run.Report.Errors -join ' ') -match [regex]::Escape($Message)) -and
        (Get-MutationHash ([IO.File]::ReadAllBytes($Case.Target))) -ceq (Get-MutationHash $before) -and
        (Get-MutationHash ([IO.File]::ReadAllBytes($Case.Manifest))) -ceq $manifestBefore -and !(Test-Path -LiteralPath $Case.State)) $run.Report.Errors
}

function New-Phase3Case([string]$Name,[string]$Path='Assets/MorakMorak/Runtime/Bootstrap/PlayerGameplayHost.cs') {
    $case=New-Case ('Phase3-'+$Name)
    $model=Read-Model $case; $model.mutations=@(); Save-Model $case $model
    $case.Manifest=Join-Path $case.Root $phase3ManifestRelative; $case.Target=Join-Path $case.Root $Path
    Write-Bytes $case.Target $originalBytes
    Save-Model $case @{schemaVersion=1;roadmap=2;phase=3;mutations=@(@{
        id='P3SyntheticFixture';path=$Path;sourceSha256=(Get-MutationHash $originalBytes);from='alpha';to='beta';
        test='MorakMorak.Tests.EditMode.PlayerSafeAreaTests.HostFrame_FlipsPhysicalYThenProjectsOnceAndAppliesParentCoordinates';expected='Synthetic Phase3 only'
    })}
    return $case
}
$junction=$null
try {
    $case=New-Case 'EmptyList'; $model=Read-Model $case; $model.mutations=@(); Save-Model $case $model
    $run=Run-Case $case 'Inspect'
    Check 'EmptyNewListKeepsEightLegacyChoicesAndNone' ($run.Code -eq 0 -and $run.Report.Mode -ceq 'None' -and !$run.Report.BackupExists -and $run.Report.AvailableMutations.Count -eq 8)
    Check 'GuiReadsValidatedLegacyProjectionWithoutCountAssumptions' ($run.Report.SchemaVersion -eq 1 -and $run.Report.Phase2MutationCount -eq 0 -and
        @($run.Report.Mutations.id).Count -eq @($run.Report.AvailableMutations).Count -and
        (@($run.Report.Mutations.id) -join '|') -ceq (@($run.Report.AvailableMutations) -join '|') -and
        @($run.Report.Mutations | Where-Object { !$_.test -or !$_.expected -or !$_.path }).Count -eq 0)

    $case=New-Case 'GuiProjection'; $model=Read-Model $case; $model.mutations[0]|Add-Member -NotePropertyName caseSelector -NotePropertyValue 'fixture input'
    Save-Model $case $model; $run=Run-Case $case 'Inspect'; $choice=@($run.Report.Mutations|Where-Object {$_.id -ceq 'P2SyntheticFixture'})
    Check 'GuiProjectionIncludesPinnedEntryCaseWithoutApplyingIt' ($run.Code -eq 0 -and $run.Report.Phase2MutationCount -eq 1 -and $choice.Count -eq 1 -and
        $choice[0].caseSelector -ceq 'fixture input' -and $choice[0].path -ceq $sourceRelative -and !$run.Report.BackupExists -and
        (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $originalBytes))

    $case=New-Case 'RoundTrip'; $apply=Run-Case $case 'Apply'
    $state=[IO.File]::ReadAllText($case.State) | ConvertFrom-Json
    $mutated=[IO.File]::ReadAllBytes($case.Target)
    Check 'BackupPrecedesWriteAndDiffPinsOriginal' ($apply.Code -eq 0 -and $apply.Report.OriginalSha256 -ceq (Get-MutationHash $originalBytes) -and
        $apply.Report.Diff.From -ceq 'alpha' -and $apply.Report.Diff.To -ceq 'beta' -and
        [Convert]::ToBase64String($originalBytes) -ceq $state.Original -and $mutated[0] -eq 239 -and $utf8.GetString($mutated).Contains("beta`r`nomega`r`n"))
    $inspect=Run-Case $case 'Inspect'
    Check 'InspectActiveNeverWrites' ($inspect.Code -eq 0 -and $inspect.Report.SourceState -ceq 'Mutated' -and !$inspect.Report.RestoreBlocked -and (Get-MutationHash $mutated) -ceq (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))))
    $duplicate=Run-Case $case 'Apply'; $other=Run-Case $case 'Apply' 'P2Other'
    Check 'RejectSameOrDifferentApplyWhileBackupExists' ($duplicate.Code -eq 1 -and $other.Code -eq 1 -and (Get-MutationHash $mutated) -ceq (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -and (Test-Path -LiteralPath $case.State))
    $restore=Run-Case $case 'Restore'; $none=Run-Case $case 'Inspect'
    Check 'RestoreExactBomCrLfAndRemoveBackup' ($restore.Code -eq 0 -and $restore.Report.RestoredExactBytes -and $restore.Report.Diff.To -ceq 'alpha' -and
        (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $originalBytes) -and !(Test-Path -LiteralPath $case.State) -and $none.Report.Mode -ceq 'None')

    $invalid=@(
        @{Name='Schema';Message='Unsupported mutation manifest';Edit={$backendCaseValue.schemaVersion=2}},
        @{Name='VersionType';Message='Unsupported mutation manifest';Edit={$backendCaseValue.schemaVersion='1'}},
        @{Name='WrongPhase';Message='Invalid Roadmap';Edit={$backendCaseValue.phase=1}},
        @{Name='MissingPin';Message='Invalid pinned';Edit={$backendCaseValue.mutations[0].PSObject.Properties.Remove('sourceSha256')}},
        @{Name='BadPin';Message='Invalid pinned';Edit={$backendCaseValue.mutations[0].sourceSha256='bad'}},
        @{Name='UnknownField';Message='Invalid pinned';Edit={$backendCaseValue.mutations[0]|Add-Member -NotePropertyName unexpected -NotePropertyValue 1}},
        @{Name='MissingExpected';Message='Missing mutation';Edit={$backendCaseValue.mutations[0].expected=''}},
        @{Name='DuplicateId';Message='Duplicate or ineffective';Edit={$backendCaseValue.mutations=@($backendCaseValue.mutations[0],$backendCaseValue.mutations[0])}},
        @{Name='NoOp';Message='Duplicate or ineffective';Edit={$backendCaseValue.mutations[0].to=$backendCaseValue.mutations[0].from}},
        @{Name='Traversal';Message='Invalid mutation target';Edit={$backendCaseValue.mutations[0].path='Assets/MorakMorak/Runtime/Core/../PrototypePolicyMath.cs'}},
        @{Name='Absolute';Message='Invalid mutation target';Edit={$backendCaseValue.mutations[0].path='C:/outside.cs'}},
        @{Name='UnsupportedTarget';Message='Invalid mutation target';Edit={$backendCaseValue.mutations[0].path='Assets/MorakMorak/Tests/EditMode/Fixture.cs'}},
        @{Name='UnknownId';Message='Invalid pinned';Edit={$backendCaseValue.mutations[0].id='WrongPrefix'}}
    )
    foreach ($entry in $invalid) {
        $case=New-Case $entry.Name; $backendCaseValue=Read-Model $case; & $entry.Edit; Save-Model $case $backendCaseValue; Reject $case $entry.Message
    }
    $case=New-Case 'UnregisteredId'; Reject $case 'Select exactly one' 'P2NotRegistered'
    $case=New-Case 'ManifestTraversal'
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File $cli -ProjectRoot $case.Root -Phase2ManifestPath '../outside.json' -Mode Apply -Mutation P2SyntheticFixture)
    $code=$LASTEXITCODE; $report=($raw -join "`n")|ConvertFrom-Json
    Check 'ManifestOverrideCannotEscapeRoot' ($code -eq 1 -and ($report.Errors -join ' ').Contains('Invalid mutation path') -and
        !(Test-Path -LiteralPath $case.State) -and (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $originalBytes))
    $case=New-Case 'HashDrift'; Write-Bytes $case.Target ($utf8.GetBytes("alpha`nuser edit")); Reject $case 'source hash changed'
    foreach ($entry in @(@{Name='MissingAnchor';Text='omega'},@{Name='DuplicateAnchor';Text='alpha alpha'})) {
        $case=New-Case $entry.Name; Write-Bytes $case.Target ($utf8.GetBytes($entry.Text)); $model=Read-Model $case
        $model.mutations[0].sourceSha256=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target)); Save-Model $case $model; Reject $case 'anchor changed or ambiguous'
    }
    $case=New-Case 'DuplicateJsonKey'; Write-Bytes $case.Manifest ($utf8.GetBytes('{"schemaVersion":1,"schemaVersion":1,"roadmap":2,"phase":2,"mutations":[]}')); Reject $case 'DuplicateJsonProperty'
    $case=New-Case 'PolicyOverlap'; Write-Bytes (Join-Path $case.Root 'Library/MorakMorakPolicyMutation.json') ($utf8.GetBytes('{}')); Reject $case 'Restore Phase 1'

    $case=New-Case 'EditedRestore'; $null=Run-Case $case 'Apply'; $backupHash=Get-MutationHash ([IO.File]::ReadAllBytes($case.State))
    Write-Bytes $case.Target ($utf8.GetBytes('beta user edit')); $editedHash=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))
    $restore=Run-Case $case 'Restore'; $inspect=Run-Case $case 'Inspect'
    Check 'EditedRestoreRefusedAndInspectExplainsBlock' ($restore.Code -eq 1 -and ($restore.Report.Errors -join ' ').Contains('Source edited') -and
        $inspect.Report.SourceState -ceq 'Edited' -and $inspect.Report.RestoreBlocked -and
        (Get-MutationHash ([IO.File]::ReadAllBytes($case.State))) -ceq $backupHash -and (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq $editedHash)
    Check 'GuiProjectionSurvivesEditedStateAndKeepsRecoveryBlocked' ($inspect.Report.SchemaVersion -eq 1 -and
        @($inspect.Report.Mutations|Where-Object {$_.id -ceq 'P2SyntheticFixture'}).Count -eq 1 -and $inspect.Report.BackupExists -and $inspect.Report.RestoreBlocked)
    Write-Bytes $case.Target $originalBytes; $restore=Run-Case $case 'Restore'
    Check 'AlreadyRestoredOriginalCanCloseRetainedBackup' ($restore.Code -eq 0 -and $restore.Report.RestoredExactBytes -and !(Test-Path -LiteralPath $case.State))

    $case=New-Case 'TamperedBackup'; $null=Run-Case $case 'Apply'; $state=[IO.File]::ReadAllText($case.State)|ConvertFrom-Json
    $state.Mutated=[Convert]::ToBase64String($utf8.GetBytes('tampered')); Write-Bytes $case.State ($utf8.GetBytes(($state|ConvertTo-Json)))
    $before=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target)); $restore=Run-Case $case 'Restore'
    Check 'TamperedBackupCannotOverwriteSource' ($restore.Code -eq 1 -and ($restore.Report.Errors -join ' ').Contains('Backup contents') -and (Test-Path -LiteralPath $case.State) -and (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq $before)

    $case=New-Case 'ChangedManifest'; $null=Run-Case $case 'Apply'; $model=Read-Model $case; $model.mutations[0].sourceSha256='0'*64; Save-Model $case $model
    $before=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target)); $restore=Run-Case $case 'Restore'
    Check 'ChangedPinKeepsRecoveryBackupAndMutatedBytes' ($restore.Code -eq 1 -and (Test-Path -LiteralPath $case.State) -and (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq $before)

    $case=New-Case 'ReparseBackupPath'; $outside=Join-Path $fixtureRoot 'junction-target'; [IO.Directory]::CreateDirectory($outside)|Out-Null
    $junction=Join-Path $case.Root 'Library'; $null=New-Item -ItemType Junction -Path $junction -Target $outside
    Reject $case 'reparse points'
    [IO.Directory]::Delete($junction); $junction=$null


    foreach ($path in @('Assets/MorakMorak/Runtime/Bootstrap/PlayerGameplayHost.cs','Assets/MorakMorak/Runtime/Presentation/PlayerObservationSession.cs')) {
        $case=New-Phase3Case ([IO.Path]::GetFileNameWithoutExtension($path)) $path
        $inspect=Run-Case $case 'Inspect' 'P3SyntheticFixture'
        Check ('Phase3.Inspect.'+[IO.Path]::GetFileName($path)) ($inspect.Code -eq 0 -and $inspect.Report.Mode -ceq 'None' -and
            $inspect.Report.Phase2MutationCount -eq 0 -and $inspect.Report.Phase3MutationCount -eq 1 -and
            @($inspect.Report.Mutations|Where-Object id -ceq 'P3SyntheticFixture').Count -eq 1)
        $apply=Run-Case $case 'Apply' 'P3SyntheticFixture'; $mutated=[IO.File]::ReadAllBytes($case.Target)
        Check ('Phase3.Apply.'+[IO.Path]::GetFileName($path)) ($apply.Code -eq 0 -and $apply.Report.OriginalSha256 -ceq (Get-MutationHash $originalBytes) -and
            $mutated[0] -eq 239 -and $utf8.GetString($mutated).Contains("beta`r`nomega`r`n"))
        $duplicate=Run-Case $case 'Apply' 'P3SyntheticFixture'
        Check ('Phase3.Duplicate.'+[IO.Path]::GetFileName($path)) ($duplicate.Code -eq 1 -and (Test-Path -LiteralPath $case.State) -and
            (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $mutated))
        Write-Bytes $case.Target ($utf8.GetBytes('beta user edit')); $edited=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))
        $restore=Run-Case $case 'Restore' 'P3SyntheticFixture'
        Check ('Phase3.EditedRestore.'+[IO.Path]::GetFileName($path)) ($restore.Code -eq 1 -and (Test-Path -LiteralPath $case.State) -and
            (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq $edited)
        Write-Bytes $case.Target $mutated; $restore=Run-Case $case 'Restore' 'P3SyntheticFixture'; $inspect=Run-Case $case 'Inspect' 'P3SyntheticFixture'
        Check ('Phase3.ExactRestore.'+[IO.Path]::GetFileName($path)) ($restore.Code -eq 0 -and $restore.Report.RestoredExactBytes -and
            (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $originalBytes) -and
            $inspect.Report.Mode -ceq 'None' -and !$inspect.Report.BackupExists)
    }
    $invalidPhase3=@(
        @{Name='WrongPhase';Message='Invalid Roadmap';Edit={$phase3CaseValue.phase=2}},
        @{Name='StringPhase';Message='Invalid Roadmap';Edit={$phase3CaseValue.phase='3'}},
        @{Name='WrongPrefix';Message='Invalid pinned';Edit={$phase3CaseValue.mutations[0].id='P2SyntheticFixture'}},
        @{Name='MissingPin';Message='Invalid pinned';Edit={$phase3CaseValue.mutations[0].PSObject.Properties.Remove('sourceSha256')}},
        @{Name='UnknownField';Message='Invalid pinned';Edit={$phase3CaseValue.mutations[0]|Add-Member -NotePropertyName ManifestPhase -NotePropertyValue 2}},
        @{Name='CoreTarget';Message='Invalid mutation target';Edit={$phase3CaseValue.mutations[0].path='Assets/MorakMorak/Runtime/Core/PrototypePolicyMath.cs'}},
        @{Name='OtherPresentation';Message='Invalid mutation target';Edit={$phase3CaseValue.mutations[0].path='Assets/MorakMorak/Runtime/Presentation/PlayerGameplayView.cs'}},
        @{Name='OtherBootstrap';Message='Invalid mutation target';Edit={$phase3CaseValue.mutations[0].path='Assets/MorakMorak/Runtime/Bootstrap/SessionLifecycleHost.cs'}},
        @{Name='DuplicateId';Message='Duplicate or ineffective';Edit={$phase3CaseValue.mutations=@($phase3CaseValue.mutations[0],$phase3CaseValue.mutations[0])}}
    )
    foreach ($entry in $invalidPhase3) {
        $case=New-Phase3Case $entry.Name; $phase3CaseValue=Read-Model $case; & $entry.Edit; Save-Model $case $phase3CaseValue
        Reject $case $entry.Message 'P3SyntheticFixture'
    }
    $case=New-Case 'Phase2CannotUsePhase3Target'; $model=Read-Model $case
    $model.mutations[0].path='Assets/MorakMorak/Runtime/Bootstrap/PlayerGameplayHost.cs'; Save-Model $case $model; Reject $case 'Invalid mutation target'
    $case=New-Phase3Case 'HashDrift'; Write-Bytes $case.Target ($utf8.GetBytes('alpha user edit')); Reject $case 'source hash changed' 'P3SyntheticFixture'
    foreach ($entry in @(@{Name='MissingAnchor';Text='omega'},@{Name='DuplicateAnchor';Text='alpha alpha'})) {
        $case=New-Phase3Case $entry.Name; Write-Bytes $case.Target ($utf8.GetBytes($entry.Text)); $model=Read-Model $case
        $model.mutations[0].sourceSha256=Get-MutationHash ([IO.File]::ReadAllBytes($case.Target)); Save-Model $case $model
        Reject $case 'anchor changed or ambiguous' 'P3SyntheticFixture'
    }
    $case=New-Phase3Case 'DuplicateJsonKey'
    Write-Bytes $case.Manifest ($utf8.GetBytes('{"schemaVersion":1,"schemaVersion":1,"roadmap":2,"phase":3,"mutations":[]}'))
    Reject $case 'DuplicateJsonProperty' 'P3SyntheticFixture'
    $case=New-Phase3Case 'ManifestTraversal'
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File $cli -ProjectRoot $case.Root -Phase2ManifestPath $manifestRelative -Phase3ManifestPath '../outside.json' -Mode Apply -Mutation P3SyntheticFixture)
    $code=$LASTEXITCODE; $report=($raw -join "`n")|ConvertFrom-Json
    Check 'Phase3.OverrideCannotEscapeRoot' ($code -eq 1 -and ($report.Errors -join ' ').Contains('Invalid mutation path') -and
        !(Test-Path -LiteralPath $case.State) -and (Get-MutationHash ([IO.File]::ReadAllBytes($case.Target))) -ceq (Get-MutationHash $originalBytes))

    # Harmless comment replacement proves the new ID/hash adapter binds only in memory.
    $realSource=Join-Path $ProjectRoot $sourceRelative; $realBefore=Get-MutationHash ([IO.File]::ReadAllBytes($realSource))
    $metadataPath=Join-Path $fixtureRoot 'metadata.json'
    $metadata=@{schemaVersion=1;roadmap=2;phase=2;mutations=@(@{id='P2MetadataFixture';path=$sourceRelative;sourceSha256=$realBefore;
        from='// Definition projections only; never a wallet, command handler or session publisher.';to='// In-memory metadata fixture only.';
        test='MorakMorak.Tests.EditMode.AutomationPurchaseTransitionTests.ExactBoundary_RejectsOnlyShortage';expected='No NUnit execution'})}
    Write-Bytes $metadataPath ($utf8.GetBytes(($metadata|ConvertTo-Json -Depth 8)))
    $relative=$metadataPath.Substring($ProjectRoot.Length+1).Replace('\','/')
    $baselineRaw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot)
    $baselineCode=$LASTEXITCODE; $baseline=($baselineRaw -join "`n")|ConvertFrom-Json
    $baselineWarnings=@($baseline.Warnings|Sort-Object) -join '|'
    Check 'MetadataBaselineHasNoErrors' ($baselineCode -eq 0 -and $baseline.Errors.Count -eq 0)
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot -Mutation P2MetadataFixture -Phase2ManifestPath $relative)
    $code=$LASTEXITCODE; $analysis=($raw -join "`n")|ConvertFrom-Json
    Check 'PinnedNewIdBindsCommentInMemoryWithoutSourceWrite' ($code -eq 0 -and $analysis.Errors.Count -eq 0 -and (@($analysis.Warnings|Sort-Object) -join '|') -ceq $baselineWarnings -and
        $analysis.MutationAppliedInMemory -and !$analysis.NUnitExecuted -and (Get-MutationHash ([IO.File]::ReadAllBytes($realSource))) -ceq $realBefore) @{Sources=$analysis.Sources;Assemblies=$analysis.Assemblies;Errors=$analysis.Errors;Warnings=$analysis.Warnings;BaselineWarnings=$baseline.Warnings}
} catch {$errors.Add('ToolFailure: '+$_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($fixtureRoot)
    $allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'Phase2MutationBackend-*') {throw 'Unsafe backend fixture cleanup'}
    if ($junction -and (Test-Path -LiteralPath $junction)) {[IO.Directory]::Delete($junction)}
    if (Test-Path -LiteralPath $resolved) {Remove-Item -LiteralPath $resolved -Recurse -Force}
}
[pscustomobject]@{Cases=$results.Count;Passed=@($results|Where-Object Passed).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());
    Scope='Synthetic isolated CLI sources/backups and one in-memory comment metadata probe;no actual experiment definitions registered,no live source edits,Emit,Unity,NUnit,build or Scene work.'}|ConvertTo-Json -Depth 7
if ($errors.Count) {exit 1}
