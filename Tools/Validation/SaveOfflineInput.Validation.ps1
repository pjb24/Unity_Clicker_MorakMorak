# Shared host input boundary. Callers supply an already trusted document limit profile.
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
if (-not ('MorakMorak.HostValidation.SaveOfflineJson' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'SaveOfflineJson.cs') -ErrorAction Stop
}
Add-Type -AssemblyName System.Numerics -ErrorAction Stop

function Read-SaveOfflineJson($Path, $Limits, [string]$BudgetCode, [switch]$MeasureSource) {
    $bounds = [Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)
    foreach ($name in @('maxUtf8Bytes', 'maxDecodedUtf16Units', 'maxContainerDepth', 'maxValueNodes',
            'maxMembersPerObject', 'maxItemsPerArray', 'maxPropertyNameUtf16Units', 'maxStringUtf16Units')) {
        $value = $Limits.$name
        if (($value -isnot [int] -and $value -isnot [long]) -or $value -lt 1 -or $value -ge [int]::MaxValue) {
            throw [ArgumentException]::new("Invalid trusted limit: $name")
        }
        $bounds.Add($name, [int]$value)
    }

    # Box the root so PowerShell preserves null, empty arrays and one-element arrays.
    [string]$sourceVersion = ''
    [int]$byteCount = 0
    $value = [MorakMorak.HostValidation.SaveOfflineJson]::Read(
        [IO.Path]::GetFullPath($Path), $bounds, $BudgetCode, $MeasureSource.IsPresent, [ref]$sourceVersion, [ref]$byteCount)
    [pscustomobject]@{ Value=$value; SourceVersion=$sourceVersion; ByteCount=$byteCount }
}

function Stop-SaveOfflineInput([string]$Code, [string]$Field, [string]$Limit) {
    $failure = [InvalidOperationException]::new($Code)
    $failure.Data['Code'] = $Code
    $failure.Data['Field'] = $Field
    if ($Limit) { $failure.Data['Limit'] = $Limit }
    throw $failure
}

function Read-SaveOfflineDecimal($Value, [int]$MaxDigits, [string]$Field, [string]$InvalidCode, [switch]$Positive) {
    if ($Value -isnot [string] -or $Value -cnotmatch '\A(?:0|[1-9][0-9]*)\z' -or ($Positive -and $Value -ceq '0')) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    if ($Value.Length -gt $MaxDigits) {
        Stop-SaveOfflineInput 'NumericLimitExceeded' $Field
    }
    [Numerics.BigInteger]::Parse($Value, [Globalization.CultureInfo]::InvariantCulture)
}

function Read-SaveOfflineCount($Value, $NumericPolicy, [string]$Field, [switch]$Positive) {
    Read-SaveOfflineDecimal $Value $NumericPolicy.maxCanonicalDigits $Field 'InvalidCount' -Positive:$Positive
}

function Read-SaveOfflineRational($Value, $NumericPolicy, [string]$Field) {
    if ($Value -isnot [Collections.Generic.Dictionary[string,object]]) {
        Stop-SaveOfflineInput 'InvalidShape' $Field
    }
    [string[]]$fields = @('numericSchema', 'numerator', 'denominator')
    foreach ($name in $fields) {
        if (-not $Value.ContainsKey($name)) {
            Stop-SaveOfflineInput 'MissingField' "$Field/$name"
        }
    }
    foreach ($name in $Value.psbase.Keys) {
        if ([Array]::IndexOf($fields, $name) -lt 0) {
            $segment = $name.Replace('~', '~0').Replace('/', '~1')
            Stop-SaveOfflineInput 'UnknownField' "$Field/$segment"
        }
    }
    $schema = $Value['numericSchema']
    $expected = $NumericPolicy.numericSchema.ToString([Globalization.CultureInfo]::InvariantCulture)
    if ($schema -isnot [MorakMorak.HostValidation.SaveOfflineJsonNumber] -or $schema.Token -cne $expected) {
        Stop-SaveOfflineInput 'UnsupportedNumericSchema' "$Field/numericSchema"
    }
    $numerator = Read-SaveOfflineDecimal $Value['numerator'] $NumericPolicy.maxCanonicalDigits "$Field/numerator" 'NonCanonical'
    $denominator = Read-SaveOfflineDecimal $Value['denominator'] $NumericPolicy.maxCanonicalDigits "$Field/denominator" 'NonCanonical' -Positive
    if ([Numerics.BigInteger]::GreatestCommonDivisor($numerator, $denominator) -ne [Numerics.BigInteger]::One) {
        Stop-SaveOfflineInput 'NonCanonical' $Field
    }
    [pscustomobject]@{ Numerator = $numerator; Denominator = $denominator }
}
