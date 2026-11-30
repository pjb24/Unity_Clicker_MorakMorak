param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$detail=Join-Path $ProjectRoot '.utmp/roadmap02-step06'
[IO.Directory]::CreateDirectory($detail)|Out-Null
$aggregatePath=Join-Path $detail 'aggregate.json'
& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot 'Tools/Validation/Invoke-Validation.ps1') -ProjectRoot $ProjectRoot -OutputPath $aggregatePath | Out-Null
$aggregateExit=$LASTEXITCODE
$aggregate=[IO.File]::ReadAllText($aggregatePath)|ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
if($aggregateExit -ne 1 -or $aggregate.Status -ne 'KnownFindingsOnly' -or $aggregate.NewFindingCount -ne 0 -or $aggregate.KnownFindingCount -ne 6){$errors.Add('Aggregate differs from six known GUID findings only')}
if(@($aggregate.Checks).Count -ne 18){$errors.Add('Expected eighteen integrated checks')}
$summaries=@()
foreach($check in $aggregate.Checks){
    if($check.Report.Errors -isnot [array]){$errors.Add('Missing error report: '+$check.Check)}
    $scalars=[ordered]@{}
    foreach($property in $check.Report.PSObject.Properties){if($null -ne $property.Value -and ($property.Value -is [string] -or $property.Value -is [ValueType])){$scalars[$property.Name]=$property.Value}}
    $summaries += [pscustomobject]@{Check=$check.Check;ExitCode=$check.ExitCode;Summary=$scalars;Errors=@($check.Report.Errors)}
}
$inventory=($aggregate.Checks|Where-Object Check -eq 'Phase02Contracts').Report
$analysis=($aggregate.Checks|Where-Object Check -eq 'CSharpAnalysis').Report
$prototypeHostReport=($aggregate.Checks|Where-Object Check -eq 'PrototypePolicyTools').Report
if(@($analysis.Errors).Count -ne 0 -or @($analysis.Warnings).Count -ne 0){$errors.Add('CSharp metadata analysis has errors or warnings')}
if($inventory.Phase1PlannedCases -ne 389 -or $inventory.Phase2PlannedCases -ne 393 -or $inventory.Phase3PlannedCases -ne 307 -or $inventory.Roadmap2Phase1PlannedCases -lt 1){$errors.Add('Historical/new test inventory mismatch')}
if($prototypeHostReport.Cases -ne 27 -or @($prototypeHostReport.Errors).Count -ne 0){$errors.Add('Policy CLI fixture evidence incomplete')}
$baselinePath='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot $baselinePath))|ConvertFrom-Json
$expectedChanges=@('Assets/MorakMorak/Runtime/Core/ThemeValueReader.cs','Tools/Validation/Invoke-Validation.ps1','Tools/Validation/Test-Phase02Contracts.ps1','Tools/Validation/Test-ValidationTools.ps1','Tools/Validation/ValidationPolicy.json')
$oldChanges=@()
foreach($group in @('SourceHashes','ToolHashes','Inputs')){
    foreach($entry in $baseline.$group){
        $file=Join-Path $ProjectRoot $entry.Path
        if(-not(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.SHA256){
            $oldChanges += $entry.Path
            if($entry.Path -notin $expectedChanges){$errors.Add('Unexpected preserved baseline change: '+$entry.Path)}
        }
    }
}
$sourceFiles=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$oldSources=@($baseline.SourceHashes|ForEach-Object Path)
$newSources=@($sourceFiles|ForEach-Object{$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/')}|Where-Object{$_ -notin $oldSources})
if($sourceFiles.Count -ne 148 -or $newSources.Count -ne 12){$errors.Add('Unexpected source inventory')}
$fingerprints=@()
$inputPaths=@($sourceFiles|ForEach-Object FullName)+@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File|Where-Object{$_.Extension -in @('.ps1','.json')}|ForEach-Object FullName)+@((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'))
foreach($file in $inputPaths|Sort-Object){$fingerprints += [pscustomobject]@{Path=$file.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash}}
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($step in 1..6){if($plan -notmatch "(?m)^\| $step \| .*\| 완료 \|\r?$"){$errors.Add('Step not complete in plan: '+$step)}}
foreach($step in 7..9){if($plan -notmatch "(?m)^\| $step \| .*\| 대기 \|\r?$"){$errors.Add('Step must remain pending: '+$step)}}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_15_Step06PolicyValidation.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){if($task -notmatch "(?m)^# $([regex]::Escape($section))\r?$"){$errors.Add('Missing Task section: '+$section)}}
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step06';Status=$(if($errors.Count){'Failed'}else{'PreparedWithKnownFindings'});Step06PreparationComplete=($errors.Count -eq 0);Step08ExecutionPending=$true;Phase01Complete=$false
    CompletedPreparationSubsteps=@('6-1','6-2','6-3','6-4','6-5');PendingSteps=@(7..9);UnitTestStatus='WrittenAndStaticallyAnalyzedAwaitingUserUnityExecution'
    AggregateExitCode=$aggregateExit;NewFindingCount=$aggregate.NewFindingCount;KnownFindingCount=$aggregate.KnownFindingCount;StaticChecks=$summaries
    HistoricalPlannedCases=1089;NewPlannedCases=$inventory.Roadmap2Phase1PlannedCases;TotalPlannedCases=$inventory.TotalPlannedCases;ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null
    Sources=$sourceFiles.Count;NewSourceFiles=$newSources;Baseline=$baselinePath;IntendedExistingChanges=$oldChanges;Fingerprints=$fingerprints
    RuntimeCommandsImplemented=$false;ProductSupportChanged=$false;UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequired=$true
    ManualWork='User Unity Script Compilation and full EditMode; no Scene, Play, build, Android or new mutation experiment required for this step.'
    Scope='Preparation and host/static evidence only. Full details in ignored .utmp/roadmap02-step06. KnownFindingsOnly retains aggregate exit 1. New NUnit cases have not been executed by AI or confirmed by user.'
    Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_15_Step06Audit.json'),($result|ConvertTo-Json -Depth 15)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;NewCases=$result.NewPlannedCases;TotalCases=$result.TotalPlannedCases;Checks=$summaries.Count;KnownFindings=$aggregate.KnownFindingCount;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 5
if($errors.Count){exit 1}
