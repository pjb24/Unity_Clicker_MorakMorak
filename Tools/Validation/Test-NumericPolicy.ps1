param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [switch]$LibraryOnly
)

# Executable reference model and contract cases, NOT product code or Unity tests.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Numerics
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$policy = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/NUMERIC_POLICY.json')) | ConvertFrom-Json
$fixture = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Fixtures/NumericPolicyCases.json')) | ConvertFrom-Json
$culture = [Globalization.CultureInfo]::InvariantCulture
$digits = [int]$policy.maxCanonicalDigits
$temporaryDigits = [int]$policy.maxIntermediateDigits
$script:operationCount = 0

function Use-Operation {
    $script:operationCount++
    if ($script:operationCount -gt $policy.maxPrimitiveOperations) { throw 'OperationBudgetExceeded' }
}
function Get-DigitCount([System.Numerics.BigInteger]$Value) {
    [System.Numerics.BigInteger]::Abs($Value).ToString($culture).Length
}
function Test-Temporary([System.Numerics.BigInteger]$Value) {
    if ((Get-DigitCount $Value) -gt $temporaryDigits) { throw 'NumericLimitExceeded' }
}
function New-Rational([System.Numerics.BigInteger]$N, [System.Numerics.BigInteger]$D) {
    if ($D.IsZero) { throw 'ZeroDenominator' }
    if ($D.Sign -lt 0) { throw 'InvalidSign' }
    Test-Temporary $N
    Test-Temporary $D
    if ($N.IsZero) { return [PSCustomObject]@{ N = [System.Numerics.BigInteger]0; D = [System.Numerics.BigInteger]1 } }
    $gcd = [System.Numerics.BigInteger]::GreatestCommonDivisor([System.Numerics.BigInteger]::Abs($N), $D)
    $N = [System.Numerics.BigInteger]::Divide($N, $gcd)
    $D = [System.Numerics.BigInteger]::Divide($D, $gcd)
    if ((Get-DigitCount $N) -gt $digits -or (Get-DigitCount $D) -gt $digits) { throw 'NumericLimitExceeded' }
    [PSCustomObject]@{ N = $N; D = $D }
}
function Read-Rational([string]$Text) {
    Use-Operation
    if ($Text.Length -gt $policy.maxInputCharacters) { throw 'NumericLimitExceeded' }
    $fraction = [regex]::Match($Text, '\A([+-]?[0-9]+)/([+-]?[0-9]+)\z')
    if ($fraction.Success) {
        $nText = $fraction.Groups[1].Value
        $dText = $fraction.Groups[2].Value
        if ($nText.TrimStart('+','-').Length -gt $digits -or $dText.TrimStart('+','-').Length -gt $digits) { throw 'NumericLimitExceeded' }
        $n = [System.Numerics.BigInteger]::Parse($nText, $culture)
        $d = [System.Numerics.BigInteger]::Parse($dText, $culture)
    } else {
        $decimal = [regex]::Match($Text, '\A([+-]?)([0-9]+)(?:\.([0-9]+))?(?:[eE]([+-]?[0-9]+))?\z')
        if (-not $decimal.Success) { throw 'InvalidSyntax' }
        $coefficient = $decimal.Groups[2].Value + $decimal.Groups[3].Value
        if ($coefficient.Length -gt $digits) { throw 'NumericLimitExceeded' }
        $exponent = 0
        if ($decimal.Groups[4].Success) {
            if (-not [int]::TryParse($decimal.Groups[4].Value, [ref]$exponent) -or
                [Math]::Abs([long]$exponent) -gt $policy.maxScientificExponent) { throw 'NumericLimitExceeded' }
        }
        $power = $exponent - $decimal.Groups[3].Length
        $n = [System.Numerics.BigInteger]::Parse($decimal.Groups[1].Value + $coefficient, $culture)
        $d = [System.Numerics.BigInteger]1
        if ($n.IsZero) { return New-Rational $n $d }
        if ($power -ge 0) {
            if ((Get-DigitCount $n) + $power -gt $temporaryDigits) { throw 'NumericLimitExceeded' }
            $n *= [System.Numerics.BigInteger]::Pow([System.Numerics.BigInteger]10, $power)
        } else {
            if ((-$power) + 1 -gt $temporaryDigits) { throw 'NumericLimitExceeded' }
            $d = [System.Numerics.BigInteger]::Pow([System.Numerics.BigInteger]10, -$power)
        }
    }
    if ($n.Sign -lt 0) { throw 'InvalidSign' }
    New-Rational $n $d
}
function Add-Rational($A, $B) {
    Use-Operation
    New-Rational ($A.N * $B.D + $B.N * $A.D) ($A.D * $B.D)
}
function Compare-Rational($A, $B) {
    Use-Operation
    [System.Numerics.BigInteger]::Compare(($A.N * $B.D), ($B.N * $A.D))
}
function Subtract-Rational($A, $B) {
    Use-Operation
    $n = $A.N * $B.D - $B.N * $A.D
    if ($n.Sign -lt 0) { throw 'NegativeResult' }
    New-Rational $n ($A.D * $B.D)
}
function Multiply-Rational($A, $B) {
    Use-Operation
    New-Rational ($A.N * $B.N) ($A.D * $B.D)
}
function Divide-Rational($A, $B) {
    Use-Operation
    if ($B.N.IsZero) { throw 'DivideByZero' }
    New-Rational ($A.N * $B.D) ($A.D * $B.N)
}
function Power-Rational($A, $Exponent) {
    Use-Operation
    $exponentText = [string]$Exponent
    if ($exponentText -notmatch '\A[0-9]+\z' -or $exponentText.Length -gt 10) { throw 'InvalidCount' }
    $remaining = [long]::Parse($exponentText, $culture)
    if ($remaining -gt $policy.maxPowerExponent) { throw 'InvalidCount' }
    $result = New-Rational 1 1
    $factor = $A
    while ($remaining -gt 0) {
        if (($remaining % 2) -ne 0) { $result = Multiply-Rational $result $factor }
        $remaining = [long][Math]::Floor($remaining / 2)
        if ($remaining -gt 0) { $factor = Multiply-Rational $factor $factor }
    }
    $result
}
function Get-Canonical($Value) { $Value.N.ToString($culture) + '/' + $Value.D.ToString($culture) }
function Write-Saved($Value) {
    Use-Operation
    [ordered]@{ numericSchema = 1; numerator = $Value.N.ToString($culture); denominator = $Value.D.ToString($culture) } | ConvertTo-Json -Compress
}
function Read-Saved($Value) {
    Use-Operation
    if (($Value.numericSchema -isnot [int] -and $Value.numericSchema -isnot [long]) -or
        $Value.numericSchema -ne $policy.numericSchema) { throw 'UnsupportedNumericSchema' }
    if ($Value.numerator -isnot [string] -or $Value.denominator -isnot [string] -or
        $Value.numerator -notmatch '\A(?:0|[1-9][0-9]*)\z' -or
        $Value.denominator -notmatch '\A[1-9][0-9]*\z') { throw 'NonCanonical' }
    if ($Value.numerator.Length -gt $digits -or $Value.denominator.Length -gt $digits) { throw 'NumericLimitExceeded' }
    $n = [System.Numerics.BigInteger]::Parse($Value.numerator, $culture)
    $d = [System.Numerics.BigInteger]::Parse($Value.denominator, $culture)
    $result = New-Rational $n $d
    if ($result.N -ne $n -or $result.D -ne $d) { throw 'NonCanonical' }
    $result
}
function Get-Suffix([int]$Group) {
    if ($Group -le 3) { return @('','K','M','B')[$Group] }
    $index = $Group - 3
    $suffix = ''
    while ($index -gt 0) {
        $index--
        $suffix = [char](97 + ($index % 26)) + $suffix
        $index = [int][Math]::Floor($index / 26)
    }
    $suffix
}
function Format-Rational($Value) {
    Use-Operation
    if ($Value.N.IsZero) { return '0' }
    if (($Value.N * [System.Numerics.BigInteger]100) -lt $Value.D) { return '<.01' }
    $integer = [System.Numerics.BigInteger]::Divide($Value.N, $Value.D)
    $group = if ($integer.IsZero) { 0 } else { [int][Math]::Floor(($integer.ToString($culture).Length - 1) / 3) }
    $divisor = $Value.D * [System.Numerics.BigInteger]::Pow([System.Numerics.BigInteger]10, (3 * $group))
    $whole = [System.Numerics.BigInteger]::Divide($Value.N, $divisor)
    $places = if ($whole -lt 10) { 2 } elseif ($whole -lt 100) { 1 } else { 0 }
    $scaled = [System.Numerics.BigInteger]::Divide(($Value.N * [System.Numerics.BigInteger]::Pow([System.Numerics.BigInteger]10,$places)), $divisor)
    $number = $scaled.ToString($culture).PadLeft($places + 1, '0')
    if ($places -gt 0) { $number = $number.Insert($number.Length - $places, '.').TrimEnd('0').TrimEnd('.') }
    if ($number.Length -gt $policy.display.maxCharacters) { throw 'ReferenceFormatOverflow' }
    $suffix = Get-Suffix $group
    if ($suffix.Length -gt 0) { return $number + ' ' + $suffix }
    $number
}

