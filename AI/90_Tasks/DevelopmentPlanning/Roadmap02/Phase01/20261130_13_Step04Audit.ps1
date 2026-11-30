param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Numerics
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
$results = [Collections.Generic.List[object]]::new()
function Require([bool]$ok,[string]$name) {
    $results.Add([pscustomobject]@{Name=$name;Passed=$ok})
    if(-not $ok){$errors.Add($name)}
}
function ReadJson([string]$path){[IO.File]::ReadAllText((Join-Path $ProjectRoot $path))|ConvertFrom-Json}
$limits = ReadJson 'AI/00_Project/NUMERIC_POLICY.json'
function NewRationalValue([System.Numerics.BigInteger]$n,[System.Numerics.BigInteger]$d) {
    if($d -le 0){throw 'InvalidRational'}
    if($n.ToString().TrimStart('-').Length -gt $limits.maxIntermediateDigits -or $d.ToString().Length -gt $limits.maxIntermediateDigits){throw 'NumericLimitExceeded'}
    $g = [System.Numerics.BigInteger]::GreatestCommonDivisor([System.Numerics.BigInteger]::Abs($n),$d)
    $n = [System.Numerics.BigInteger]::Divide($n,$g)
    $d = [System.Numerics.BigInteger]::Divide($d,$g)
    if($n.ToString().TrimStart('-').Length -gt $limits.maxCanonicalDigits -or $d.ToString().Length -gt $limits.maxCanonicalDigits){throw 'NumericLimitExceeded'}
    [pscustomobject]@{N=$n;D=$d}
}
function ReadR([string]$text) {
    if($text -match '\A(-?[0-9]+)(?:/([0-9]+))?\z') {
        $n=[System.Numerics.BigInteger]::Parse($Matches[1]);$d=[System.Numerics.BigInteger]::One
        if($Matches[2]){$d=[System.Numerics.BigInteger]::Parse($Matches[2])}
        return NewRationalValue $n $d
    }
    throw 'InvalidRational'
}
function AddR($a,$b){NewRationalValue ($a.N*$b.D+$b.N*$a.D) ($a.D*$b.D)}
function SubR($a,$b){NewRationalValue ($a.N*$b.D-$b.N*$a.D) ($a.D*$b.D)}
function MulR($a,$b){NewRationalValue ($a.N*$b.N) ($a.D*$b.D)}
function TextR($r){$r.N.ToString()+'/'+$r.D.ToString()}
function CompareR($a,$b){($a.N*$b.D).CompareTo($b.N*$a.D)}
function Advance($period,$progress,$elapsed,$count,$yield) {
    if($period.N -le 0){throw 'InvalidPeriod'}
    if($progress.N -lt 0 -or (CompareR $progress $period) -ge 0){throw 'InvalidProgress'}
    if($elapsed.N -lt 0){throw 'InvalidDuration'}
    if($count.N -le 0 -or $count.D -ne 1){throw 'InvalidCount'}
    if($yield.N -le 0){throw 'InvalidYield'}
    $total=AddR $progress $elapsed
    $k=[System.Numerics.BigInteger]::Divide(($total.N*$period.D),($total.D*$period.N))
    $cycles=NewRationalValue $k 1
    $remaining=SubR $total (MulR $cycles $period)
    $amount=MulR (MulR $cycles $count) $yield
    [pscustomobject]@{Cycles=$k;Progress=$remaining;Amount=$amount}
}
function ExpectAdvance($fixture) {
    $p=ReadR $fixture[0];$progress=ReadR $fixture[1];$elapsed=ReadR $fixture[2]
    $actual=Advance $p $progress $elapsed (ReadR $fixture[3]) (ReadR $fixture[4])
    Require ($actual.Cycles.ToString() -eq $fixture[5] -and (TextR $actual.Progress) -eq $fixture[6] -and (TextR $actual.Amount) -eq $fixture[7]) "Fixed advance: $($fixture -join ',')"
    $reconstructed=AddR (MulR (NewRationalValue $actual.Cycles 1) $p) $actual.Progress
    Require ((CompareR $reconstructed (AddR $progress $elapsed)) -eq 0) "Elapsed conservation: $($fixture -join ',')"
}
foreach($fixture in @(
    @('1','0','0','1','1','0','0/1','0/1'),
    @('1','0','999/1000','1','1','0','999/1000','0/1'),
    @('1','0','1','1','1','1','0/1','1/1'),
    @('1','0','1001/1000','1','1','1','1/1000','1/1'),
    @('5','7/3','0','2','1/3','0','7/3','0/1'),
    @('5','4999/1000','1/1000','1','100','1','0/1','100/1'),
    @('5','1/3','29/3','2','1/3','2','0/1','4/3'),
    @('1/3','0','6000000000001/6','3','1/7','3000000000000','1/6','9000000000000/7'),
    @('1/3','0','1','2','1/7','3','0/1','6/7'),
    @('2','1/2','3/2','3','3/7','1','0/1','9/7'),
    @('1','2/5','3/5','1','1','1','0/1','1/1'),
    @('1','2/5','5/2','1','1','2','9/10','2/1'),
    @('3/2','1/4','17/4','2','1/7','3','0/1','6/7')
)){ExpectAdvance $fixture}
$splitProgress=ReadR '1/3';$splitAmount=ReadR '0';$splitCycles=[System.Numerics.BigInteger]::Zero
foreach($part in @('2/3','7/2','11/2')) {
    $a=Advance (ReadR '5') $splitProgress (ReadR $part) (ReadR '2') (ReadR '1/3')
    $splitProgress=$a.Progress;$splitAmount=AddR $splitAmount $a.Amount;$splitCycles+=$a.Cycles
}
Require ($splitCycles -eq 2 -and (TextR $splitAmount) -eq '4/3' -and (TextR $splitProgress) -eq '0/1') 'Split and batch fixed expectation agrees'
foreach($point in @(@('1','1/1','0/1','3/5'),@('7/5','2/1','2/5','0/1'),@('2','3/1','0/1','3/5'),@('12/5','4/1','2/5','0/1'))) {
    $old=Advance (ReadR '1') (ReadR '0') (ReadR $point[0]) (ReadR '1') (ReadR '1')
    $new=Advance (ReadR '1') (ReadR '0') (SubR (ReadR $point[0]) (ReadR '2/5')) (ReadR '1') (ReadR '1')
    Require ((TextR (AddR $old.Amount $new.Amount)) -eq $point[1] -and (TextR $old.Progress) -eq $point[2] -and (TextR $new.Progress) -eq $point[3]) "Independent purchase starts at time $($point[0])"
}
$initial=Advance (ReadR '1') (ReadR '0') (ReadR '1') (ReadR '1') (ReadR '1')
$afterBoundary=Advance (ReadR '1') $initial.Progress (ReadR '1') (ReadR '2') (ReadR '1')
Require ((TextR $initial.Amount) -eq '1/1' -and (TextR $afterBoundary.Amount) -eq '2/1') 'At boundary production uses old count before new purchase'
$one=Advance (ReadR '2') (ReadR '1/2') (ReadR '3/2') (ReadR '1') (ReadR '3/7')
$two=Advance (ReadR '2') (ReadR '1/2') (ReadR '3/2') (ReadR '2') (ReadR '3/7')
$three=Advance (ReadR '2') (ReadR '1/2') (ReadR '3/2') (ReadR '3') (ReadR '3/7')
Require ((CompareR (AddR $one.Amount $two.Amount) $three.Amount) -eq 0) 'Equal-progress cohorts can merge quantities'
$differentA=Advance (ReadR '1') (ReadR '0') (ReadR '2/5') (ReadR '1') (ReadR '1')
$differentB=Advance (ReadR '1') (ReadR '3/5') (ReadR '2/5') (ReadR '1') (ReadR '1')
Require ((TextR (AddR $differentA.Amount $differentB.Amount)) -eq '1/1' -and (TextR $differentA.Progress) -eq '2/5' -and (TextR $differentB.Progress) -eq '0/1') 'Different-progress cohorts retain distinct progress'
$large=NewRationalValue ([System.Numerics.BigInteger]::Pow(10,100)) 1
$small=Advance (ReadR '1/3') (ReadR '0') (ReadR '1') (ReadR '2') (ReadR '1/7')
$newBalance=AddR $large $small.Amount
Require ($newBalance.N -eq 7*$large.N+6 -and $newBalance.D -eq 7) 'Tiny payout retained in a large exact balance'
foreach($fixture in @(
    @('0','0','1','1','1','InvalidPeriod'),@('-1','0','1','1','1','InvalidPeriod'),
    @('1','-1/2','1','1','1','InvalidProgress'),@('1','1','1','1','1','InvalidProgress'),
    @('1','0','-1','1','1','InvalidDuration'),@('1','0','1','1/2','1','InvalidCount'),
    @('1','0','1','-1','1','InvalidCount'),@('1','0','1','0','1','InvalidCount'),@('1','0','1','1','0','InvalidYield')
)) {
    $caught=''
    try{Advance (ReadR $fixture[0]) (ReadR $fixture[1]) (ReadR $fixture[2]) (ReadR $fixture[3]) (ReadR $fixture[4])|Out-Null}catch{$caught=$_.Exception.Message}
    Require ($caught -eq $fixture[5]) "Invalid arithmetic input rejected: $($fixture -join ',')"
}
# No disabled/background duration is supplied to Advance; this checks accepted-time arithmetic only.
$frozen=ReadR '2/5'
$resume=Advance (ReadR '1') $frozen (ReadR '3/5') (ReadR '1') (ReadR '1')
Require ((TextR $frozen) -eq '2/5' -and (TextR $resume.Amount) -eq '1/1') 'Excluded pause/off/OS interval is not eligible elapsed; runtime routing remains unexecuted'
$configuration=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/02_Systems/GameConfiguration.md'))
$contentRows=[regex]::Matches($configuration,'(?m)^\| automation-[0-9]{4} \| [^|]+ \| automation \| resource-0001 \| ([0-9]+) \| ([0-9]+) \| ([0-9]+) \| 0 \|\r?$')
Require ($contentRows.Count -eq 3) 'Read actual prototype price/yield/period defaults'
$wallet=[System.Numerics.BigInteger]::Zero;$owned=@{};$purchaseTicks=[Collections.Generic.List[int]]::new();$totalTen=ReadR '0'
foreach($row in $contentRows){$a=Advance (ReadR $row.Groups[3].Value) (ReadR '0') (ReadR '10') (ReadR '1') (ReadR $row.Groups[2].Value);$totalTen=AddR $totalTen $a.Amount}
Require ((TextR $totalTen) -eq '260/1') 'Actual default independent kinds produce 260 total in ten seconds'
foreach($tick in 1..360) {
    for($kind=0;$kind -lt $contentRows.Count;$kind++) {
        if($owned.ContainsKey($kind) -and ($tick-$owned[$kind])%(2*[int]$contentRows[$kind].Groups[3].Value) -eq 0){$wallet += [int]$contentRows[$kind].Groups[2].Value}
    }
    $wallet += [System.Numerics.BigInteger]::One
    $next=$purchaseTicks.Count
    if($next -lt $contentRows.Count -and $wallet -ge [int]$contentRows[$next].Groups[1].Value){$wallet -= [int]$contentRows[$next].Groups[1].Value;$owned[$next]=$tick;$purchaseTicks.Add($tick)}
}
Require (($purchaseTicks -join ',') -eq '10,77,329' -and $wallet -eq 425) 'Step 2 first-purchase-only growth path unchanged under adopted policy'
$baselinePath='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline=ReadJson $baselinePath;$preservation=[ordered]@{}
foreach($group in @('SourceHashes','ToolHashes','Inputs')) {
    $changed=@($baseline.$group|Where-Object{-not(Test-Path -LiteralPath(Join-Path $ProjectRoot $_.Path)) -or (Get-FileHash -LiteralPath(Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -ne $_.SHA256}|ForEach-Object Path)
    $preservation[$group]=[ordered]@{Checked=@($baseline.$group).Count;Changed=$changed}
    Require ($changed.Count -eq 0) "Preserved baseline $group"
}
$scriptCount=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs').Count
$asmdefs=@(Get-ChildItem -LiteralPath(Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
Require ($scriptCount -eq 136 -and $asmdefs -eq 7) 'No runtime/test/assembly additions'
$plan=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach($n in 1..4){Require ($plan -match "(?m)^\| $n \| .*\| 완료 \|\r?$") "Completed step $n"}
foreach($n in 5..9){Require ($plan -match "(?m)^\| $n \| .*\| 대기 \|\r?$") "Pending step $n"}
$task=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_13_Step04ProductionPolicy.md'))
foreach($section in @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')){Require ($task -match "(?m)^# $([regex]::Escape($section))\r?$") "Task section $section"}
$detail=Join-Path $ProjectRoot '.utmp/roadmap02-step04';[IO.Directory]::CreateDirectory($detail)|Out-Null
$checks=@()
foreach($check in @('StaticProject','RuleDocuments','Architecture','FeatureGraph','TimePolicy')) {
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot "Tools/Validation/Test-$check.ps1") -ProjectRoot $ProjectRoot);$code=$LASTEXITCODE;$text=$raw -join [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $detail "$check.json"),$text,[Text.UTF8Encoding]::new($false));$report=$text|ConvertFrom-Json
    Require ($code -eq 0 -and $report.Errors -is [array] -and @($report.Errors).Count -eq 0) "Static check $check"
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
}
$result=[ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step04';Status=$(if($errors.Count -eq 0){'PassedWithinScope'}else{'Failed'});Step04Complete=($errors.Count -eq 0);Phase01Complete=$false
    CompletedSubsteps=@('4-1','4-2','4-3');PendingSteps=@(5..9);PolicyOwner='AI/03_Features/AutomaticProduction.md'
    Model='Independent per-instance progress; exact-equal progress can merge counts; no immediate or retroactive payout.'
    Preservation=$preservation;Baseline=$baselinePath;Scripts=$scriptCount;Assemblies=$asmdefs
    PurchaseHalfSecondTicks=@($purchaseTicks.ToArray());GrowthFinalBalance=$wallet.ToString();StaticChecks=$checks;Assertions=@($results.ToArray());Errors=@($errors.ToArray())
    PriorKnownFindings=6;PriorKnownFindingSource='20261130_10_Step01Audit.json';KnownFindingsRechecked=$false
    UnitTestsAdded=$false;RuntimeTransitionsExecuted=$false;UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequired=$false
    Scope='Host exact rational arithmetic, document/status checks and existing host TimePolicy reference cases only. Off routing, runtime atomicity, ledger/receipts, lifecycle and actual production commands remain acceptance requirements, not executed tests.'
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_13_Step04Audit.json'),($result|ConvertTo-Json -Depth 14)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Assertions=$results.Count;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count -gt 0){exit 1}
