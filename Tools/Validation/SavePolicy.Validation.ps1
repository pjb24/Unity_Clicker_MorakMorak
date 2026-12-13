. (Join-Path $PSScriptRoot 'SaveOfflineInput.Validation.ps1')

# Fixed bootstrap limits from SAVE_POLICY.md. Reading a profile never grants
# the profile under inspection authority to raise these limits.
$saveDocumentLimits = @{
    policy = @{ maxUtf8Bytes=262144; maxDecodedUtf16Units=262144; maxContainerDepth=16; maxValueNodes=32768
        maxMembersPerObject=128; maxItemsPerArray=1024; maxPropertyNameUtf16Units=128; maxStringUtf16Units=16384 }
    progress = @{ maxUtf8Bytes=33554432; maxDecodedUtf16Units=33554432; maxContainerDepth=24; maxValueNodes=524288
        maxMembersPerObject=64; maxItemsPerArray=4096; maxPropertyNameUtf16Units=128; maxStringUtf16Units=1048576 }
}

function Get-SaveField([string]$Parent, [string]$Name) {
    $Parent + '/' + $Name.Replace('~','~0').Replace('/','~1')
}

function Assert-SaveObject($Value, [string]$Field, [string]$InvalidCode = 'InvalidShape') {
    if ($Value -isnot [Collections.Generic.Dictionary[string,object]]) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
}

function Assert-SaveFields($Value, [string[]]$Required, [string[]]$Optional, [string]$Field,
        [string]$MissingCode = 'MissingField') {
    foreach ($name in $Required) {
        if (!$Value.ContainsKey($name)) {
            $path = Get-SaveField $Field $name
            $code = if ($path -ceq '#/payload/provenance') { 'CompatibilityReviewRequired' } else { $MissingCode }
            Stop-SaveOfflineInput $code $path
        }
    }
    [string[]]$allowed = @($Required) + @($Optional)
    foreach ($name in $Value.psbase.Keys) {
        if ([Array]::IndexOf($allowed, $name) -lt 0) {
            Stop-SaveOfflineInput 'UnknownField' (Get-SaveField $Field $name)
        }
    }
}

function Test-SaveOrdinal($Left, $Right) {
    [string]::Equals($Left, $Right, [StringComparison]::Ordinal)
}

function Read-SaveVersion($Value, [string]$Field, [string]$InvalidCode = 'InvalidVersion') {
    $version = 0
    if ($Value -isnot [MorakMorak.HostValidation.SaveOfflineJsonNumber] -or
        $Value.Token -cnotmatch '\A[1-9][0-9]*\z' -or
        ![int]::TryParse($Value.Token, [Globalization.NumberStyles]::None, [Globalization.CultureInfo]::InvariantCulture, [ref]$version)) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    $version
}

