param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new()
$step8Path=Join-Path $PSScriptRoot '20261130_18_Step08Audit.json'
$step8=[IO.File]::ReadAllText($step8Path)|ConvertFrom-Json
$step7Path=Join-Path $PSScriptRoot '20261130_17_Step07Audit.json'
$step7=[IO.File]::ReadAllText($step7Path)|ConvertFrom-Json
if($step8.Status -ne 'Completed' -or -not $step8.Step08Complete -or @($step8.Errors).Count -ne 0){$errors.Add('Step 8 not completed')}
if((Get-FileHash -LiteralPath $step7Path -Algorithm SHA256).Hash -ne $step8.PreviousAuditSHA256){$errors.Add('Step 7 evidence changed')}
$reportPath=Join-Path $PSScriptRoot $step8.UserReport
if((Get-FileHash -LiteralPath $reportPath -Algorithm SHA256).Hash -ne $step8.UserReportSHA256){$errors.Add('User report changed')}
if($step8.UserReportedExecuted -ne 1198 -or $step8.UserReportedPassed -ne 1198 -or -not $step8.UserReportedCompilationSuccess -or $step8.UnexpectedCompilationErrorsWarnings -or $step8.UnexpectedTestErrorsWarnings){$errors.Add('Execution evidence mismatch')}
if(@($step8.RequiredManualMutationExperiments).Count -ne 0){$errors.Add('Required experiment remains')}
foreach($entry in $step7.Fingerprints){
    $path=Join-Path $ProjectRoot $entry.Path
    if(-not(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.SHA256){$errors.Add('Changed execution input: '+$entry.Path)}
}
$current=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|ForEach-Object FullName)+@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File|Where-Object{$_.Extension -in @('.ps1','.json')}|ForEach-Object FullName)+@((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'))
foreach($path in $current){
    $relative=$path.Substring($ProjectRoot.Length+1).Replace('\','/')
    if($relative -notin @($step7.Fingerprints|ForEach-Object Path)){$errors.Add('Added execution input: '+$relative)}
}
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($step in 1..9){if($plan -notmatch "(?m)^\| $step \| .*\| 완료 \|\r?$"){$errors.Add('Step not complete: '+$step)}}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_19_Phase01Completion.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){
    if($task -notmatch "(?m)^# $([regex]::Escape($section))\r?$"){$errors.Add('Missing Task section: '+$section)}
}
$roadmap=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md'))
$phase1=($roadmap -split '## Phase 1:')[1] -split '## Phase 2:'|Select-Object -First 1
$later=($roadmap -split '## Phase 2:')[1]
if([regex]::Matches($phase1,'(?m)^- \[x\]').Count -ne 2 -or [regex]::Matches($phase1,'(?m)^- \[ \]').Count -ne 0){$errors.Add('Phase 1 criteria not checked')}
if([regex]::Matches($later,'(?m)^- \[x\]').Count -ne 0 -or [regex]::Matches($later,'(?m)^대기\r?$').Count -ne 2){$errors.Add('Later phases must remain pending')}
$outputPath=Join-Path $PSScriptRoot '20261130_19_Phase01CompletionAudit.json'
if(-not(Test-Path -LiteralPath $outputPath)){[IO.File]::WriteAllText($outputPath,'{}',[Text.UTF8Encoding]::new($false))}
$checks=@()
foreach($check in @('PrototypePolicy','StaticProject','RuleDocuments','Architecture')){
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot)
    $code=$LASTEXITCODE
    $parsed=($raw -join "`n")|ConvertFrom-Json
    if($code -ne 0 -or @($parsed.Errors).Count -ne 0){$errors.Add('Final check failed: '+$check)}
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($parsed.Errors)}
}
$ownerDocs=@('AI/02_Systems/GameConfiguration.md','AI/02_Systems/GamePresentation.md','AI/02_Systems/GameState.md','AI/02_Systems/GameSession.md','AI/02_Systems/ProgressRecords.md','AI/03_Features/Resource.md','AI/03_Features/TapResource.md','AI/03_Features/AutomationPurchase.md','AI/03_Features/AutomaticProduction.md')
$ownerHashes=@($ownerDocs|ForEach-Object{[pscustomobject]@{Path=$_;SHA256=(Get-FileHash -LiteralPath(Join-Path $ProjectRoot $_) -Algorithm SHA256).Hash}})
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step09';Status=$(if($errors.Count){'Failed'}else{'Completed'});Step09Complete=($errors.Count -eq 0);Phase01Complete=($errors.Count -eq 0);Roadmap02Complete=$false
    CompletedSubsteps=@('9-1','9-2','9-3');CompletedSteps=@(1..9);Next='Roadmap02.Phase02.ExecutionPlan';ManualWorkRequired=$false
    CriteriaReview='Both Phase 1 criteria mapped to owning definitions, real policy data and independent scenarios in 20261130_19_Phase01Completion.md; future implementation is explicitly separated.'
    Step08Audit='20261130_18_Step08Audit.json';Step08AuditSHA256=(Get-FileHash -LiteralPath $step8Path -Algorithm SHA256).Hash
    PreservedFingerprintCount=@($step7.Fingerprints).Count;DefinitionHashes=$ownerHashes;Checks=$checks
    HistoricalPlannedCases=1089;NewPlannedCases=109;TotalPlannedCases=1198;UserReportedExecuted=1198;UserReportedPassed=1198;UnexpectedUserErrorsWarnings=$false
    ActualDiscovered=$null;Skipped=$null;ActualUnityVersion=$null;XmlProvided=$false;ExecutionEvidence='20261130_16_UserExecutionReport.txt';KnownGuidFindingsFromStep07=6
    ProductSupport='Unchanged revision 1 with empty product registrations';GameplayCommandsImplemented=$false;Phase02Implemented=$false;Phase03Verified=$false;SaveOfflineImplemented=$false
    UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText($outputPath,($result|ConvertTo-Json -Depth 10)+"`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Phase01Complete=$result.Phase01Complete;PreservedInputs=$result.PreservedFingerprintCount;Checks=$checks.Count;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count){exit 1}
