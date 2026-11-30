param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new()
$previousPath=Join-Path $PSScriptRoot '20261130_17_Step07Audit.json'
$previous=[IO.File]::ReadAllText($previousPath)|ConvertFrom-Json
if($previous.Status -ne 'CompletedWithKnownFindings' -or @($previous.Errors).Count -ne 0 -or $previous.TotalPlannedCases -ne 1198){$errors.Add('Step 7 evidence is not valid')}
if(@($previous.RequiredManualMutationExperiments).Count -ne 0){$errors.Add('Required experiments remain')}
$changed=@()
foreach($entry in $previous.Fingerprints){
    $path=Join-Path $ProjectRoot $entry.Path
    if(-not(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.SHA256){$changed += $entry.Path;$errors.Add('Changed execution input: '+$entry.Path)}
}
$current=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|ForEach-Object FullName)+@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File|Where-Object{$_.Extension -in @('.ps1','.json')}|ForEach-Object FullName)+@((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'))
foreach($path in $current){
    $relative=$path.Substring($ProjectRoot.Length+1).Replace('\','/')
    if($relative -notin @($previous.Fingerprints|ForEach-Object Path)){$errors.Add('Added execution input: '+$relative)}
}
$fix=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_16_JsonDepthBoundaryStaticValidation.json'))|ConvertFrom-Json
if((Get-FileHash -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/PrototypePolicyCodecTests.cs') -Algorithm SHA256).Hash -ne $fix.TestSourceSHA256){$errors.Add('Reviewed test source differs')}
$reportPath=Join-Path $PSScriptRoot '20261130_16_UserExecutionReport.txt'
$report=[IO.File]::ReadAllText($reportPath)
foreach($phrase in @('Unity Script Compilation 성공함.','Edit Mode 테스트 1198개 시도 및 성공함.','Unity Script Compilation에 대한 예상치 못한 Error와 Warning 없음을 확인함.','Edit Mode 테스트 관련한 예상치 못한 Error와 Warning 없음을 확인함.')){
    if(-not $report.Contains($phrase)){$errors.Add('User report statement missing: '+$phrase)}
}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_18_Step08ExecutionVerification.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){
    if($task -notmatch "(?m)^# $([regex]::Escape($section))\r?$"){$errors.Add('Missing Task section: '+$section)}
}
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($step in 1..8){if($plan -notmatch "(?m)^\| $step \| .*\| 완료 \|\r?$"){$errors.Add('Step not complete: '+$step)}}
if($plan -notmatch '(?m)^\| 9 \| .*\| 대기 \|\r?$'){$errors.Add('Step 9 must remain pending')}
$outputPath=Join-Path $PSScriptRoot '20261130_18_Step08Audit.json'
# Create the linked evidence file before validating document links.
if(-not(Test-Path -LiteralPath $outputPath)){[IO.File]::WriteAllText($outputPath,'{}',[Text.UTF8Encoding]::new($false))}
$checks=@()
foreach($check in @('StaticProject','RuleDocuments','Architecture')){
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot)
    $code=$LASTEXITCODE
    $parsed=($raw -join "`n")|ConvertFrom-Json
    if($code -ne 0 -or @($parsed.Errors).Count -ne 0){$errors.Add('Document check failed: '+$check)}
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($parsed.Errors)}
}
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step08';Status=$(if($errors.Count){'Failed'}else{'Completed'});Step08Complete=($errors.Count -eq 0)
    Substeps=@{Step8_1='Execution evidence matched';Step8_2='Not applicable: no required mutation experiments';Step8_3='Fixed failure and full regression confirmed by user'}
    PreviousAudit='20261130_17_Step07Audit.json';PreviousAuditSHA256=(Get-FileHash -LiteralPath $previousPath -Algorithm SHA256).Hash
    PreservedFingerprintCount=@($previous.Fingerprints).Count;ChangedInputs=$changed;UserReport='20261130_16_UserExecutionReport.txt';UserReportSHA256=(Get-FileHash -LiteralPath $reportPath -Algorithm SHA256).Hash
    HistoricalPlannedCases=1089;NewPlannedCases=109;TotalPlannedCases=1198;UserReportedExecuted=1198;UserReportedPassed=1198
    UserReportedCompilationSuccess=$true;UnexpectedCompilationErrorsWarnings=$false;UnexpectedTestErrorsWarnings=$false
    ActualDiscovered=$null;SeparatelyReportedFailed=$null;Skipped=$null;ActualUnityVersion=$null;ProjectDeclaredUnityVersion='6000.3.5f2';XmlProvided=$false
    EvidenceScope='User original report; missing environment/discovery/skip details remain unconfirmed. No new Unity run or C# mutation detection is claimed.'
    RequiredManualMutationExperiments=@();ManualWorkRequired=$false;Checks=$checks;KnownGuidFindingsFromStep07=6
    UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false
    NextStep=9;Phase01Complete=$false;Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText($outputPath,($result|ConvertTo-Json -Depth 10)+"`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;PreservedInputs=$result.PreservedFingerprintCount;Checks=$checks.Count;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count){exit 1}