$failures = [Collections.Generic.List[string]]::new()
if ($policy.representation -ne 'ReducedBigIntegerRational' -or $policy.discardSmallProduction -ne $false -or
    $policy.arithmeticTolerance -ne '0' -or $policy.maxIntermediateDigits -ne (2 * $digits + 1) -or
    $policy.maxInputCharacters -ne (2 * $digits + 2) -or $policy.implementationStatus -notin @('design-only','code-written-awaiting-unity-tests','policy-tests-verified') -or
    $policy.display.rounding -ne 'Truncate' -or $policy.display.maxCharacters -ne 4 -or
    $policy.display.maxDecimalPlaces -ne 2 -or $policy.display.positiveBelowPointZeroOne -ne '<.01') {
    throw 'Invalid numeric policy contract'
}
if ($LibraryOnly) { return }
$timer = [Diagnostics.Stopwatch]::StartNew()
$passed = 0
$errorCases = 0
$operandPreservationChecks = 0
foreach ($case in $fixture.cases) {
    $script:operationCount = 0
    $actual = $null
    $actualError = $null
    $a = $null
    $b = $null
    $beforeA = $null
    $beforeB = $null
    try {
        $a = if ($null -ne $case.a) { Read-Rational $case.a } else { $null }
        $b = if ($null -ne $case.b) { Read-Rational $case.b } else { $null }
        if ($null -ne $a) { $beforeA = Get-Canonical $a }
        if ($null -ne $b) { $beforeB = Get-Canonical $b }
        switch ($case.op) {
            'Parse' { $actual = Get-Canonical $a }
            'Add' { $actual = Get-Canonical (Add-Rational $a $b) }
            'Subtract' { $actual = Get-Canonical (Subtract-Rational $a $b) }
            'Spend' { $actual = Get-Canonical (Subtract-Rational $a $b) }
            'Multiply' { $actual = Get-Canonical (Multiply-Rational $a $b) }
            'Divide' { $actual = Get-Canonical (Divide-Rational $a $b) }
            'Power' { $actual = Get-Canonical (Power-Rational $a $case.exponent) }
            'Compare' { $actual = [string](Compare-Rational $a $b) }
            'Sum' {
                $sum = New-Rational 0 1
                foreach ($term in $case.values) { $sum = Add-Rational $sum (Read-Rational $term) }
                $actual = Get-Canonical $sum
            }
            'Count' { if ($a.D -ne 1) { throw 'InvalidCount' }; $actual = Get-Canonical $a }
            'Probability' { if ($a.N -gt $a.D) { throw 'InvalidProbability' }; $actual = Get-Canonical $a }
            'Budget' { for ($i = 0; $i -lt $case.repeat; $i++) { $null = Compare-Rational $a $a }; $actual = 'ok' }
            'Serialize' { $actual = Write-Saved $a }
            'Restore' { $actual = Get-Canonical (Read-Saved $case.saved) }
            'RoundTrip' { $actual = Get-Canonical (Read-Saved ((Write-Saved $a) | ConvertFrom-Json)) }
            'Format' { $actual = Format-Rational $a }
            default { throw 'Unknown reference case operation' }
        }
    } catch { $actualError = $_.Exception.Message }
    if ($null -ne $beforeA) {
        $operandPreservationChecks++
        if ((Get-Canonical $a) -cne $beforeA) { $failures.Add("$($case.id): left operand mutated") }
    }
    if ($null -ne $beforeB) {
        $operandPreservationChecks++
        if ((Get-Canonical $b) -cne $beforeB) { $failures.Add("$($case.id): right operand mutated") }
    }
    if ($null -ne $case.error) {
        $errorCases++
        if ($actualError -eq $case.error) { $passed++ }
        else { $failures.Add("$($case.id): expected error $($case.error), got $actualError / $actual") }
    } elseif ($null -eq $actualError -and $actual -ceq $case.expected) { $passed++ }
    else { $failures.Add("$($case.id): wrong value or error $actualError") }
}
$timer.Stop()
[PSCustomObject]@{
    PolicySchema = $policy.numericSchema
    Representation = $policy.representation
    Cases = @($fixture.cases).Count
    Passed = $passed
    ExpectedErrorCases = $errorCases
    Failed = $failures.Count
    OperandPreservationChecks = $operandPreservationChecks
    Failures = @($failures.ToArray())
    Errors = @($failures.ToArray())
    HostElapsedMilliseconds = $timer.ElapsedMilliseconds
    Runtime = [Environment]::Version.ToString()
    Scope = 'Host .NET/PowerShell reference model, not product Unit Test, Unity/IL2CPP, or Android performance.'
} | ConvertTo-Json -Depth 5
if ($failures.Count -gt 0) { exit 1 }
