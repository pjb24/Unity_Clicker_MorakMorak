. (Join-Path $PSScriptRoot 'SavePolicy.Validation.ps1')

function Assert-OfflineFields($Value, [string[]]$Fields, [string]$Field) {
    Assert-SaveObject $Value $Field 'InvalidOfflinePolicy'
    foreach ($name in $Fields) {
        if (!$Value.ContainsKey($name)) { Stop-SaveOfflineInput 'InvalidOfflinePolicy' (Get-SaveField $Field $name) }
    }
    foreach ($name in $Value.psbase.Keys) {
        if ([Array]::IndexOf($Fields, $name) -lt 0) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' (Get-SaveField $Field $name)
        }
    }
}

# Validate the immutable schema-1 declarations independently of the profile
# being checked. Member order is immaterial; ordered value lists are preserved.
function Assert-OfflineDeclaration($Value, $Expected, [string]$Field) {
    if ($Expected -is [Collections.IDictionary]) {
        Assert-OfflineFields $Value @($Expected.psbase.Keys) $Field
        foreach ($name in $Expected.psbase.Keys) {
            Assert-OfflineDeclaration $Value[$name] $Expected[$name] (Get-SaveField $Field $name)
        }
        return
    }
    if ($Expected -is [array]) {
        if ($Value -isnot [array] -or $Value.Length -ne $Expected.Length) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' $Field
        }
        for ($i = 0; $i -lt $Expected.Length; $i++) {
            Assert-OfflineDeclaration $Value[$i] $Expected[$i] "$Field/$i"
        }
        return
    }
    $valid = if ($Expected -is [int] -or $Expected -is [long]) {
        $Value -is [MorakMorak.HostValidation.SaveOfflineJsonNumber] -and
            (Test-SaveOrdinal $Value.Token $Expected.ToString([Globalization.CultureInfo]::InvariantCulture))
    } elseif ($Expected -is [bool]) {
        $Value -is [bool] -and $Value -eq $Expected
    } elseif ($Expected -is [string]) {
        $Value -is [string] -and (Test-SaveOrdinal $Value $Expected)
    } else { $null -eq $Value }
    if (!$valid) { Stop-SaveOfflineInput 'InvalidOfflinePolicy' $Field }
}

function Get-OfflineReferenceValue($Document, [string]$Pointer) {
    foreach ($key in $Pointer.TrimStart('/').Split('/')) {
        if ($Document -isnot [Collections.Generic.Dictionary[string,object]] -or !$Document.ContainsKey($key)) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' '#/references/save'
        }
        $Document = $Document[$key]
    }
    return ,$Document
}

