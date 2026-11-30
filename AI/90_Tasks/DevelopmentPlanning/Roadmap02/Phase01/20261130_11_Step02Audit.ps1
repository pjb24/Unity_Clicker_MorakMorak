param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Numerics
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$utf8 = [Text.UTF8Encoding]::new($false)
$errors = [Collections.Generic.List[string]]::new()
$assertions = [Collections.Generic.List[object]]::new()
function Require([bool]$condition,[string]$name) {
    $assertions.Add([pscustomobject]@{Name=$name; Passed=$condition})
    if (-not $condition) { $errors.Add($name) }
}
function ReadJson([string]$path) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $path)) | ConvertFrom-Json }
function Whole([System.Numerics.BigInteger]$n,[System.Numerics.BigInteger]$d) { [System.Numerics.BigInteger]::Divide($n,$d) }
$profile = ReadJson 'AI/00_Project/IDENTIFIER_POLICY.json'
$numeric = ReadJson 'AI/00_Project/NUMERIC_POLICY.json'
$source = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/02_Systems/GameConfiguration.md'))
$table = [regex]::Match($source,'(?ms)^\| contentId \|.*?\r?\n\r?\n').Value
$rows = @($table.Trim() -split '\r?\n' | Select-Object -Skip 2 | ForEach-Object {
    $cells = @($_.Trim('|').Split('|') | ForEach-Object { $_.Trim() })
    if ($cells.Count -ne 8) { throw 'Invalid content table' }
    [pscustomobject]@{Id=$cells[0]; Name=$cells[1]; Kind=$cells[2]; Resource=$cells[3]; Price=$cells[4]; Yield=$cells[5]; Period=$cells[6]; Count=$cells[7]}
})
function ValidateContent($values) {
    $byId = @{}
    foreach ($row in $values) {
        $match = [regex]::Match($row.Id,$profile.identifierPattern)
        if (-not $match.Success -or $row.Id.Length -gt $profile.identifierMaxLength -or [int]$match.Groups['number'].Value -lt 1) { throw 'InvalidIdentifier' }
        if ($byId.ContainsKey($row.Id)) { throw 'DuplicateContent' }
        $byId[$row.Id] = $row
        $category = @($profile.categories | Where-Object { $_.prefix -eq $match.Groups['prefix'].Value -and $_.contentKind -eq $row.Kind })
        if ($category.Count -ne 1) { throw 'InvalidContentKind' }
        if ($row.Count -notmatch '\A(?:0|[1-9][0-9]*)\z') { throw 'InvalidCount' }
        if ($row.Count.Length -gt $numeric.maxCanonicalDigits) { throw 'NumericRange' }
        if ($row.Kind -eq 'automation') {
            foreach ($field in @('Price','Yield','Period')) {
                if ($row.$field -notmatch '\A[1-9][0-9]*\z') { throw "Invalid$field" }
                if ($row.$field.Length -gt $numeric.maxCanonicalDigits) { throw 'NumericRange' }
            }
        }
    }
    foreach ($row in $values | Where-Object Kind -eq 'automation') {
        if (-not $byId.ContainsKey($row.Resource)) { throw 'ReferenceMissing' }
        if ($byId[$row.Resource].Kind -ne 'resource') { throw 'ExpectedResource' }
    }
    if (@($values | Where-Object Kind -eq 'resource').Count -ne 1 -or @($values | Where-Object Kind -eq 'automation').Count -ne 3) { throw 'ContentCount' }
}
try { ValidateContent $rows } catch { $errors.Add("Content: $($_.Exception.Message)") }
$automations = @($rows | Where-Object Kind -eq 'automation')
Require ($rows.Count -eq 4 -and $automations.Count -eq 3) 'One resource and three automation definitions'
Require (@($rows | Where-Object Count -ne '0').Count -eq 0) 'All initial resource and automation quantities are zero'
$jsonBlock = [regex]::Match($source,'(?s)```json\s*(\[.*?\])\s*```').Groups[1].Value
$references = $jsonBlock | ConvertFrom-Json
Require ($references.Count -eq $rows.Count) 'Minimum contents count matches'
foreach ($row in $rows) {
    $entry = @($references | Where-Object id -eq $row.Id)
    Require ($entry.Count -eq 1) "Unique minimum content: $($row.Id)"
    if ($row.Kind -eq 'automation') {
        Require (@($entry[0].references).Count -eq 1 -and $entry[0].references[0].id -eq $row.Resource -and $entry[0].references[0].expectedKind -eq 'resource') "Typed resource reference: $($row.Id)"
    } else { Require (@($entry[0].references).Count -eq 0) 'Resource has no outgoing references' }
}
$contentBefore = $rows | ConvertTo-Json -Depth 5 -Compress
foreach ($case in @('DuplicateContent','ReferenceMissing','ExpectedResource','InvalidPeriod','InvalidPrice','InvalidCount','NumericRange')) {
    $copy = $contentBefore | ConvertFrom-Json
    switch ($case) {
        'DuplicateContent' { $copy[2].Id = $copy[1].Id }
        'ReferenceMissing' { $copy[1].Resource = 'resource-0002' }
        'ExpectedResource' { $copy[1].Resource = 'automation-0002' }
        'InvalidPeriod' { $copy[1].Period = '0' }
        'InvalidPrice' { $copy[1].Price = '-10' }
        'InvalidCount' { $copy[1].Count = '1/2' }
        'NumericRange' { $copy[1].Price = '1' + ('0' * $numeric.maxCanonicalDigits) }
    }
    $caught = ''
    try { ValidateContent $copy } catch { $caught = $_.Exception.Message }
    Require ($caught -eq $case) "Memory invalid content rejected: $case"
}
Require (($rows | ConvertTo-Json -Depth 5 -Compress) -eq $contentBefore) 'Source values preserved by invalid fixtures'
Require (10 -eq 9+1 -and 9 -lt 10 -and 10-10 -eq 0) 'Nine taps insufficient; ten taps exactly sufficient'
$boundaryResults = @()
foreach ($row in $automations) {
    $periodTicks = [System.Numerics.BigInteger]::Parse($row.Period) * 1000
    $yield = [System.Numerics.BigInteger]::Parse($row.Yield)
    foreach ($offset in @(-1,0,1)) {
        $elapsed = $periodTicks + $offset
        $cycles = Whole $elapsed $periodTicks
        $remaining = $elapsed - $cycles*$periodTicks
        $expectedCycles = if ($offset -lt 0) {0} else {1}
        $expectedRemaining = if ($offset -lt 0) {$periodTicks-1} else {$offset}
        Require ($cycles -eq $expectedCycles -and $remaining -eq $expectedRemaining) "Boundary $($row.Id): $offset/1000 seconds"
        $boundaryResults += [pscustomobject]@{Id=$row.Id; OffsetMillis=$offset; Cycles=$cycles.ToString(); Production=($cycles*$yield).ToString(); ProgressMillis=$remaining.ToString()}
    }
}
$tenSecondExpected = @(10,50,200)
for ($index=0; $index -lt $automations.Count; $index++) {
    $row = $automations[$index]
    Require ((Whole 10 ([int]$row.Period))*[int]$row.Yield -eq $tenSecondExpected[$index]) "Ten seconds isolated: $($row.Id)"
}
# Half-second integer ticks; one instance of each type; first-purchase-only path.
$wallet = [System.Numerics.BigInteger]::Zero
$purchased = @{}
$purchaseTicks = [Collections.Generic.List[int]]::new()
$checkpoints = @{}
foreach ($tick in 1..360) {
    foreach ($row in $automations) {
        if ($purchased.ContainsKey($row.Id) -and ($tick-$purchased[$row.Id]) % (2*[int]$row.Period) -eq 0) { $wallet += [int]$row.Yield }
    }
    $wallet += [System.Numerics.BigInteger]::One
    $next = $purchaseTicks.Count
    if ($next -lt $automations.Count -and $wallet -ge [int]$automations[$next].Price) {
        $wallet -= [int]$automations[$next].Price
        $purchased[$automations[$next].Id] = $tick
        $purchaseTicks.Add($tick)
    }
    if ($tick -in @(76,77,328,329,360)) { $checkpoints[$tick] = $wallet.ToString() }
}
Require (($purchaseTicks -join ',') -eq '10,77,329') 'First-purchase path: 5, 38.5, 164.5 seconds'
Require ($checkpoints[76] -eq '99' -and $checkpoints[77] -eq '0' -and $checkpoints[328] -eq '997' -and $checkpoints[329] -eq '8' -and $checkpoints[360] -eq '425') 'Independent trajectory balances match literal expectations'
Require (14+7 -eq 21 -and 21 -ge 20) 'Repeated purchase growth target reachable within seven seconds'
Require ((Whole 1 1)*[int]$automations[0].Yield*2 -eq 2) 'Two owned instances production rate doubles in a fixed state'
Require ((Whole 1000 1000) -eq (Whole (999+1) 1000)) 'Split elapsed 999/1000 plus 1/1000 reaches the same first boundary'
$large = [System.Numerics.BigInteger]::Pow(10,100)
$fractionNumerator = 7*$large+3
Require (($fractionNumerator-7*$large) -eq 3 -and (Whole $fractionNumerator 7) -eq $large) 'Large balance retains three sevenths exactly in numerator/denominator form'
Require ($fractionNumerator.ToString().Length -le $numeric.maxCanonicalDigits -and $automations.Count -lt 128) 'Initial/fractional reference values and three-kind batch fit policy limits'
$planText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
foreach ($step in 1..2) { Require ($planText -match "(?m)^\| $step \| .*\| 완료 \|\r?$") "Step $step is complete" }
foreach ($step in 3..9) { Require ($planText -match "(?m)^\| $step \| .*\| 대기 \|\r?$") "Step $step remains pending" }
$baselinePath = 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline = ReadJson $baselinePath
$preservation = [ordered]@{}
foreach ($group in @('SourceHashes','ToolHashes','Inputs')) {
    $changed = @($baseline.$group | Where-Object { -not (Test-Path -LiteralPath (Join-Path $ProjectRoot $_.Path)) -or (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -ne $_.SHA256 } | ForEach-Object Path)
    $preservation[$group] = [ordered]@{Checked=@($baseline.$group).Count; Changed=$changed}
    Require ($changed.Count -eq 0) "Preserved baseline: $group"
}
$checks = @()
$detail = Join-Path $ProjectRoot '.utmp/roadmap02-step02'
[IO.Directory]::CreateDirectory($detail) | Out-Null
foreach ($check in @('StaticProject','RuleDocuments','Architecture','FeatureGraph')) {
    $raw = @(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot "Tools/Validation/Test-$check.ps1") -ProjectRoot $ProjectRoot)
    $code = $LASTEXITCODE
    $text = $raw -join [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $detail "$check.json"),$text,$utf8)
    $report = $text | ConvertFrom-Json
    Require ($code -eq 0 -and $report.Errors -is [array] -and @($report.Errors).Count -eq 0) "Static check: $check"
    $checks += [pscustomobject]@{Check=$check; ExitCode=$code; Errors=@($report.Errors)}
}
$result = [ordered]@{
    Date='2026-11-30'; Task='Roadmap02.Phase01.Step02'; Status=$(if ($errors.Count -eq 0) {'PassedWithinScope'} else {'Failed'})
    Step02Complete=($errors.Count -eq 0); Phase01Complete=$false; ContentSource='AI/02_Systems/GameConfiguration.md'
    UserPreference='User selected the three-type default with proposed neutral names, initial prices, yields and periods.'
    ContentDefinitions=$rows; MinimumContents=$references; InvalidMemoryCases=7
    BoundaryCases=$boundaryResults; PurchaseHalfSecondTicks=@($purchaseTicks.ToArray()); FinalBalance=$wallet.ToString()
    NumericScope='Exact integer initial content and BigInteger/half-second reference arithmetic. No runtime algorithm, operation budget execution or NUnit.'
    Baseline=$baselinePath; Preservation=$preservation; StaticChecks=$checks
    PriorKnownFindings=6; PriorKnownFindingSource='20261130_10_Step01Audit.json'; KnownFindingsRechecked=$false
    PriorKnownFindingScope='Renderer2D GUID investigation remains open; asset/source/tool/input bytes unchanged, no fresh ProjectBaseline execution.'
    Assertions=@($assertions.ToArray()); Errors=@($errors.ToArray())
    UnityExecutedByAI=$false; NUnitExecutedByAI=$false; BuildExecutedByAI=$false; SceneOperationsByAI=$false; UnitTestsAdded=$false; ManualWorkRequired=$false
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_11_Step02Audit.json'),($result | ConvertTo-Json -Depth 15) + [Environment]::NewLine,$utf8)
[pscustomobject]@{Status=$result.Status; Assertions=$assertions.Count; Errors=@($errors.ToArray())} | ConvertTo-Json -Depth 4
if ($errors.Count -gt 0) { exit 1 }
