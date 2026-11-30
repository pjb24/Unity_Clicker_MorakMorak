param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))

# Read-only product inspection and document/static checks; no Unity, NUnit, build or Scene access.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new()
function Read-Json([string]$Path){[IO.File]::ReadAllText((Join-Path $ProjectRoot $Path))|ConvertFrom-Json}
function Hash([string]$Path){(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $Path) -Algorithm SHA256).Hash}
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$baselinePath=$folder+'20261130_05_Step09AuthoringFixAudit.json'
$baseline=Read-Json $baselinePath
$diff=[ordered]@{}
foreach($group in @('SourceHashes','ToolHashes','Inputs')){
    $diff[$group]=@($baseline.$group|Where-Object {(Hash $_.Path) -cne $_.SHA256}|ForEach-Object Path)
    if($diff[$group].Count){$errors.Add('Changed baseline group: '+$group)}
}
$oldSources=@($baseline.SourceHashes|ForEach-Object Path)
$sources=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|ForEach-Object {$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/')})
$newSources=@($sources|Where-Object {$_ -notin $oldSources})
if($newSources.Count){$errors.Add('Unexpected new source files')}
$assemblyHashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef'|ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
$pointer=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
if($pointer -cnotmatch '\Apackage-[a-f0-9]{16}\z'){throw 'Invalid package pointer'}
$package='Assets/MorakMorak/Generated/Presentation/'+$pointer
$manifest=Read-Json ($package+'/manifest.json')
$payloadDiff=@($manifest.entries|Where-Object {(Hash ($package+'/'+$_.payloadPath)) -cne $_.payloadSha256}|ForEach-Object payloadPath)
if($package -cne $baseline.Package -or (Hash ($package+'/manifest.json')) -cne $baseline.ManifestSHA256 -or $payloadDiff.Count){$errors.Add('Generated package differs')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Invoke-FeatureMutation.ps1') -ProjectRoot $ProjectRoot -Mode Inspect -Utf8Output
$inspectCode=$LASTEXITCODE
$inspection=($raw -join [Environment]::NewLine)|ConvertFrom-Json
$policyBackup=Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakPolicyMutation.json')
if($inspectCode -ne 0 -or $inspection.Mode -ne 'None' -or $inspection.BackupExists -or $policyBackup){$errors.Add('Mutation state not restored')}
$e=Read-Json ($folder+'20261130_04_Step09Evidence.json')
if(-not $e.Step09Complete -or -not $e.Compilation.Passed -or $e.NormalEditMode.Passed -ne 1089 -or -not $e.FinalPostMutationEditMode.AllTestsPassed){$errors.Add('Required user success evidence missing')}
if(@($e.MutationDetection).Count -ne 5 -or @($e.MutationDetection|Where-Object {-not $_.ExpectedAssertionFailureConfirmed -or -not $_.RestoredSelectedTestPass}).Count){$errors.Add('Required mutation evidence missing')}
foreach($report in $e.UserReports){if((Hash ($folder+$report.File)) -cne $report.SHA256){$errors.Add('User report hash changed: '+$report.Id)}}
$aggregatePath=$folder+'20261130_05_Step09AuthoringFixStaticValidationSummary.json'
$aggregate=Read-Json $aggregatePath
if($aggregate.NewFindingCount -ne 0 -or $aggregate.KnownFindingCount -ne 6 -or @($aggregate.Checks).Count -ne 16){$errors.Add('Unexpected reused aggregate result')}
$checks=@()
foreach($name in @('StaticProject','RuleDocuments','Architecture','PresentationPackage')){
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot ('Tools/Validation/Test-'+$name+'.ps1')) -ProjectRoot $ProjectRoot
    $code=$LASTEXITCODE
    $r=($raw -join [Environment]::NewLine)|ConvertFrom-Json
    $checks += [pscustomobject]@{Check=$name;ExitCode=$code;Report=$r}
    if($code -ne 0 -or @($r.Errors).Count){$errors.Add('Static check failed: '+$name)}
}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_06_Phase03Completion.md'))
$sections=@('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')
foreach($section in $sections){if($task -notmatch ('(?m)^# '+[regex]::Escape($section)+'\r?$')){$errors.Add('Missing Task section: '+$section)}}
foreach($entry in $assemblyHashes){if((Hash $entry.Path) -cne $entry.SHA256){$errors.Add('Assembly modified during audit: '+$entry.Path)}}
$userCopy='game-0001.json'
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap01.Phase03.Step10';Status=$(if($errors.Count){'Failed'}else{'Completed_MinimalFoundationScope'});
    Step10Complete=($errors.Count -eq 0);Phase3Complete=($errors.Count -eq 0);Roadmap01Complete=($errors.Count -eq 0);
    Baseline=[pscustomobject]@{Path=$baselinePath;SHA256=(Hash $baselinePath)};
    ChangedSources=$diff.SourceHashes;ChangedTools=$diff.ToolHashes;ChangedInputs=$diff.Inputs;NewSources=$newSources;Sources=$sources.Count;AssemblyHashes=$assemblyHashes;
    Package=$package;ManifestSHA256=(Hash ($package+'/manifest.json'));PayloadChanges=$payloadDiff;
    MutationInspection=$inspection;PolicyMutationBackupExists=$policyBackup;
    UserEvidence=[pscustomobject]@{Path=($folder+'20261130_04_Step09Evidence.json');SHA256=(Hash ($folder+'20261130_04_Step09Evidence.json'));Reports=@($e.UserReports|Select-Object Id,File,SHA256);NormalReport04Passed=$e.NormalEditMode.Passed;FinalReport06AllPassed=$e.FinalPostMutationEditMode.AllTestsPassed;ExactFinalCount=$null;Xml=$null;UnityVersion=$null;NewMutationExpectedFailures=5;RestoredSelectedPassesCoveredByFinalFullRun=5};
    ReusedAggregate=[pscustomobject]@{Path=$aggregatePath;SHA256=(Hash $aggregatePath);Status=$aggregate.Status;ExitCode=$aggregate.ExitCode;Checks=@($aggregate.Checks).Count;NewFindings=$aggregate.NewFindingCount;KnownFindings=$aggregate.KnownFindingCount;Rerun=$false;Reason='Current source/tool/canonical input fingerprints match the fix snapshot; document-only work. Unchanged host fixture tests are not repeated.'};
    CurrentStaticChecks=$checks;TaskSections=$sections.Count;
    UserSavedCopySHA256=$(if(Test-Path -LiteralPath (Join-Path $ProjectRoot $userCopy)){Hash $userCopy}else{$null});
    Scope='Completed minimal text/color theme and feature-configuration foundation, shared host/authoring and isolated execution gate. Optional Sprite/AudioClip binding boundary exists. No claim of real game commands/progress saving, native audio/image demo, effects or generic prebuilt UI/Object replacement.';
    Next='Roadmap02 planning; theme component extension scope/order to be decided there';
    UnityExecutedByAI=$false;BuildExecutedByAI=$false;NUnitExecutedByAI=$false;SceneOperationsByAI=$false;ProductMutationAppliedOrRestoredByAI=$false;
    Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_06_Phase03CompletionAudit.json'),($result|ConvertTo-Json -Depth 16)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Sources=$sources.Count;StaticChecks=$checks.Count;ReusedAggregate=$aggregate.Status;NewFindings=$aggregate.NewFindingCount;KnownFindings=$aggregate.KnownFindingCount;Errors=$result.Errors}|ConvertTo-Json -Depth 5
if($errors.Count){exit 1}
exit 0