function Get-OfflineGraphContract($Graph, $Identifier) {
    $field = '#/configuration'
    Assert-ConfigurationFields $Graph 'graph' @('graphSchema','graphRevision','dependencies')
    Assert-ConfigurationVersion $Graph.graphSchema 'graph.graphSchema'
    Assert-ConfigurationVersion $Graph.graphRevision 'graph.graphRevision'
    if ($Graph.graphSchema -ne 1 -or $Graph.dependencies -isnot [array] -or $Graph.dependencies.Length -gt 2048) {
        Stop-SaveOfflineInput 'FeatureUnavailable' $field
    }
    $roles = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $edgesByFeature = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    if ($Identifier.featureRegistry -isnot [array] -or $Identifier.featureRegistry.Length -gt 256) {
        Stop-SaveOfflineInput 'FeatureUnavailable' $field
    }
    foreach ($entry in $Identifier.featureRegistry) {
        $null = Assert-ConfigurationId $entry.id 'feature' $field $Identifier
        if ($entry.documentName -isnot [string] -or [string]::IsNullOrWhiteSpace($entry.documentName) -or
            $roles.ContainsKey($entry.documentName) -or $edgesByFeature.ContainsKey($entry.id)) {
            Stop-SaveOfflineInput 'FeatureUnavailable' $field
        }
        $roles.Add($entry.documentName,$entry.id)
        $edgesByFeature.Add($entry.id,[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal))
    }
    foreach ($entry in $Graph.dependencies) {
        Assert-ConfigurationFields $entry 'graph.dependencies' @('featureId','requiredFeatureId','kind')
        if ($entry.featureId -isnot [string] -or $entry.requiredFeatureId -isnot [string] -or $entry.kind -isnot [string] -or
            [Array]::IndexOf([string[]]@('Parent','Additional','Foundation'),$entry.kind) -lt 0 -or
            !$edgesByFeature.ContainsKey($entry.featureId) -or !$edgesByFeature.ContainsKey($entry.requiredFeatureId) -or
            (Test-SaveOrdinal $entry.featureId $entry.requiredFeatureId)) {
            Stop-SaveOfflineInput 'FeatureUnavailable' "$field/directRequirements"
        }
        $requirements = $edgesByFeature[$entry.featureId]
        if ($requirements.ContainsKey($entry.requiredFeatureId)) {
            Stop-SaveOfflineInput 'FeatureUnavailable' "$field/directRequirements"
        }
        $requirements.Add($entry.requiredFeatureId,$entry.kind)
    }
    foreach ($role in @('OfflineProduction','AutomaticProduction','LocalSave','Resource')) {
        if (!$roles.ContainsKey($role)) { Stop-SaveOfflineInput 'FeatureUnavailable' "$field/featureId" }
    }
    $offline = $roles['OfflineProduction']
    $production = $roles['AutomaticProduction']
    $save = $roles['LocalSave']
    $resource = $roles['Resource']
    $direct = $edgesByFeature[$offline]
    if ($direct.psbase.Count -ne 2 -or !(Test-SaveOrdinal $direct[$production] 'Parent') -or
        !(Test-SaveOrdinal $direct[$save] 'Additional')) {
        Stop-SaveOfflineInput 'FeatureUnavailable' "$field/directRequirements"
    }
    if ($edgesByFeature[$production].psbase.Count -ne 1 -or !(Test-SaveOrdinal $edgesByFeature[$production][$resource] 'Parent') -or
        $edgesByFeature[$resource].psbase.Count -ne 0 -or $edgesByFeature[$save].psbase.Count -ne 0) {
        Stop-SaveOfflineInput 'FeatureUnavailable' "$field/transitiveRequirements"
    }
    [pscustomobject]@{ Offline=$offline; Production=$production; LocalSave=$save; Resource=$resource; Catalog=$edgesByFeature }
}

function Assert-OfflineConfiguration($Value, $Graph, $Identifier) {
    $field = '#/configuration'
    Assert-OfflineFields $Value @('featureId','initialProductRequest','missingFeatureRequest','directRequirements',
        'transitiveRequirements','productionOwnerFeatureId','productionItemKind','requireHistoricalAndCurrentAvailability') $field
    $roles = @{featureId=$Graph.Offline; productionOwnerFeatureId=$Graph.Production; productionItemKind='automation'}
    foreach ($name in $roles.Keys) {
        if ($Value[$name] -isnot [string] -or !(Test-SaveOrdinal $Value[$name] $roles[$name])) {
            Stop-SaveOfflineInput 'FeatureUnavailable' "$field/$name"
        }
    }
    if ([Array]::IndexOf([string[]]$Identifier.contentKinds,'automation') -lt 0) {
        Stop-SaveOfflineInput 'FeatureUnavailable' "$field/productionItemKind"
    }
    Assert-OfflineDeclaration $Value['initialProductRequest'] @{source='Explicit'; requested=$true} "$field/initialProductRequest"
    Assert-OfflineDeclaration $Value['missingFeatureRequest'] @{source='Default'; requested=$false} "$field/missingFeatureRequest"
    Assert-OfflineDeclaration $Value['requireHistoricalAndCurrentAvailability'] $true "$field/requireHistoricalAndCurrentAvailability"
    $direct = $Value['directRequirements']
    if ($direct -isnot [array] -or $direct.Length -ne 2) { Stop-SaveOfflineInput 'FeatureUnavailable' "$field/directRequirements" }
    $remaining = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $remaining.Add($Graph.Production,'Parent')
    $remaining.Add($Graph.LocalSave,'Additional')
    for ($i = 0; $i -lt $direct.Length; $i++) {
        $path = "$field/directRequirements/$i"
        $edge = $direct[$i]
        Assert-OfflineFields $edge @('featureId','kind') $path
        $id = $edge['featureId']
        if ($id -isnot [string] -or !$remaining.ContainsKey($id)) { Stop-SaveOfflineInput 'FeatureUnavailable' "$path/featureId" }
        if ($edge['kind'] -isnot [string] -or !(Test-SaveOrdinal $edge['kind'] $remaining[$id])) {
            Stop-SaveOfflineInput 'FeatureUnavailable' "$path/kind"
        }
        $null = $remaining.Remove($id)
    }
    $transitive = $Value['transitiveRequirements']
    if ($transitive -isnot [array] -or $transitive.Length -ne 1 -or $transitive[0] -isnot [string] -or
        !(Test-SaveOrdinal $transitive[0] $Graph.Resource)) {
        Stop-SaveOfflineInput 'FeatureUnavailable' "$field/transitiveRequirements"
    }
}

