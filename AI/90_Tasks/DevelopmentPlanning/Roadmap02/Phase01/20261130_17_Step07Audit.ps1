param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$detail=Join-Path $ProjectRoot '.utmp/roadmap02-step07'
[IO.Directory]::CreateDirectory($detail)|Out-Null
$errors=[Collections.Generic.List[string]]::new()
$priorPath=Join-Path $PSScriptRoot '20261130_15_Step06Audit.json'
$prior=[IO.File]::ReadAllText($priorPath)|ConvertFrom-Json
$fix=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_16_JsonDepthBoundaryStaticValidation.json'))|ConvertFrom-Json
$testPath='Assets/MorakMorak/Tests/EditMode/PrototypePolicyCodecTests.cs'
$changed=@()
foreach($entry in $prior.Fingerprints){
    $path=Join-Path $ProjectRoot $entry.Path
    if(-not(Test-Path -LiteralPath $path)){$errors.Add('Missing preserved input: '+$entry.Path);continue}
    $hash=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    if($hash -ne $entry.SHA256){
        $changed += $entry.Path
        if($entry.Path -ne $testPath -or $hash -ne $fix.TestSourceSHA256){$errors.Add('Unreviewed changed input: '+$entry.Path)}
    }
}
$currentFiles=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|ForEach-Object FullName)+@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File|Where-Object{$_.Extension -in @('.ps1','.json')}|ForEach-Object FullName)+@((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'))
foreach($path in $currentFiles){
    $relative=$path.Substring($ProjectRoot.Length+1).Replace('\','/')
    if($relative -notin @($prior.Fingerprints|ForEach-Object Path)){$errors.Add('Unreviewed added input: '+$relative)}
}
$oldBaseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot $prior.Baseline))|ConvertFrom-Json
foreach($entry in $oldBaseline.Inputs){
    if((Get-FileHash -LiteralPath(Join-Path $ProjectRoot $entry.Path) -Algorithm SHA256).Hash -ne $entry.SHA256){$errors.Add('Changed historical policy/theme/configuration input: '+$entry.Path)}
}
$checks=@('StaticProject','ProjectBaseline','RuleDocuments','Architecture','NumericPolicy','TimePolicy','IdentifierPolicy','FeatureGraph','FeatureConfiguration','PrototypePolicy','PresentationPackage','Phase02Contracts','CSharpAnalysis')
$results=@()
foreach($check in $checks){
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot)
    $code=$LASTEXITCODE
    $report=($raw -join "`n")|ConvertFrom-Json
    [IO.File]::WriteAllText((Join-Path $detail ($check+'.json')),($report|ConvertTo-Json -Depth 25)+"`n",[Text.UTF8Encoding]::new($false))
    if($check -eq 'ProjectBaseline'){
        $previous=@(($prior.StaticChecks|Where-Object Check -eq $check).Errors)
        if($code -ne 1 -or @($report.Errors).Count -ne 6 -or @($previous).Count -ne 6){$errors.Add('Expected six historical GUID findings')}
        if(Compare-Object @($previous|ForEach-Object{$_|ConvertTo-Json -Compress -Depth 6}) @($report.Errors|ForEach-Object{$_|ConvertTo-Json -Compress -Depth 6})){$errors.Add('Baseline findings changed')}
    }elseif($code -ne 0 -or @($report.Errors).Count -ne 0){$errors.Add('Static check failed: '+$check)}
    if($check -eq 'CSharpAnalysis' -and @($report.Warnings).Count -ne 0){$errors.Add('CSharp analysis warnings')}
    $results += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
    if($check -eq 'Phase02Contracts'){$inventory=$report}
    if($check -eq 'CSharpAnalysis'){$analysis=$report}
}
if($inventory.TotalPlannedCases -ne 1198 -or $inventory.Roadmap2Phase1PlannedCases -ne 109 -or $analysis.Sources -ne 148){$errors.Add('Unexpected current source/test inventory')}
$reused=@('FeatureGraphTools','PrototypePolicyTools','PresentationTools','FeaturePreparationTools','ValidationTools')
foreach($check in $reused){
    $old=$prior.StaticChecks|Where-Object Check -eq $check
    if($old.ExitCode -ne 0 -or @($old.Errors).Count -ne 0){$errors.Add('Cannot reuse failed host evidence: '+$check)}
}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_17_Step07VerificationIntegration.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){
    if($task -notmatch "(?m)^# $([regex]::Escape($section))\r?$"){$errors.Add('Missing Task section: '+$section)}
}
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($step in 1..7){if($plan -notmatch "(?m)^\| $step \| .*\| 완료 \|\r?$"){$errors.Add('Step not complete: '+$step)}}
foreach($step in 8..9){if($plan -notmatch "(?m)^\| $step \| .*\| 대기 \|\r?$"){$errors.Add('Step must remain pending: '+$step)}}
$fingerprints=@($currentFiles|Sort-Object|ForEach-Object{[pscustomobject]@{Path=$_.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash}})
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step07';Status=$(if($errors.Count){'Failed'}else{'CompletedWithKnownFindings'})
    Substeps=@('7-1','7-2','7-3');FreshChecks=$results;ReusedHostChecks=$reused;ReusedEvidence='20261130_15_Step06Audit.json';ReusedEvidenceSHA256=(Get-FileHash -LiteralPath $priorPath -Algorithm SHA256).Hash
    ReuseBasis='Prior source/tool/fixture fingerprints and historical configuration/theme inputs preserved except the reviewed codec test; no host implementation or input changes. No NUnit mutation detection is claimed.'
    ChangedSinceStep06=$changed;Fingerprints=$fingerprints;NewFindingCount=$errors.Count;KnownGuidFindings=6
    HistoricalPlannedCases=1089;NewPlannedCases=$inventory.Roadmap2Phase1PlannedCases;TotalPlannedCases=$inventory.TotalPlannedCases;Sources=$analysis.Sources;Assemblies=$analysis.Assemblies
    UserExecutionEvidence='20261130_16_UserExecutionReport.txt';UserReportedExecuted=1198;UserReportedPassed=1198;UnexpectedUserErrorsWarnings=$false;XmlProvided=$false;ActualDiscovered=$null;Skipped=$null
    RequiredManualMutationExperiments=@();MutationDetectionStatus='Static assertion mapping and existing host invalid-input fixtures; new C# mutants not executed'
    ManualWorkRequired=$false;NextStep=8;Step08Complete=$false;Phase01Complete=$false
    UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_17_Step07Audit.json'),($result|ConvertTo-Json -Depth 14)+"`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;FreshChecks=$checks.Count;ReusedChecks=$reused.Count;TotalCases=$inventory.TotalPlannedCases;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 5
if($errors.Count){exit 1}
