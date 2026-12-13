param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'), [switch]$JsonReport)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SaveOfflineInput.Validation.ps1')

$project = Join-Path ([IO.Path]::GetFullPath($ProjectRoot)) 'AI/00_Project'
$savePath = Join-Path $project 'SAVE_POLICY.json'
$offlinePath = Join-Path $project 'OFFLINE_POLICY.json'
$savePolicy = [IO.File]::ReadAllText($savePath) | ConvertFrom-Json
$numericPolicy = [IO.File]::ReadAllText((Join-Path $project 'NUMERIC_POLICY.json')) | ConvertFrom-Json
$identifierPolicy = [IO.File]::ReadAllText((Join-Path $project 'IDENTIFIER_POLICY.json')) | ConvertFrom-Json
$profiles = $savePolicy.limits.documentProfiles
$policyBudget = $savePolicy.limits.diagnostics.policyDocument
$progressBudget = $savePolicy.limits.diagnostics.progressDocument
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('MorakMorak-SaveOfflineInput-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($scratch)
$fixture = Join-Path $scratch 'input.json'
$cases = [Collections.Generic.List[string]]::new()

function Read-Fixture([string]$Text, $Limits = $profiles.policy, [string]$Budget = $policyBudget) {
    [IO.File]::WriteAllBytes($fixture, $utf8.GetBytes($Text))
    Read-SaveOfflineJson $fixture $Limits $Budget
}

function Assert-Case([string]$Name, [bool]$Passed) {
    if (!$Passed) { throw "Failed fixture: $Name" }
    $cases.Add($Name)
}

function Assert-Rejected([string]$Name, [scriptblock]$Action, [string]$Code, [string]$Field,
        [string]$Limit = '', [string]$OffsetUnit = '', [int]$Offset = -1) {
    try { $null = & $Action }
    catch {
        $failure = $_.Exception
        while ($null -ne $failure -and !$failure.Data.Contains('Code')) {
            $failure = $failure.InnerException
        }
        if ($null -eq $failure -or $failure.Data['Code'] -cne $Code -or $failure.Data['Field'] -cne $Field -or
            ($Limit -and $failure.Data['Limit'] -cne $Limit) -or
            ($OffsetUnit -and ($failure.Data['OffsetUnit'] -cne $OffsetUnit -or $failure.Data['InputPath'] -cne $fixture)) -or
            ($Offset -ge 0 -and $failure.Data['Offset'] -ne $Offset)) {
            throw "Unexpected diagnostic for $Name ($($_.Exception.Message)): $($failure.Data | Out-String)"
        }
        $cases.Add($Name)
        return
    }
    throw "Accepted invalid fixture: $Name"
}

try {
    Assert-Rejected 'missing input' { Read-SaveOfflineJson $fixture $profiles.policy $policyBudget } 'InputReadFailed' '#'
    foreach ($path in @($savePath, $offlinePath)) {
        $document = (Read-SaveOfflineJson $path $profiles.policy $policyBudget).Value
        Assert-Case "policy document $([IO.Path]::GetFileName($path))" ($document -is [Collections.Generic.Dictionary[string,object]])
    }
    $value = (Read-Fixture '{"x":1,"X":1.0,"a":[null,[],[true],false,1e9999]}').Value
    Assert-Case 'ordinal keys and preserved token kinds' ($value['x'].Token -ceq '1' -and $value['X'].Token -ceq '1.0' -and
        $value['a'].Length -eq 5 -and $null -eq $value['a'][0] -and $value['a'][1].Length -eq 0 -and
        $value['a'][2] -is [array] -and $value['a'][2][0] -eq $true -and $value['a'][3] -eq $false -and
        $value['a'][4].Token -ceq '1e9999')
    Assert-Case 'scalar null' ($null -eq (Read-Fixture 'null').Value)
    Assert-Case 'empty root array' ((Read-Fixture '[]').Value -is [array])
    Assert-Case 'one root array item' ((Read-Fixture '[null]').Value.Length -eq 1)
    $smile = [char]::ConvertFromUtf32(0x1f600)
    Assert-Case 'raw and escaped surrogate pair' ((Read-Fixture ('["'+$smile+'","\ud83d\ude00"]')).Value[1] -ceq $smile)
    $bom = [string][char]0xfeff
    Assert-Case 'one BOM' ((Read-Fixture ($bom + '{}')).Value.Count -eq 0)
    Assert-Rejected 'two BOMs' { Read-Fixture ($bom+$bom+'{}') } 'InvalidJson' '#' '' 'utf16' 0
    Assert-Rejected 'BOM outside start' { Read-Fixture (' '+$bom+'{}') } 'InvalidJson' '#' '' 'utf16' 1
    Assert-Rejected 'duplicate ordinal key' { Read-Fixture '{"a":[{"x":0,"\u0078":1}]}' } 'DuplicateJsonKey' '#/a/0/x' '' 'utf16' 13
    Assert-Rejected 'path escaped' { Read-Fixture '{"a/b~":{"x":0,"x":1}}' } 'DuplicateJsonKey' '#/a~1b~0/x'
    foreach ($text in @('{"x":0,}', '[1,]', '{"x":/*x*/0}', '{}{}', '01', '1.', '1e+', 'NaN', '"\u000"', '"\ud800"', '"\udc00"',
            ('"\u0' + [char]0 + '00"'), ('"a' + [char]10 + '"'))) {
        $field = if ($text -eq '[1,]') { '#/1' } elseif ($text.StartsWith('{"x":/')) { '#/x' } else { '#' }
        Assert-Rejected "invalid JSON $($cases.Count)" { Read-Fixture $text } 'InvalidJson' $field
    }
    foreach ($prefix in @('', $bom)) {
        $validBytes = $utf8.GetBytes($prefix + '["' + $smile)
        foreach ($invalidBytes in @(@(0xc0,0xaf), @(0xe2,0x82), @(0xed,0xa0,0x80), @(0xf4,0x90,0x80,0x80), @(0xc2,0x20))) {
            [IO.File]::WriteAllBytes($fixture, [byte[]]($validBytes + $invalidBytes))
            Assert-Rejected "invalid UTF-8 $($cases.Count)" { Read-SaveOfflineJson $fixture $profiles.policy $policyBudget } 'InvalidEncoding' '#' '' 'byte' $validBytes.Length
        }
    }
    [IO.File]::WriteAllBytes($fixture, [byte[]]@(0xff, 0xfe, 0x7b, 0x0, 0x7d, 0x0))
    Assert-Rejected 'UTF-16 BOM' { Read-SaveOfflineJson $fixture $profiles.policy $policyBudget } 'InvalidEncoding' '#' '' 'byte' 0

    # Independent bounds isolate each dimension. With the production limits,
    # valid UTF-8 cannot exceed the equal-sized UTF-16 bound first.
    $boundaries = @(
        @{ Name='maxUtf8Bytes'; Max=5; Below=($bom+'0'); Pass=($bom+'[]'); Fail=($bom+' []'); Field='#'; Unit='byte' }
        @{ Name='maxDecodedUtf16Units'; Max=4; Below=($bom+'[] '); Pass=($bom+'[]  '); Fail=($bom+'[]   '); Field='#'; Unit='utf16' }
        @{ Name='maxContainerDepth'; Max=2; Below='{"a":0}'; Pass='{"a":[0]}'; Fail='{"a":[[]]}'; Field='#/a/0'; Unit='utf16' }
        @{ Name='maxValueNodes'; Max=4; Below='{"a":[0]}'; Pass='{"a":[0,null]}'; Fail='{"a":[0,null,0]}'; Field='#/a/2'; Unit='utf16' }
        @{ Name='maxMembersPerObject'; Max=2; Below='[{"a":0},{}]'; Pass='[{"a":0,"b":0},{}]'; Fail='[{"a":0,"b":0,"c":0}]'; Field='#/0'; Unit='utf16' }
        @{ Name='maxItemsPerArray'; Max=2; Below='[null]'; Pass='[null,[]]'; Fail='[null,[],0]'; Field='#/2'; Unit='utf16' }
        @{ Name='maxPropertyNameUtf16Units'; Max=2; Below='{"a":0}'; Pass='{"\ud83d\ude00":0}'; Fail='{"\ud83d\ude00a":0}'; Field='#'; Unit='utf16' }
        @{ Name='maxStringUtf16Units'; Max=2; Below='["a"]'; Pass='["\ud83d\ude00"]'; Fail='["\ud83d\ude00a"]'; Field='#/0'; Unit='utf16' }
    )
    foreach ($budget in @($policyBudget, $progressBudget)) {
        foreach ($boundary in $boundaries) {
            $limits = @{}
            foreach ($property in $profiles.progress.PSObject.Properties) {
                $limits[$property.Name] = $property.Value
            }
            $limits[$boundary.Name] = $boundary.Max
            $null = Read-Fixture $boundary.Below $limits $budget
            Assert-Case "$budget $($boundary.Name) one below" $true
            $null = Read-Fixture $boundary.Pass $limits $budget
            Assert-Case "$budget $($boundary.Name) inclusive" $true
            Assert-Rejected "$budget $($boundary.Name) exceeded" { Read-Fixture $boundary.Fail $limits $budget } $budget $boundary.Field $boundary.Name $boundary.Unit
        }
    }

    $rationalField = '#/earned'
    $rational = (Read-Fixture '{"numericSchema":1,"numerator":"2","denominator":"3"}').Value
    $restored = Read-SaveOfflineRational $rational $numericPolicy $rationalField
    Assert-Case 'exact 2/3' ($restored.Numerator -eq 2 -and $restored.Denominator -eq 3)
    $rational['numerator'] = '0'
    Assert-Rejected 'zero must be 0/1' { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'NonCanonical' $rationalField
    $rational['denominator'] = '1'
    Assert-Case 'zero 0/1' ((Read-SaveOfflineRational $rational $numericPolicy $rationalField).Numerator.IsZero)
    $rational['denominator'] = '0'
    Assert-Rejected 'positive denominator' { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'NonCanonical' '#/earned/denominator'
    $rational['numerator'] = '4'
    $rational['denominator'] = '6'
    Assert-Rejected 'reject un-reduced 4/6' { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'NonCanonical' $rationalField
    foreach ($schema in @('1.0', '1e0', '"1"', '2')) {
        $rational['numericSchema'] = (Read-Fixture $schema).Value
        Assert-Rejected "noncanonical schema $schema" { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'UnsupportedNumericSchema' '#/earned/numericSchema'
    }
    $rational.Add('Keys', 'shadow')
    Assert-Rejected 'unknown exact field' { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'UnknownField' '#/earned/Keys'
    $similarField = 'denominator'+[char]0
    $similar = (Read-Fixture '{"numericSchema":1,"numerator":"2","denominator":"3","denominator\u0000":"4"}').Value
    Assert-Rejected 'ordinal unknown exact field' { Read-SaveOfflineRational $similar $numericPolicy $rationalField } 'UnknownField' "#/earned/$similarField"
    $null = $rational.Remove('numerator')
    $rational.Add('Numerator', '4')
    Assert-Rejected 'ordinal exact field' { Read-SaveOfflineRational $rational $numericPolicy $rationalField } 'MissingField' '#/earned/numerator'
    foreach ($count in @(('1'+[char]10), ('1'+[char]0), ' 1', '+1', '-1', '01', '1e0', '1/1', (Read-Fixture '1').Value)) {
        Assert-Rejected "noncanonical count $($cases.Count)" { Read-SaveOfflineCount $count $numericPolicy '#/count' } 'InvalidCount' '#/count'
    }
    Assert-Rejected 'positive count' { Read-SaveOfflineCount '0' $numericPolicy '#/count' -Positive } 'InvalidCount' '#/count'
    $digits = '9' * $numericPolicy.maxCanonicalDigits
    Assert-Case 'maximum decimal digits' ((Read-SaveOfflineCount $digits $numericPolicy '#/count').ToString() -ceq $digits)
    Assert-Rejected 'decimal digit overrun' { Read-SaveOfflineCount ($digits+'9') $numericPolicy '#/count' } 'NumericLimitExceeded' '#/count'
    $id = Assert-ConfigurationId 'automation-0001' 'content' '#/id' $identifierPolicy
    Assert-Case 'reuse identifier category' ($id.contentKind -ceq 'automation')
    foreach ($badId in @(('automation-0001'+[char]10), 'Automation-0001', 'automation-0000', 'feature-0001')) {
        Assert-Rejected "identifier $($cases.Count)" { Assert-ConfigurationId $badId 'content' '#/id' $identifierPolicy } 'InvalidIdentifier' '#/id'
    }
}
finally {
    [IO.File]::Delete($fixture)
    [IO.Directory]::Delete($scratch)
}

if ($JsonReport) {
    [pscustomobject]@{Cases=$cases.Count; Errors=@()} | ConvertTo-Json -Depth 3
} else {
    Write-Output "Save/offline input boundary: $($cases.Count) cases passed."
}
