param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Numerics
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
$results = [Collections.Generic.List[object]]::new()
function Require([bool]$ok,[string]$name) {
    $results.Add([pscustomobject]@{Name=$name;Passed=$ok})
    if (-not $ok) { $errors.Add($name) }
}
function ReadJson([string]$path) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $path)) | ConvertFrom-Json }
$limits = ReadJson 'AI/00_Project/NUMERIC_POLICY.json'
function Rational([System.Numerics.BigInteger]$n,[System.Numerics.BigInteger]$d) {
    if ($d -le 0) { throw 'InvalidPricePolicy' }
    if ($n.ToString().TrimStart('-').Length -gt $limits.maxIntermediateDigits -or $d.ToString().Length -gt $limits.maxIntermediateDigits) { throw 'NumericLimitExceeded' }
    $g = [System.Numerics.BigInteger]::GreatestCommonDivisor([System.Numerics.BigInteger]::Abs($n),$d)
    $n = [System.Numerics.BigInteger]::Divide($n,$g)
    $d = [System.Numerics.BigInteger]::Divide($d,$g)
    if ($n.ToString().TrimStart('-').Length -gt $limits.maxCanonicalDigits -or $d.ToString().Length -gt $limits.maxCanonicalDigits) { throw 'NumericLimitExceeded' }
    [pscustomobject]@{N=$n;D=$d}
}
function ReadR([string]$text) {
    if ([string]::IsNullOrEmpty($text)) { throw 'InvalidPricePolicy' }
    if ($text -match '\A(-?[0-9]+)/([0-9]+)\z') { return Rational ([System.Numerics.BigInteger]::Parse($Matches[1])) ([System.Numerics.BigInteger]::Parse($Matches[2])) }
    if ($text -match '\A(-?[0-9]+)\.([0-9]+)\z') {
        return Rational ([System.Numerics.BigInteger]::Parse($Matches[1]+$Matches[2])) ([System.Numerics.BigInteger]::Pow(10,$Matches[2].Length))
    }
    if ($text -match '\A-?[0-9]+\z') { return Rational ([System.Numerics.BigInteger]::Parse($text)) 1 }
    throw 'InvalidPricePolicy'
}
function Index([string]$value) {
    if ($value -notmatch '\A[0-9]+\z' -or $value.Length -gt 10) { throw 'InvalidPurchaseIndex' }
    $n = [System.Numerics.BigInteger]::Parse($value)
    if ($n -gt [int]::MaxValue) { throw 'InvalidPurchaseIndex' }
    return [int]$n
}
function ReferencePrice([string]$baseText,[string]$ratioText,[string]$indexText) {
    $b = ReadR $baseText
    $r = ReadR $ratioText
    if ($b.N -le 0 -or $r.N -le $r.D) { throw 'InvalidPricePolicy' }
    $n = Index $indexText
    # Bounded fixture oracle only; never allocate huge powers for arbitrary input.
    if ($n -gt 6000) { throw 'ReferenceFixtureLimit' }
    $power = Rational ([System.Numerics.BigInteger]::Pow($r.N,$n)) ([System.Numerics.BigInteger]::Pow($r.D,$n))
    return Rational ($b.N*$power.N) ($b.D*$power.D)
}
function TextR($r) { return $r.N.ToString()+'/'+$r.D.ToString() }
function CompareR($a,$b) { return ($a.N*$b.D).CompareTo($b.N*$a.D) }
function DifferenceR($a,$b) { return Rational ($a.N*$b.D-$b.N*$a.D) ($a.D*$b.D) }
function MustFail([string]$name,[scriptblock]$action,[string]$code) {
    $caught = ''
    try { & $action | Out-Null } catch { $caught = $_.Exception.Message }
    Require ($caught -eq $code) $name
}
$configuration = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/02_Systems/GameConfiguration.md'))
$ratioRows = [regex]::Matches($configuration,'(?m)^\| (automation-[0-9]{4}) \| ([^|\r\n]+) \|\r?$')
Require ($ratioRows.Count -eq 3) 'Three independently configurable default growth ratios'
foreach ($match in $ratioRows) {
    $parsed = ReadR $match.Groups[2].Value.Trim()
    Require ((TextR $parsed) -eq '6/5') "Default ratio: $($match.Groups[1].Value)"
}
$baseRows = [regex]::Matches($configuration,'(?m)^\| (automation-[0-9]{4}) \| [^|]+ \| automation \| resource-0001 \| ([0-9]+) \|')
Require ($baseRows.Count -eq 3) 'Read initial prices from canonical content table'
$expectedDefaults = @(@('10/1','12/1','72/5'),@('100/1','120/1','144/1'),@('1000/1','1200/1','1440/1'))
for ($i=0; $i -lt 3; $i++) {
    for ($n=0; $n -lt 3; $n++) {
        $p = ReferencePrice $baseRows[$i].Groups[2].Value $ratioRows[$i].Groups[2].Value.Trim() ([string]$n)
        Require ((TextR $p) -eq $expectedDefaults[$i][$n]) "Default $i price at index $n"
    }
}
foreach ($fixture in @(
    @('10','6/5','3','432/25'),
    @('25','3/2','0','25/1'),@('25','3/2','1','75/2'),@('25','3/2','2','225/4'),
    @('3/2','5/4','0','3/2'),@('3/2','5/4','1','15/8'),@('3/2','5/4','2','75/32'),
    @('10','1.2','2','72/5'),@('4/5','6/5','2','144/125')
)) {
    $p = ReferencePrice $fixture[0] $fixture[1] $fixture[2]
    Require ((TextR $p) -eq $fixture[3]) "Independent fixed price: $($fixture -join ',')"
}
$price = ReferencePrice '3/2' '5/4' '1'
Require ((CompareR (ReadR '187/100') $price) -lt 0) 'Fractional insufficient balance'
Require ((CompareR (ReadR '15/8') $price) -eq 0 -and (TextR (DifferenceR (ReadR '15/8') $price)) -eq '0/1') 'Exact fractional purchase balance'
Require ((TextR (DifferenceR (ReadR '47/25') $price)) -eq '1/200') 'Fractional surplus retained'
$sameDisplayPrice = ReferencePrice '4/5' '6/5' '2'
Require ((CompareR (ReadR '23/20') $sameDisplayPrice) -lt 0 -and (TextR (DifferenceR $sameDisplayPrice (ReadR '23/20'))) -eq '1/500') 'Same truncated display does not imply affordability'
$wallet = ReadR '100'
$wallets = @('90/1','78/1','318/5','1158/25')
for ($n=0; $n -lt 4; $n++) {
    $wallet = DifferenceR $wallet (ReferencePrice '10' '6/5' ([string]$n))
    Require ((TextR $wallet) -eq $wallets[$n]) "Sequential arithmetic balance $n"
}
Require ((TextR (DifferenceR (ReadR '100') $wallet)) -eq '1342/25') 'Four single purchases conserve total cost'
$bigBase = [System.Numerics.BigInteger]::Pow(10,100)
$bigPrice = ReferencePrice $bigBase.ToString() '3/2' '2'
Require ($bigPrice.D -eq 1 -and $bigPrice.N -eq 225*[System.Numerics.BigInteger]::Pow(10,98)) 'Large exact price'
$largeBalance = ReadR ([System.Numerics.BigInteger]::Pow(10,101).ToString())
$largeRemaining = DifferenceR $largeBalance $bigPrice
Require ($largeRemaining.D -eq 1 -and $largeRemaining.N -eq 775*[System.Numerics.BigInteger]::Pow(10,98)) 'Large balance exact subtraction'
$edge = ReferencePrice '10' '6/5' '5263'
Require ($edge.N.ToString().Length -eq 4096 -and $edge.D.ToString().Length -eq 3678) 'Default last representable price boundary'
MustFail 'Default next index exceeds exact numeric range' {ReferencePrice '10' '6/5' '5264'} 'NumericLimitExceeded'
$hugeBase = (9*[System.Numerics.BigInteger]::Pow(10,4095)).ToString()
Require ((ReferencePrice $hugeBase '6/5' '0').N.ToString().Length -eq 4096) 'Current price can remain valid at range edge'
MustFail 'Next quote can fail independently of current price' {ReferencePrice $hugeBase '6/5' '1'} 'NumericLimitExceeded'
foreach ($bad in @('-1','1/2','2147483648')) { MustFail "Index rejected: $bad" {Index $bad} 'InvalidPurchaseIndex' }
Require ((Index '2147483647') -eq [int]::MaxValue) 'Power index bound accepted without evaluating huge power'
foreach ($bad in @(@('0','6/5'),@('-1','6/5'),@('10','1'),@('10','0'),@('10','-1'),@('10',''))) {
    MustFail "Policy rejected: $($bad -join ',')" {ReferencePrice $bad[0] $bad[1] '0'} 'InvalidPricePolicy'
}
function QuoteCalls([int]$n) {
    $calls = 2
    while ($n -gt 0) {
        if ($n % 2 -eq 1) { $calls++ }
        $n = $n -shr 1
        if ($n -gt 0) { $calls++ }
    }
    return $calls
}
foreach ($fixture in @(@(0,2),@(1,3),@(2,4),@(3,5),@([int]::MaxValue,63))) {
    Require ((QuoteCalls $fixture[0]) -eq $fixture[1]) "Quote public-operation count: $($fixture[0])"
}
Require (1022+(QuoteCalls 0) -eq $limits.maxPrimitiveOperations -and 1022+(QuoteCalls 0)+1 -gt $limits.maxPrimitiveOperations) 'Quote can exhaust remaining budget before affordability comparison'
Require (1023+(QuoteCalls 0) -gt $limits.maxPrimitiveOperations) 'Price multiply exceeds one remaining operation'
$baselinePath = 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline = ReadJson $baselinePath
$preserved = [ordered]@{}
foreach ($group in @('SourceHashes','ToolHashes','Inputs')) {
    $changed = @($baseline.$group | Where-Object { -not (Test-Path -LiteralPath (Join-Path $ProjectRoot $_.Path)) -or (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -ne $_.SHA256 } | ForEach-Object Path)
    $preserved[$group] = [ordered]@{Checked=@($baseline.$group).Count; Changed=$changed}
    Require ($changed.Count -eq 0) "Preservation: $group"
}
$scriptCount = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs').Count
$asmdefCount = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
Require ($scriptCount -eq 136 -and $asmdefCount -eq 7) 'CSharp and assembly inventory unchanged'
$plan = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach ($n in 1..3) { Require ($plan -match "(?m)^\| $n \| .*\| 완료 \|\r?$") "Completed step $n" }
foreach ($n in 4..9) { Require ($plan -match "(?m)^\| $n \| .*\| 대기 \|\r?$") "Pending step $n" }
$detail = Join-Path $ProjectRoot '.utmp/roadmap02-step03'
[IO.Directory]::CreateDirectory($detail) | Out-Null
$checks = @()
foreach ($check in @('StaticProject','RuleDocuments','Architecture','FeatureGraph')) {
    $raw = @(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot "Tools/Validation/Test-$check.ps1") -ProjectRoot $ProjectRoot)
    $code = $LASTEXITCODE
    $text = $raw -join [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $detail "$check.json"),$text,[Text.UTF8Encoding]::new($false))
    $report = $text | ConvertFrom-Json
    Require ($code -eq 0 -and $report.Errors -is [array] -and @($report.Errors).Count -eq 0) "Static check: $check"
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
}
$result = [ordered]@{
    Date='2026-11-30';Task='Roadmap02.Phase01.Step03';Status=$(if($errors.Count -eq 0){'PassedWithinScope'}else{'Failed'})
    Step03Complete=($errors.Count -eq 0);Phase01Complete=$false;CompletedSubsteps=@('3-1','3-2','3-3');PendingSteps=@(4..9)
    PolicyOwner='AI/03_Features/AutomationPurchase.md';DefaultOwner='AI/02_Systems/GameConfiguration.md'
    Formula='basePrice * growthRatio ^ successfulPurchaseCount';DefaultGrowthRatio='6/5';IndexBound='0..2147483647 for price exponent only'
    Preservation=$preserved;Baseline=$baselinePath;Scripts=$scriptCount;Assemblies=$asmdefCount
    StaticChecks=$checks;Assertions=@($results.ToArray());Errors=@($errors.ToArray())
    PriorKnownFindings=6;PriorKnownFindingSource='20261130_10_Step01Audit.json';KnownFindingsRechecked=$false
    RuntimeTransitionTestsExecuted=$false;UnitTestsAdded=$false;UnityExecutedByAI=$false;NUnitExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequired=$false
    Scope='Host rational reference arithmetic, policy decisions and static documentation checks only. No runtime parser/validator/command or atomic-state behavior was executed. GUI/input/supply implementation remains pending.'
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_12_Step03Audit.json'),($result | ConvertTo-Json -Depth 14)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Assertions=$results.Count;Errors=@($errors.ToArray())} | ConvertTo-Json -Depth 4
if($errors.Count -gt 0){exit 1}