# Require the same supported format even when an isolated candidate profile is provided.
# The comparison works on ordinal keys and raw numbers, independent of object property order.
function Assert-SaveProfileContract($Value, $Expected, [string]$Field, [switch]$ShapeOnly) {
    if ($Expected -is [Collections.Generic.Dictionary[string,object]]) {
        Assert-SaveObject $Value $Field
        Assert-SaveFields $Value @($Expected.psbase.Keys) @() $Field
        foreach ($name in $Expected.psbase.Keys) {
            Assert-SaveProfileContract $Value[$name] $Expected[$name] (Get-SaveField $Field $name) -ShapeOnly:$ShapeOnly
        }
        return
    }
    if ($Expected -is [array]) {
        if ($Value -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' $Field }
        if (!$ShapeOnly -and $Value.Length -ne $Expected.Length) { Stop-SaveOfflineInput 'InvalidSavePolicy' $Field }
        for ($i = 0; $i -lt $Value.Length; $i++) {
            # Variable rule-list size is handled with the rule-row schema.
            $example = if ($ShapeOnly) { 0 } else { $i }
            Assert-SaveProfileContract $Value[$i] $Expected[$example] "$Field/$i" -ShapeOnly:$ShapeOnly
        }
        return
    }
    if ($Expected -is [MorakMorak.HostValidation.SaveOfflineJsonNumber]) {
        if ($ShapeOnly) { $null = Read-SaveVersion $Value $Field; return }
        if ($Value -is [MorakMorak.HostValidation.SaveOfflineJsonNumber] -and (Test-SaveOrdinal $Value.Token $Expected.Token)) { return }
    } elseif ($Expected -is [bool]) {
        if ($Value -is [bool] -and ($ShapeOnly -or $Value -eq $Expected)) { return }
    } elseif ($Expected -is [string]) {
        if ($Value -is [string] -and (($ShapeOnly -and ![string]::IsNullOrWhiteSpace($Value)) -or
            (!$ShapeOnly -and (Test-SaveOrdinal $Value $Expected)))) { return }
    } elseif ($null -eq $Expected -and $null -eq $Value) {
        return
    }
    Stop-SaveOfflineInput 'InvalidSavePolicy' $Field
}

function Assert-SaveSchemaReferences($Descriptor, $Schema, [string]$Field, $Active, $Checked) {
    if ($Descriptor -is [string]) {
        if (!$Schema.ContainsKey($Descriptor) -or $Active.Contains($Descriptor)) {
            Stop-SaveOfflineInput 'InvalidSavePolicy' $Field
        }
        if ($Checked.Add($Descriptor)) {
            $null = $Active.Add($Descriptor)
            Assert-SaveSchemaReferences $Schema[$Descriptor] $Schema $Field $Active $Checked
            $null = $Active.Remove($Descriptor)
        }
        return
    }
    Assert-SaveObject $Descriptor $Field 'InvalidSavePolicy'
    if ($Descriptor.ContainsKey('type')) {
        Assert-SaveSchemaReferences $Descriptor['type'] $Schema "$Field/type" $Active $Checked
        return
    }
    switch -CaseSensitive ($Descriptor['kind']) {
        'object' {
            if ($Descriptor['additionalProperties'] -isnot [bool] -or $Descriptor['additionalProperties']) {
                Stop-SaveOfflineInput 'InvalidSavePolicy' "$Field/additionalProperties"
            }
            foreach ($section in @('required','optional')) {
                $fields = $Descriptor[$section]
                Assert-SaveObject $fields "$Field/$section" 'InvalidSavePolicy'
                foreach ($name in $fields.psbase.Keys) {
                    if ($section -ceq 'optional' -and $Descriptor['required'].ContainsKey($name)) {
                        Stop-SaveOfflineInput 'InvalidSavePolicy' (Get-SaveField "$Field/$section" $name)
                    }
                    Assert-SaveSchemaReferences $fields[$name] $Schema (Get-SaveField "$Field/$section" $name) $Active $Checked
                }
            }
        }
        'array' { Assert-SaveSchemaReferences $Descriptor['items'] $Schema "$Field/items" $Active $Checked }
        'refinement' { Assert-SaveSchemaReferences $Descriptor['base'] $Schema "$Field/base" $Active $Checked }
        { $_ -cin @('integer','boolean','string') } { }
        default { Stop-SaveOfflineInput 'InvalidSavePolicy' "$Field/kind" }
    }
}

function Get-SaveProfileSchema($Profile, $Baseline, $Numeric, $Time, $Identifier) {
    Assert-SaveObject $Profile '#'
    $sections = @('profileSchema','profileKind','scope','references','encoding','versions','requestPolicy',
        'progressRoot','types','objects','validationRules','limits','historyRetention')
    Assert-SaveFields $Profile $sections @() '#'
    if ((Read-SaveVersion $Profile['profileSchema'] '#/profileSchema') -ne 1) {
        Stop-SaveOfflineInput 'UnsupportedSavePolicySchema' '#/profileSchema'
    }
    if ($Profile['scope'] -isnot [string] -or [string]::IsNullOrWhiteSpace($Profile['scope'])) {
        Stop-SaveOfflineInput 'InvalidSavePolicy' '#/scope'
    }
    $rootConstants = @{profileKind='SavePolicy'; progressRoot='Envelope'}
    foreach ($name in $rootConstants.Keys) {
        if ($Profile[$name] -isnot [string] -or !(Test-SaveOrdinal $Profile[$name] $rootConstants[$name])) {
            Stop-SaveOfflineInput 'InvalidSavePolicy' "#/$name"
        }
    }
    foreach ($name in @('references','encoding','versions','types','objects')) {
        Assert-SaveObject $Profile[$name] "#/$name"
        Assert-SaveProfileContract $Profile[$name] $Baseline[$name] "#/$name"
    }
    foreach ($name in @('requestPolicy','validationRules','limits','historyRetention')) {
        Assert-SaveProfileContract $Profile[$name] $Baseline[$name] "#/$name" -ShapeOnly
    }
    $encoding = @{
        patternMatch='FullString'; charset='UTF-8'; emitBom=$false; allowLeadingUtf8Bom=$true; comparison='Ordinal'
        allowComments=$false; allowTrailingCommas=$false; allowDuplicateProperties=$false; allowUnknownProperties=$false
        applyDefaults=$false; objectPropertyOrder='Irrelevant'; failureBehavior='Preserve original and withhold application'
    }
    Assert-SaveFields $Profile['encoding'] @($encoding.Keys) @() '#/encoding'
    foreach ($name in $encoding.Keys) {
        Assert-SaveProfileContract $Profile['encoding'][$name] $encoding[$name] "#/encoding/$name"
    }
    $autoSaveField = '#/requestPolicy/automaticForegroundIntervalSeconds'
    $autoSave = Read-SaveOfflineRational $Profile['requestPolicy']['automaticForegroundIntervalSeconds'] $Numeric $autoSaveField
    if ($autoSave.Numerator.IsZero) { Stop-SaveOfflineInput 'NonCanonical' "$autoSaveField/numerator" }
    $refs = @{
        numeric = @('NUMERIC_POLICY.json', $Numeric.numericSchema)
        time = @('TIME_POLICY.json', $Time.timeSchema)
        identifier = @('IDENTIFIER_POLICY.json', $Identifier.identifierPolicySchema)
    }
    foreach ($name in $refs.Keys) {
        $reference = $Profile['references'][$name]
        Assert-SaveObject $reference "#/references/$name"
        Assert-SaveFields $reference @('document','schema') @() "#/references/$name"
        if ($reference['document'] -isnot [string] -or !(Test-SaveOrdinal $reference['document'] $refs[$name][0]) -or
            (Read-SaveVersion $reference['schema'] "#/references/$name/schema") -ne $refs[$name][1]) {
            Stop-SaveOfflineInput 'InvalidSavePolicy' "#/references/$name"
        }
    }
    $offlineRef = $Profile['references']['offline']
    Assert-SaveObject $offlineRef '#/references/offline'
    Assert-SaveFields $offlineRef @('policySource','profilePath','schema') @() '#/references/offline'
    Assert-SaveProfileContract $offlineRef['policySource'] '../03_Features/OfflineProduction.md' '#/references/offline/policySource'
    Assert-SaveProfileContract $offlineRef['profilePath'] 'OFFLINE_POLICY.json' '#/references/offline/profilePath'
    if ((Read-SaveVersion $offlineRef['schema'] '#/references/offline/schema') -ne 1) {
        Stop-SaveOfflineInput 'InvalidSavePolicy' '#/references/offline/schema'
    }
    $versions = @{
        saveSchema=$Identifier.saveSchema; numericSchema=$Numeric.numericSchema; timeSchema=$Time.timeSchema
        definitionSchema=$Identifier.definitionSchema; prototypePolicySchema=1; identifierPolicyRevision=$Identifier.identifierPolicySchema
    }
    Assert-SaveFields $Profile['versions'] @($versions.Keys) @() '#/versions'
    foreach ($name in $versions.Keys) {
        if ((Read-SaveVersion $Profile['versions'][$name] "#/versions/$name") -ne $versions[$name]) {
            Stop-SaveOfflineInput 'InvalidSavePolicy' "#/versions/$name"
        }
    }
    foreach ($category in @('policy','progress')) {
        $field = "#/limits/documentProfiles/$category"
        $bounds = $Profile['limits']['documentProfiles'][$category]
        Assert-SaveObject $bounds $field
        Assert-SaveFields $bounds @($saveDocumentLimits[$category].Keys) @() $field
        foreach ($name in $saveDocumentLimits[$category].Keys) {
            if ((Read-SaveVersion $bounds[$name] "$field/$name") -ne $saveDocumentLimits[$category][$name]) {
                Stop-SaveOfflineInput 'InvalidSavePolicy' "$field/$name"
            }
        }
    }
    $schema = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($name in @('types','objects')) {
        foreach ($entry in $Profile[$name].GetEnumerator()) {
            if ($schema.ContainsKey($entry.Key)) { Stop-SaveOfflineInput 'InvalidSavePolicy' "#/$name/$($entry.Key)" }
            $schema.Add($entry.Key, $entry.Value)
        }
    }
    Assert-SaveObject $schema['Envelope']['required'] '#/objects/Envelope/required'
    Assert-SaveFields $schema['Envelope']['required'] @('saveSchema','gameId','slotId','contentRevision','numericSchema','timeSchema','payload') @() '#/objects/Envelope/required'
    Assert-SaveObject $schema['Payload']['required'] '#/objects/Payload/required'
    Assert-SaveFields $schema['Payload']['required'] @('provenance','state','facts','time','observation','lifecycle','capture','ledger') @() '#/objects/Payload/required'
    foreach ($name in $versions.Keys) {
        $objectName = if ($name -cin @('saveSchema','numericSchema','timeSchema')) { 'Envelope' } else { 'Provenance' }
        $rule = $schema[$objectName]['required'][$name]
        $field = "#/objects/$objectName/required/$name"
        Assert-SaveObject $rule $field
        if ($rule['type'] -isnot [string] -or !(Test-SaveOrdinal $rule['type'] 'Version') -or
            (Read-SaveVersion $rule['constant'] "$field/constant") -ne $versions[$name]) {
            Stop-SaveOfflineInput 'InvalidSavePolicy' $field
        }
    }
    $active = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $checked = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($name in $schema.psbase.Keys) {
        $section = if ($Profile['types'].ContainsKey($name)) { 'types' } else { 'objects' }
        Assert-SaveSchemaReferences $name $schema "#/$section/$name" $active $checked
    }
    return ,$schema
}

function Assert-SaveUtcPair($Value, [string]$Field) {
    if ($Value['utcStatus'] -ceq 'Measured') {
        if ($null -eq $Value['utcTicks']) { Stop-SaveOfflineInput 'InvalidSaveProvenance' "$Field/utcTicks" }
        if ($null -ne $Value['diagnostic']) { Stop-SaveOfflineInput 'InvalidSaveProvenance' "$Field/diagnostic" }
    } else {
        if ($null -ne $Value['utcTicks']) { Stop-SaveOfflineInput 'InvalidSaveProvenance' "$Field/utcTicks" }
        if ($null -eq $Value['diagnostic']) { Stop-SaveOfflineInput 'InvalidSaveProvenance' "$Field/diagnostic" }
    }
}

function Assert-SaveString($Value, $Descriptor, $Context, [string]$Field, [string]$InvalidCode) {
    if ($Descriptor.ContainsKey('identifierKind') -or $Descriptor.ContainsKey('contentKind')) {
        $kind = if ($Descriptor.ContainsKey('contentKind')) { 'content' } else { $Descriptor['identifierKind'] }
        $category = Assert-ConfigurationId $Value $kind $Field $Context.Identifier
        if ($Descriptor.ContainsKey('contentKind') -and !(Test-SaveOrdinal $category.contentKind $Descriptor['contentKind'])) {
            Stop-SaveOfflineInput 'InvalidIdentifier' $Field
        }
        return
    }
    if ($Descriptor.ContainsKey('digitLimitRef')) {
        if ($null -ne $Context.Budget) { Use-SaveValidationBudget $Context.Budget $Field -Operations 1 }
        $positive = $Descriptor['pattern'] -ceq '^[1-9][0-9]*$'
        $null = Read-SaveOfflineCount $Value $Context.Numeric $Field -Positive:$positive
        return
    }
    if ($Value -isnot [string]) { Stop-SaveOfflineInput $InvalidCode $Field }
    if ($Descriptor.ContainsKey('maximumDecimal')) {
        $maximum = $Descriptor['maximumDecimal']
        if ($Value.Length -gt $maximum.Length -or
            ($Value.Length -eq $maximum.Length -and [string]::CompareOrdinal($Value, $maximum) -gt 0)) {
            Stop-SaveOfflineInput 'InvalidCount' $Field
        }
        $InvalidCode = 'InvalidCount'
    }
    if ($Descriptor.ContainsKey('pattern') -and $Value -cnotmatch ('\A(?:' + $Descriptor['pattern'] + ')\z')) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    if (($Descriptor.ContainsKey('nonBlank') -or $Descriptor.ContainsKey('validation')) -and [string]::IsNullOrWhiteSpace($Value)) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    if ($Descriptor.ContainsKey('enum') -and [Array]::IndexOf([string[]]$Descriptor['enum'], $Value) -lt 0) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    if ($Descriptor.ContainsKey('forbiddenValues') -and [Array]::IndexOf([string[]]$Descriptor['forbiddenValues'], $Value) -ge 0) {
        Stop-SaveOfflineInput $InvalidCode $Field
    }
    if ($Descriptor.ContainsKey('decodedBytes')) {
        if ($Value.Length -ne [int]$Descriptor['encodedCharacters'].Token) { Stop-SaveOfflineInput $InvalidCode $Field }
        try { $decoded = [Convert]::FromBase64String($Value) }
        catch [FormatException] { Stop-SaveOfflineInput $InvalidCode $Field }
        if ($decoded.Length -ne [int]$Descriptor['decodedBytes'].Token -or
            !(Test-SaveOrdinal $Value ([Convert]::ToBase64String($decoded)))) {
            Stop-SaveOfflineInput $InvalidCode $Field
        }
    }
}

function Assert-SaveArray($Value, $Descriptor, $Context, [string]$Field) {
    if ($Value -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' $Field }
    if ($Descriptor.ContainsKey('maxItems') -and $Value.Length -gt [int]$Descriptor['maxItems'].Token) {
        $code = switch -CaseSensitive ($Field) {
            { $_ -cin @('#/payload/ledger/priorGenerations','#/payload/ledger/intervals','#/payload/ledger/receipts') } { 'SaveHistoryBudgetExceeded' }
            '#/payload/time/pending' { 'PendingTimeCapacityExceeded' }
            default { 'InvalidShape' }
        }
        Stop-SaveOfflineInput $code $Field
    }
    $keyName = $Descriptor['uniqueBy']
    $unique = $Descriptor['unique'] -eq $true -or $null -ne $keyName
    if ($unique) { $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal) }
    for ($index = 0; $index -lt $Value.Length; $index++) {
        $item = $Value[$index]
        $path = "$Field/$index"
        Assert-SaveValue $item $Descriptor['items'] $Context $path
        if ($unique) {
            $key = $item
            if ($null -ne $keyName) {
                $key = $item[$keyName]
                $path = Get-SaveField $path $keyName
            }
            if (!$seen.Add($key)) {
                $code = if ($keyName -cin @('generationId','ordinal')) { 'InconsistentSaveHistory' } else { 'DuplicateGameplayContent' }
                Stop-SaveOfflineInput $code $path
            }
        }
    }
}

function Assert-SaveValue($Value, $Descriptor, $Context, [string]$Field) {
    $typeName = $null
    if ($null -ne $Context.Budget) { Use-SaveValidationBudget $Context.Budget $Field }
    $provenance = $Field.StartsWith('#/payload/provenance/', [StringComparison]::Ordinal) -or $Field -ceq '#/payload/provenance'
    $invalidCode = if ($provenance) { 'InvalidSaveProvenance' } else { 'InvalidShape' }
    if ($Descriptor -is [string]) {
        $typeName = $Descriptor
        if ($typeName -cin @('Ratio','PositiveRatio')) {
            if ($null -ne $Context.Budget) { Use-SaveValidationBudget $Context.Budget $Field -Operations 1 }
            $ratio = Read-SaveOfflineRational $Value $Context.Numeric $Field
            if ($typeName -ceq 'PositiveRatio' -and $ratio.Numerator.IsZero) {
                Stop-SaveOfflineInput 'NonCanonical' "$Field/numerator"
            }
            return
        }
        $Descriptor = $Context.Schema[$typeName]
    }
    if ($Descriptor.ContainsKey('type')) {
        if ($null -eq $Value -and $Descriptor['nullable'] -eq $true) { return }
        Assert-SaveValue $Value $Descriptor['type'] $Context $Field
        if ($Descriptor.ContainsKey('constant')) {
            $constant = $Descriptor['constant']
            if ($constant -is [bool] -and $Value -ne $constant) {
                Stop-SaveOfflineInput 'TestFeatureSupportNotAllowed' $Field
            }
            if ($constant -is [MorakMorak.HostValidation.SaveOfflineJsonNumber] -and
                !(Test-SaveOrdinal $Value.Token $constant.Token)) {
                $name = $Field.Substring($Field.LastIndexOf('/') + 1)
                $code = 'Unsupported' + $name.Substring(0,1).ToUpperInvariant() + $name.Substring(1)
                if ($name -ceq 'identifierPolicyRevision') { $code = 'CompatibilityReviewRequired' }
                Stop-SaveOfflineInput $code $Field
            }
        }
        return
    }
    switch -CaseSensitive ($Descriptor['kind']) {
        'object' {
            Assert-SaveObject $Value $Field $invalidCode
            $required = $Descriptor['required']
            $optional = $Descriptor['optional']
            $missingCode = if ($provenance) { 'CompatibilityReviewRequired' } else { 'MissingField' }
            Assert-SaveFields $Value @($required.psbase.Keys) @($optional.psbase.Keys) $Field $missingCode
            foreach ($name in $required.psbase.Keys) {
                Assert-SaveValue $Value[$name] $required[$name] $Context (Get-SaveField $Field $name)
            }
            foreach ($name in $optional.psbase.Keys) {
                if ($Value.ContainsKey($name)) { Assert-SaveValue $Value[$name] $optional[$name] $Context (Get-SaveField $Field $name) }
            }
            if ($typeName -cin @('Observation','Boundary')) { Assert-SaveUtcPair $Value $Field }
            if ($typeName -ceq 'Lifecycle' -and !$Value['suspended'] -and $null -ne $Value['wallStartUtcTicks']) {
                Stop-SaveOfflineInput 'InvalidSaveProvenance' "$Field/wallStartUtcTicks"
            }
        }
        'array' { Assert-SaveArray $Value $Descriptor $Context $Field }
        'integer' {
            $code = if ($provenance) { $invalidCode } else { 'InvalidVersion' }
            $null = Read-SaveVersion $Value $Field $code
        }
        'boolean' { if ($Value -isnot [bool]) { Stop-SaveOfflineInput $invalidCode $Field } }
        'string' { Assert-SaveString $Value $Descriptor $Context $Field $invalidCode }
        default { Stop-SaveOfflineInput 'InvalidSavePolicy' $Field }
    }
}

function Assert-SaveProgressStructure($Progress, $Context, [string]$ExpectedGameId, [string]$ExpectedSlotId) {
    $null = Assert-ConfigurationId $ExpectedGameId 'game' '#/request/gameId' $Context.Identifier
    $null = Assert-ConfigurationId $ExpectedSlotId 'slot' '#/request/slotId' $Context.Identifier
    Assert-SaveValue $Progress 'Envelope' $Context '#'
    if (!(Test-SaveOrdinal $Progress['gameId'] $ExpectedGameId)) { Stop-SaveOfflineInput 'SaveOwnerMismatch' '#/gameId' }
    if (!(Test-SaveOrdinal $Progress['slotId'] $ExpectedSlotId)) { Stop-SaveOfflineInput 'SaveOwnerMismatch' '#/slotId' }
}