function Assert-OfflineRuleIndex($Values) {
    $field = '#/validationRules'
    $expected = @{
        StrictProfile=@('OfflinePolicy','InvalidOfflinePolicy')
        GraphAdmission=@('configuration','FeatureUnavailable')
        ExactRate=@('settlement.rate','InvalidOfflinePolicy')
        ExplicitCap=@('settlement.cap','InvalidOfflinePolicy')
        SourceVersion=@('SavePolicy.PolicySource','CompatibilityReviewRequired')
        MeasuredUtc=@('SavePolicy.Interval','InvalidOfflineAllocation')
        DisjointPartition=@('SavePolicy.Interval.spans','InvalidOfflineAllocation')
        OncePerAbsenceCap=@('SavePolicy.Interval.spans','InvalidOfflineAllocation')
        PayoutAndAxes=@('settlement+SavePolicy.SettlementReceipt','InvalidOfflineAllocation')
        Consumption=@('SavePolicy.Ledger+Pending','OutOfOrder')
    }
    if ($Values -isnot [array] -or $Values.Length -ne $expected.Count) { Stop-SaveOfflineInput 'InvalidOfflinePolicy' $field }
    for ($i = 0; $i -lt $Values.Length; $i++) {
        $rule = $Values[$i]
        $path = "$field/$i"
        Assert-OfflineFields $rule @('id','scope','rule','diagnostic') $path
        $id = $rule['id']
        if ($id -isnot [string] -or [Array]::IndexOf([string[]]@($expected.Keys),$id) -lt 0) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$path/id"
        }
        Assert-OfflineDeclaration $rule['scope'] $expected[$id][0] "$path/scope"
        Assert-OfflineDeclaration $rule['diagnostic'] $expected[$id][1] "$path/diagnostic"
        if ($rule['rule'] -isnot [string] -or [string]::IsNullOrWhiteSpace($rule['rule'])) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$path/rule"
        }
        $expected.Remove($id)
    }
}

