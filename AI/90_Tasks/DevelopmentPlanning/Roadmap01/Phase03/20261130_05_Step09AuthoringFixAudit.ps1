param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop';$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new()
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($folder+'20261130_04_Step09ReadinessAudit.json')))|ConvertFrom-Json
$changed=@($baseline.SourceHashes|Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256}|ForEach-Object Path)
if($changed.Count -ne 1 -or $changed[0] -cne 'Assets/MorakMorak/Editor/PresentationAuthoringWindow.cs'){$errors.Add('Expected only the Authoring Editor source to change')}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|Sort-Object FullName|ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
$old=@($baseline.SourceHashes|ForEach-Object Path);$added=@($hashes|Where-Object {$_.Path -notin $old}|ForEach-Object Path)
if($hashes.Count -ne 136 -or $added.Count -ne 1 -or $added[0] -cne 'Assets/MorakMorak/Tests/EditMode/PresentationAuthoringWindowTests.cs'){$errors.Add('Unexpected new source inventory')}
foreach($path in $added){if([IO.File]::ReadAllText((Join-Path $ProjectRoot ($path+'.meta'))) -cnotmatch '(?m)^guid: [a-f0-9]{32}\r?$'){$errors.Add('Invalid new non-Scene script metadata')}}
$toolChanges=@($baseline.ToolHashes|Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256}|ForEach-Object Path)
if($toolChanges.Count -ne 1 -or $toolChanges[0] -cne 'Tools/Validation/Phase03Verification.json'){$errors.Add('Unexpected validation tool change')}
foreach($inputRow in $baseline.Inputs){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $inputRow.Path)).Hash -cne $inputRow.SHA256){$errors.Add('Authoring input changed: '+$inputRow.Path)}}
$package='Assets/MorakMorak/Generated/Presentation/'+[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
if($package -cne $baseline.Package){$errors.Add('Package pointer changed')}
$manifestPath=Join-Path $ProjectRoot ($package+'/manifest.json')
if((Get-FileHash -LiteralPath $manifestPath).Hash -cne $baseline.ManifestSHA256){$errors.Add('Manifest changed')}
$manifest=[IO.File]::ReadAllText($manifestPath)|ConvertFrom-Json
foreach($entry in $manifest.entries){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot ($package+'/'+$entry.payloadPath))).Hash -cne $entry.payloadSha256){$errors.Add('Payload changed: '+$entry.payloadPath)}}
$userCopyBefore='591D34A8810D0D6E4AAD3AA09B17F41F8A9D8E5ADE1A0F64DF9276BDA9AA6381'
$userCopyHash=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot 'game-0001.json')).Hash
if($userCopyHash -cne $userCopyBefore){$errors.Add('User-created JSON copy changed during fix')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-FeatureConfiguration.ps1') -ProjectRoot $ProjectRoot -DefinitionPath 'game-0001.json'
$copyExit=$LASTEXITCODE;$copy=($raw -join [Environment]::NewLine)|ConvertFrom-Json
if($copyExit -ne 0 -or $copy.Errors.Count -ne 0){$errors.Add('User saved JSON copy did not pass read-only schema checks')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
$analysisExit=$LASTEXITCODE;$analysis=($raw -join [Environment]::NewLine)|ConvertFrom-Json
if($analysisExit -ne 0 -or $analysis.Errors.Count -ne 0 -or $analysis.Warnings.Count -ne 0 -or $analysis.Assemblies -ne 7){$errors.Add('CSharp metadata diagnostics require review')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit=$LASTEXITCODE;$inventory=($raw -join [Environment]::NewLine)|ConvertFrom-Json
$suite=@($inventory.Methods|Where-Object File -ceq 'PresentationAuthoringWindowTests.cs')
if($inventoryExit -ne 0 -or $inventory.TotalPlannedCases -ne 1089 -or $inventory.Methods.Count -ne 306 -or $suite.Count -ne 4 -or ($suite|Measure-Object PlannedCases -Sum).Sum -ne 4){$errors.Add('New regression test inventory mismatch')}
$validation=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($folder+'20261130_05_Step09AuthoringFixStaticValidationSummary.json')))|ConvertFrom-Json
if($validation.Status -cne 'KnownFindingsOnly' -or $validation.NewFindingCount -ne 0 -or $validation.KnownFindingCount -ne 6 -or $validation.ExitCode -ne 1 -or $validation.Checks.Count -ne 16){$errors.Add('Aggregate static verification mismatch')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Invoke-FeatureMutation.ps1') -ProjectRoot $ProjectRoot -Mode Inspect
$inspectExit=$LASTEXITCODE;$inspect=($raw -join [Environment]::NewLine)|ConvertFrom-Json
if($inspectExit -ne 0 -or $inspect.Mode -cne 'None' -or $inspect.BackupExists){$errors.Add('Expected mutation state None')}
$tools=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Tools/Validation') -File|Where-Object {$_.Extension -in @('.ps1','.json')}|Sort-Object Name|ForEach-Object {[pscustomobject]@{Path='Tools/Validation/'+$_.Name;SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
[pscustomobject]@{
    Date='2026-11-30';Task='Roadmap01.Phase03.Step09.AuthoringFix';Status=$(if($errors.Count){'Failed'}else{'FixPrepared_AwaitingUserVerification'})
    SourceHashes=$hashes;Sources=$hashes.Count;ChangedExistingSources=$changed;NewSources=$added;ToolChanges=$toolChanges;ToolHashes=$tools
    RuntimeSourcesChanged=@($changed|Where-Object {$_ -like '*/Runtime/*'});Inputs=$baseline.Inputs;Package=$package;ManifestSHA256=$baseline.ManifestSHA256
    UserSavedCopy=[pscustomobject]@{Path='game-0001.json';SHA256=$userCopyHash;Preserved=($userCopyHash -ceq $userCopyBefore);ReadOnlySchemaCheckExit=$copyExit}
    CSharpErrors=$analysis.Errors;CSharpWarnings=$analysis.Warnings;Assemblies=$analysis.Assemblies
    TotalPlannedCases=$inventory.TotalPlannedCases;Phase3PlannedCases=$inventory.Phase3PlannedCases;TestMethods=$inventory.Methods.Count;NewPlannedCases=4
    AggregateStatus=$validation.Status;AggregateChecks=$validation.Checks.Count;NewFindings=$validation.NewFindingCount;KnownFindings=$validation.KnownFindingCount;MutationState=$inspect.Mode
    PriorUserSuccess=1085;CurrentRevisionUserCompilation=$null;CurrentRevisionUserTests=$null;NativeDialogsVerified=$false;NativeWrapVerified=$false
    UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;Step09Complete=$false
    Scope='Editor fix and metadata/static verification only. Native save/open/layout/wrap and new tests require user recheck.';Errors=@($errors.ToArray())
}|ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
