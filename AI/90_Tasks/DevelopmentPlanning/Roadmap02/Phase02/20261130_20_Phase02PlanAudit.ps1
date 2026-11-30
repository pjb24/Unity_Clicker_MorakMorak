param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new()
$phase1Root=Join-Path $PSScriptRoot '../Phase01'
$completionPath=Join-Path $phase1Root '20261130_19_Phase01CompletionAudit.json'
$completion=[IO.File]::ReadAllText($completionPath)|ConvertFrom-Json
if(-not $completion.Phase01Complete -or @($completion.Errors).Count -ne 0){$errors.Add('Phase 1 prerequisite not complete')}
$step8Path=Join-Path $phase1Root $completion.Step08Audit
if((Get-FileHash -LiteralPath $step8Path -Algorithm SHA256).Hash -ne $completion.Step08AuditSHA256){$errors.Add('Execution audit changed')}
$step8=[IO.File]::ReadAllText($step8Path)|ConvertFrom-Json
$step7Path=Join-Path $phase1Root $step8.PreviousAudit
if((Get-FileHash -LiteralPath $step7Path -Algorithm SHA256).Hash -ne $step8.PreviousAuditSHA256){$errors.Add('Static audit changed')}
$step7=[IO.File]::ReadAllText($step7Path)|ConvertFrom-Json
foreach($entry in @($step7.Fingerprints)+@($completion.DefinitionHashes)){
    $path=Join-Path $ProjectRoot $entry.Path
    if(-not(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.SHA256){$errors.Add('Changed preserved input: '+$entry.Path)}
}
$current=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs'|ForEach-Object FullName)+@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File|Where-Object{$_.Extension -in @('.ps1','.json')}|ForEach-Object FullName)+@((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'))
foreach($path in $current){
    $relative=$path.Substring($ProjectRoot.Length+1).Replace('\','/')
    if($relative -notin @($step7.Fingerprints|ForEach-Object Path)){$errors.Add('Added product/tool input: '+$relative)}
}
$tasks=@('20261130_20_Roadmap02Phase02Plan.md','Presentation/20261130_21_T1PlayerUIPlan.md','Presentation/20261130_22_T2ThemeAssetsPlan.md','Presentation/20261130_23_T3ThemeSchemaPlan.md','Presentation/20261130_24_T4PresentationReplacementPlan.md')
$taskHashes=@()
foreach($relative in $tasks){
    $path=Join-Path $PSScriptRoot $relative
    $text=[IO.File]::ReadAllText($path)
    foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){
        if($text -notmatch "(?m)^# $([regex]::Escape($section))\r?$"){$errors.Add('Missing section: '+$relative+' / '+$section)}
    }
    if($relative.StartsWith('Presentation/')){
        if([regex]::Matches($text,'(?m)^\| T[1-4]-(?:[1-3]|[DIHA][1-3]) \| .*\| 대기 \|\r?$').Count -notin @(3,6)){$errors.Add('Child task rows must all be pending: '+$relative)}
    }else{
        foreach($step in 1..18){
            if($text -notmatch "(?m)^\| $step \| .*\| 대기 \|\r?$"){$errors.Add('Main step must be pending: '+$step)}
            if($text -notmatch "(?m)^## Step $step\. "){$errors.Add('Missing step detail: '+$step)}
        }
    }
    $taskHashes += [pscustomobject]@{Path=$relative;SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
}
$roadmap=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md'))
$phase1=($roadmap -split '## Phase 1:')[1] -split '## Phase 2:'|Select-Object -First 1
$later=($roadmap -split '## Phase 2:')[1]
if([regex]::Matches($phase1,'(?m)^- \[x\]').Count -ne 2 -or [regex]::Matches($later,'(?m)^- \[x\]').Count -ne 0){$errors.Add('Phase completion boundary changed')}
$outputPath=Join-Path $PSScriptRoot '20261130_20_Phase02PlanValidation.json'
if(-not(Test-Path -LiteralPath $outputPath)){[IO.File]::WriteAllText($outputPath,'{}',[Text.UTF8Encoding]::new($false))}
$checks=@()
foreach($check in @('StaticProject','RuleDocuments','Architecture')){
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot)
    $code=$LASTEXITCODE
    $report=($raw -join "`n")|ConvertFrom-Json
    if($code -ne 0 -or @($report.Errors).Count -ne 0){$errors.Add('Document check failed: '+$check)}
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
}
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase02.ExecutionPlan';Status=$(if($errors.Count){'Failed'}else{'PlanPrepared'})
    PlanningOnly=$true;Phase01Complete=$true;Phase02Started=$false;Phase02Complete=$false;Phase03Complete=$false
    PendingSteps=@(1..18);SeparatePresentationPlans=$tasks[1..4];PlanHashes=$taskHashes;Checks=$checks
    Phase01CompletionEvidence='../Phase01/20261130_19_Phase01CompletionAudit.json';Phase01EvidenceSHA256=(Get-FileHash -LiteralPath $completionPath -Algorithm SHA256).Hash
    PreservedRuntimeToolInputs=@($step7.Fingerprints).Count;PreservedOwnerDefinitions=@($completion.DefinitionHashes).Count
    ExistingSources=148;ExistingAssemblies=7;ExistingUserReportedPassed=1198;NewUnitTestsWritten=0;Phase02UnitTestsExecuted=0;KnownGuidFindingsFromPhase01=6
    ManualWorkRequiredNow=$false;Next='Step 1: baseline investigation and implementation contracts'
    UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText($outputPath,($result|ConvertTo-Json -Depth 10)+"`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Plans=$tasks.Count;PendingSteps=18;PreservedInputs=$result.PreservedRuntimeToolInputs;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count){exit 1}