function Get-OfflinePolicyStructure($Policy, $Numeric, $Time, $Identifier, $Save, $Graph) {
    Assert-OfflineFields $Policy @('offlinePolicySchema','profileKind','references','configuration','settlement','limits',
        'timeProfileCap','encoding','sourceBinding','dispositions','boundarySemantics','mutablePolicyFields','validationRules') '#'
    Assert-OfflineDeclaration $Policy['offlinePolicySchema'] 1 '#/offlinePolicySchema'
    Assert-OfflineDeclaration $Policy['profileKind'] 'OfflinePolicy' '#/profileKind'
    $timeSchema = Read-SaveVersion $Time['timeSchema'] '#/references/time/schema' 'InvalidOfflinePolicy'
    $saveProfileSchema = Read-SaveVersion $Save['profileSchema'] '#/references/save/profileSchema' 'InvalidOfflinePolicy'
    $saveSchema = Read-SaveVersion $Save['versions']['saveSchema'] '#/references/save/saveSchema' 'InvalidOfflinePolicy'
    $references = @{
        numeric=@{path='NUMERIC_POLICY.json'; schema=$Numeric.numericSchema}
        time=@{path='TIME_POLICY.json'; schema=$timeSchema}
        identifier=@{path='IDENTIFIER_POLICY.json'; schema=$Identifier.identifierPolicySchema}
        save=@{path='SAVE_POLICY.json'; profileSchema=$saveProfileSchema; saveSchema=$saveSchema}
        featureGraph=@{path='../../Assets/MorakMorak/Configuration/FeatureDependencies.json'; schema=1}
    }
    Assert-OfflineDeclaration $Policy['references'] $references '#/references'
    $limitPointers = @{
        policyInputRef='/limits/documentProfiles/policy'; validationJobRef='/limits/validationJob'; settlementRequestRef='/limits/settlementRequest'
    }
    Assert-OfflineFields $Policy['limits'] @($limitPointers.Keys) '#/limits'
    foreach ($name in $limitPointers.Keys) {
        $pointer = $limitPointers[$name]
        Assert-OfflineDeclaration $Policy['limits'][$name] ('SAVE_POLICY.json#' + $pointer) "#/limits/$name"
        $node = Get-OfflineReferenceValue $Save $pointer
        Assert-SaveObject $node "#/limits/$name" 'InvalidOfflinePolicy'
    }
    Assert-OfflineConfiguration $Policy['configuration'] $Graph $Identifier
    Assert-OfflineDeclaration $Policy['timeProfileCap'] @{
        field='offlineRewardCapSeconds'; expectedValue=$null
        meaning='NoCapDecisionInSharedTimeProfile'; effectiveSource='settlement.cap'
    } '#/timeProfileCap'
    $encoding = @{
        patternMatch='FullString'; charset='UTF-8'; emitBom=$false; allowLeadingUtf8Bom=$true
        allowComments=$false; allowTrailingCommas=$false; allowDuplicateProperties=$false; allowUnknownProperties=$false
        applyDefaults=$false; comparison='Ordinal'; exactRatioRef='SAVE_POLICY.json#/types/Ratio'
    }
    Assert-OfflineDeclaration $Policy['encoding'] $encoding '#/encoding'
    $ratio = Get-OfflineReferenceValue $Save '/types/Ratio'
    Assert-OfflineDeclaration $ratio @{
        kind='object'; additionalProperties=$false
        required=@{numericSchema=@{type='Version'; constant=$Numeric.numericSchema}; numerator='UIntCount'; denominator='PositiveCount'}
        optional=@{}; invariants=@('ReducedFraction','CanonicalZero')
    } '#/encoding/exactRatioRef'
    Assert-OfflineDeclaration $Policy['sourceBinding'] @{
        saveObject='PolicySource'; schemaField='offlinePolicySchema'; versionField='offlinePolicyVersion'
        versionEncoding='CanonicalBase64OfSha256OverOriginalProfileBytes'; ownerFields=@('definitionIdentity','supportIdentity'); unresolved='Hold'
    } '#/sourceBinding'
    $source = Get-OfflineReferenceValue $Save '/objects/PolicySource/required'
    Assert-OfflineDeclaration $source @{
        offlinePolicySchema='Version'; offlinePolicyVersion='HashBase64'; definitionIdentity='HashHex'; supportIdentity='SemanticIdentity'
    } '#/sourceBinding/saveObject'
    $dispositions = @{
        approved='Approved'; excluded='Excluded'; held='Held'
        excludedReasons=@('GameplayPauseExcluded','HistoricalPolicyBlocked','CapExceeded')
        heldReasons=@('CompatibilityReviewRequired','CurrentAvailabilityBlocked','UnresolvedEarlierRange','OutcomeUnknown')
        reasonEncoding='PreserveNonBlankDiagnostic'; processingFailure='PreserveApprovedAndUnconsumed'
    }
    Assert-OfflineDeclaration $Policy['dispositions'] $dispositions '#/dispositions'
    $dispositionType = Get-OfflineReferenceValue $Save '/objects/DispositionSpan/required/disposition/enum'
    Assert-OfflineDeclaration $dispositionType @('Approved','Excluded','Held') '#/dispositions'
    $zero = @{numericSchema=$Numeric.numericSchema; numerator='0'; denominator='1'}
    Assert-OfflineDeclaration $Policy['boundarySemantics'] @{
        saveObject='Interval'; open=@{end=$null; rawDuration=$null; spans=@()}
        unmeasured=@{rawDuration=$null; spans=@(); requireDiagnostic=$true}
        equal=@{rawDuration=$zero; diagnostic=$null; spans=@()}
        rollback=@{rawDuration=$zero; diagnostic='ClockRollback'; spans=@()}
        forward=@{exactTickDifference=$true; truncateRawGap=$false}
    } '#/boundarySemantics'
    $null = Get-OfflineReferenceValue $Save '/objects/Interval'
    $ratioType = @{type='ExactNonnegativeRatio'}
    Assert-OfflineDeclaration $Policy['mutablePolicyFields'] @{
        rate=$ratioType; cap=@{
            kind='discriminatedObject'; additionalProperties=$false; tag='mode'; variants=@{
                Finite=@{required=@{mode=@{kind='string'; enum=@('Finite')}; seconds=$ratioType}}
                Unlimited=@{required=@{mode=@{kind='string'; enum=@('Unlimited')}}}
            }
        }
    } '#/mutablePolicyFields'
    Assert-OfflineRuleIndex $Policy['validationRules']

    $settlement = $Policy['settlement']
    $field = '#/settlement'
    Assert-OfflineFields $settlement @('rate','rateApplication','cap','capScope','allocationOrder','activePlayDelta','simulationDelta','effectOrder') $field
    $settlementValues = @{
        rateApplication='CompletedCycleResourcePayout'; capScope='OriginalAbsenceInterval'
        allocationOrder='EarliestEligibleFirst'; activePlayDelta=$zero; simulationDelta='ApprovedConsumedDuration'
        effectOrder=@('Expire','Production','Input')
    }
    Assert-OfflineDeclaration $Time['sameTimeOrder'] $settlementValues.effectOrder "$field/effectOrder"
    foreach ($name in $settlementValues.Keys) {
        Assert-OfflineDeclaration $settlement[$name] $settlementValues[$name] "$field/$name"
    }
    Assert-SaveObject $settlement['rate'] "$field/rate" 'InvalidOfflinePolicy'
    $rate = Read-SaveOfflineRational $settlement['rate'] $Numeric "$field/rate"
    $cap = $settlement['cap']
    Assert-SaveObject $cap "$field/cap" 'InvalidOfflinePolicy'
    $seconds = $null
    if ($cap['mode'] -is [string] -and (Test-SaveOrdinal $cap['mode'] 'Finite')) {
        Assert-OfflineFields $cap @('mode','seconds') "$field/cap"
        Assert-SaveObject $cap['seconds'] "$field/cap/seconds" 'InvalidOfflinePolicy'
        $seconds = Read-SaveOfflineRational $cap['seconds'] $Numeric "$field/cap/seconds"
    } elseif ($cap['mode'] -is [string] -and (Test-SaveOrdinal $cap['mode'] 'Unlimited')) {
        Assert-OfflineFields $cap @('mode') "$field/cap"
    } else {
        Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$field/cap/mode"
    }
    [pscustomobject]@{ Rate=$rate; CapMode=$cap['mode']; CapSeconds=$seconds }
}

