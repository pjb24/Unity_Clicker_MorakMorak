param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new()
$results=[Collections.Generic.List[object]]::new()
function Require([bool]$ok,[string]$name){$results.Add([pscustomobject]@{Name=$name;Passed=$ok});if(-not $ok){$errors.Add($name)}}
function ReadJson([string]$path){[IO.File]::ReadAllText((Join-Path $ProjectRoot $path))|ConvertFrom-Json}
$presentation=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/02_Systems/GamePresentation.md'))
$size=[regex]::Match($presentation,'W>=([0-9]+), H>=([0-9]+)')
$heights=[regex]::Match($presentation,'최소 높이는 ([0-9]+)/([0-9]+)/([0-9]+)')
$ratios=[regex]::Match($presentation,'남는 높이 [^\r\n]*?([0-9]+)/([0-9]+)/([0-9]+)%')
if(-not $size.Success -or -not $heights.Success -or -not $ratios.Success){throw 'Layout definition requires static review; cannot read minimum size/heights/ratios'}
$minWidth=[int]$size.Groups[1].Value;$minHeight=[int]$size.Groups[2].Value
$minimums=@(1..3|ForEach-Object{[int]$heights.Groups[$_].Value})
$weights=@(1..3|ForEach-Object{[int]$ratios.Groups[$_].Value})
Require (($minimums|Measure-Object -Sum).Sum -eq $minHeight) 'Minimum heights sum to minimum supported height'
Require (($weights|Measure-Object -Sum).Sum -eq 100) 'Extra-height weights sum to 100 percent'
function Get-ReferenceLayout([int]$width,[int]$height) {
    if($width -lt $minWidth -or $height -lt $minHeight){return [pscustomobject]@{Supported=$false}}
    # Integer hundredths for these fixed integer-size geometry fixtures.
    $extra=$height-$minHeight
    [pscustomobject]@{Supported=$true;W=100*$width;H=100*$height;Top=100*$minimums[0]+$weights[0]*$extra;Center=100*$minimums[1]+$weights[1]*$extra;Bottom=100*$minimums[2]+$weights[2]*$extra}
}
function Get-ReferenceRegion($layout,[int]$x,[int]$y,[bool]$occluded=$false) {
    if(-not $layout.Supported -or $x -lt 0 -or $y -lt 0 -or $x -ge $layout.W -or $y -ge $layout.H){return 'None'}
    if($occluded){return 'Overlay'}
    if($y -lt $layout.Top){return 'Info'}
    if($y -lt $layout.Top+$layout.Center){return 'Central'}
    return 'PurchaseArea'
}
foreach($fixture in @(@(280,384,6400,16000,16000),@(360,480,8128,20224,19648),@(360,640,11008,27264,25728),@(360,750,12988,32104,29908),@(480,800,13888,34304,31808))) {
    $layout=Get-ReferenceLayout $fixture[0] $fixture[1]
    Require ($layout.Supported -and $layout.Top -eq $fixture[2] -and $layout.Center -eq $fixture[3] -and $layout.Bottom -eq $fixture[4]) "Fixed layout $($fixture[0])x$($fixture[1])"
    Require ($layout.Top+$layout.Center+$layout.Bottom -eq $layout.H) "Exact full-height allocation $($fixture[1])"
    Require ($layout.Top -ge 6400 -and $layout.Center -ge 16000 -and $layout.Bottom -ge 16000) "Minimum regions preserved $($fixture[1])"
}
foreach($fixture in @(@(279,640),@(360,383),@(0,640),@(360,0),@(-1,640))) {
    $layout=Get-ReferenceLayout $fixture[0] $fixture[1]
    Require (-not $layout.Supported -and (Get-ReferenceRegion $layout 1 1) -eq 'None') "Undersized layout cannot accept central input $($fixture -join ',')"
}
$layout=Get-ReferenceLayout 360 640
foreach($fixture in @(@(0,0,'Info'),@(10000,11007,'Info'),@(10000,11008,'Central'),@(35999,38271,'Central'),@(10000,38272,'PurchaseArea'),@(10000,63999,'PurchaseArea'),@(36000,20000,'None'),@(0,64000,'None'),@(-1,20000,'None'))) {
    Require ((Get-ReferenceRegion $layout $fixture[0] $fixture[1]) -eq $fixture[2]) "Half-open geometry edge $($fixture -join ',')"
}
Require ((Get-ReferenceRegion $layout 10000 20000 $true) -eq 'Overlay') 'Opaque overlay wins over central geometric area'
$scaledWidth=[int](1080/3);$scaledHeight=[int]((2400-90-60)/3)
Require ($scaledWidth -eq 360 -and $scaledHeight -eq 750) 'Fixed safe-inset/scale example gives 360x750 logical area'
$tap=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/03_Features/TapResource.md'))
$distanceMatch=[regex]::Match($tap,'\*\*([0-9]+) UI 논리 단위 초과\*\*')
if(-not $distanceMatch.Success){throw 'Gesture distance definition requires static review'}
$distance=[int]$distanceMatch.Groups[1].Value
foreach($fixture in @(@(12,0,$true),@(0,-12,$true),@(-12,0,$true),@(0,12,$true),@(8,8,$true),@(9,8,$false),@(13,0,$false))) {
    $inside=$fixture[0]*$fixture[0]+$fixture[1]*$fixture[1] -le $distance*$distance
    Require ($inside -eq $fixture[2]) "Squared displacement boundary $($fixture[0]),$($fixture[1])"
}
$maxSquared=0
foreach($position in @(@(0,0),@(13,0),@(0,0))){$square=$position[0]*$position[0]+$position[1]*$position[1];if($square -gt $maxSquared){$maxSquared=$square}}
Require ($maxSquared -gt $distance*$distance) 'Return to origin does not remove maximum excursion beyond threshold'
$baselinePath='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline=ReadJson $baselinePath;$preservation=[ordered]@{}
foreach($group in @('SourceHashes','ToolHashes','Inputs')) {
    $changed=@($baseline.$group|Where-Object{-not(Test-Path -LiteralPath(Join-Path $ProjectRoot $_.Path)) -or (Get-FileHash -LiteralPath(Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -ne $_.SHA256}|ForEach-Object Path)
    $preservation[$group]=[ordered]@{Checked=@($baseline.$group).Count;Changed=$changed}
    Require ($changed.Count -eq 0) "Preservation $group"
}
$scriptCount=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs').Count
$asmdefs=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
Require ($scriptCount -eq 136 -and $asmdefs -eq 7) 'No product/test source or assembly additions'
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($step in 1..5){Require ($plan -match "(?m)^\| $step \| .*\| 완료 \|\r?$") "Completed step $step"}
foreach($step in 6..9){Require ($plan -match "(?m)^\| $step \| .*\| 대기 \|\r?$") "Pending step $step"}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_14_Step05InputPresentation.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){Require ($task -match "(?m)^# $([regex]::Escape($section))\r?$") "Task section $section"}
$detail=Join-Path $ProjectRoot '.utmp/roadmap02-step05';[IO.Directory]::CreateDirectory($detail)|Out-Null
$checks=@()
foreach($check in @('StaticProject','RuleDocuments','Architecture','FeatureGraph')) {
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot "Tools/Validation/Test-$check.ps1") -ProjectRoot $ProjectRoot);$code=$LASTEXITCODE;$text=$raw -join [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $detail "$check.json"),$text,[Text.UTF8Encoding]::new($false));$report=$text|ConvertFrom-Json
    Require ($code -eq 0 -and $report.Errors -is [array] -and @($report.Errors).Count -eq 0) "Static check $check"
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
}
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step05';Status=$(if($errors.Count -eq 0){'PassedWithinScope'}else{'Failed'});Step05Complete=($errors.Count -eq 0);Phase01Complete=$false
    CompletedSubsteps=@('5-1','5-2','5-3');PendingSteps=@(6..9);InputOwner='AI/03_Features/TapResource.md';PresentationOwner='AI/02_Systems/GamePresentation.md'
    LayoutMinimumLogicalSize=@($minWidth,$minHeight);MinimumRegionHeights=$minimums;ExtraHeightWeights=$weights;GestureDistanceLimit=$distance
    FutureInputAcceptanceCases=18;FutureThemeTasks=@('T1','T2','T3','T4');ThemeImplementationPhase='Roadmap02.Phase02 before Phase03 mobile integration'
    Preservation=$preservation;Baseline=$baselinePath;Scripts=$scriptCount;Assemblies=$asmdefs;StaticChecks=$checks;Assertions=@($results.ToArray());Errors=@($errors.ToArray())
    PriorKnownFindings=6;PriorKnownFindingSource='20261130_10_Step01Audit.json';KnownFindingsRechecked=$false
    UnitTestsAdded=$false;PointerStateMachineExecuted=$false;ActualPickingExecuted=$false;ThemeEffectsOrPrefabExecuted=$false;UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequired=$false
    Scope='Static geometry/reference arithmetic and document/status/source-preservation checks. Input event sequences, command 0/1 counts, subscriptions, feedback, schema v2 and actual visual/audio/prefab lifecycles are future acceptance requirements, not executed Unity behavior.'
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_14_Step05Audit.json'),($result|ConvertTo-Json -Depth 14)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Assertions=$results.Count;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count -gt 0){exit 1}