function Assert-OfflineSharedTime($Time) {
    Assert-SaveObject $Time '#/references/time' 'InvalidOfflinePolicy'
    if (!$Time.ContainsKey('offlineRewardCapSeconds') -or $null -ne $Time['offlineRewardCapSeconds']) {
        Stop-SaveOfflineInput 'InvalidOfflinePolicy' '#/timeProfileCap/field'
    }
}

function Get-OfflineAdmission($Definition, $Evidence, $Graph, $Identifier) {
    Assert-FeatureConfiguration $Definition $Identifier
    $flags = [Collections.Generic.Dictionary[string,bool]]::new([StringComparer]::Ordinal)
    foreach ($flag in $Definition.featureFlags) { $flags.Add($flag.id,$flag.requested) }
    $explicit = $flags.ContainsKey($Graph.Offline)
    $requested = $explicit -and $flags[$Graph.Offline]
    $source = if ($explicit) { 'Explicit' } else { 'Default' }
    $status = if ($requested) { 'AvailabilityUnverified' } else { 'RequestedOff' }
    $blockers = [Collections.Generic.List[object]]::new()
    $basis = 'AuthoringConfiguration'
    if ($null -ne $Evidence) {
        $basis = 'IsolatedEvidence'
        $field = '#/availabilityEvidence'
        Assert-OfflineFields $Evidence @('gameId','contentRevision','supportKind','implementedFeatureIds',
            'productionServiceAvailable','localSaveServiceAvailable') $field
        Assert-OfflineDeclaration $Evidence['gameId'] $Definition.gameId "$field/gameId"
        Assert-OfflineDeclaration $Evidence['contentRevision'] $Definition.contentRevision "$field/contentRevision"
        if ($Evidence['supportKind'] -isnot [string] -or [Array]::IndexOf([string[]]@('Product','Test'),$Evidence['supportKind']) -lt 0) {
            Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$field/supportKind"
        }
        foreach ($key in @('productionServiceAvailable','localSaveServiceAvailable')) {
            if ($Evidence[$key] -isnot [bool]) { Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$field/$key" }
        }
        $ids = $Evidence['implementedFeatureIds']
        if ($ids -isnot [array]) { Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$field/implementedFeatureIds" }
        $implemented = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        for ($i = 0; $i -lt $ids.Length; $i++) {
            $id = $ids[$i]
            if ($id -isnot [string] -or !$Graph.Catalog.ContainsKey($id) -or !$implemented.Add($id)) {
                Stop-SaveOfflineInput 'InvalidOfflinePolicy' "$field/implementedFeatureIds/$i"
            }
        }
        if ($requested) {
            if ($Evidence['supportKind'] -ceq 'Test') {
                $blockers.Add([pscustomobject]@{FeatureId=$Graph.Offline; Code='TestFeatureSupportNotAllowed'})
            }
            foreach ($id in @($Graph.Offline,$Graph.Production,$Graph.LocalSave,$Graph.Resource)) {
                if (!$flags.ContainsKey($id) -or !$flags[$id]) {
                    $blockers.Add([pscustomobject]@{FeatureId=$id; Code='RequestedOff'})
                }
                if (!$implemented.Contains($id)) {
                    $blockers.Add([pscustomobject]@{FeatureId=$id; Code='NotImplemented'})
                }
            }
            if (!$Evidence['productionServiceAvailable']) {
                $blockers.Add([pscustomobject]@{FeatureId=$Graph.Production; Code='ServiceUnavailable'})
            }
            if (!$Evidence['localSaveServiceAvailable']) {
                $blockers.Add([pscustomobject]@{FeatureId=$Graph.LocalSave; Code='ServiceUnavailable'})
            }
            $status = if ($blockers.Count) { 'FeatureUnavailable' } else { 'EligibleInFixture' }
        }
    }
    [pscustomobject]@{ Source=$source; Requested=$requested; Status=$status; Basis=$basis; Blockers=$blockers.ToArray() }
}
