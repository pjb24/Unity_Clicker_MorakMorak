param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Host reference model only. Never opens Unity, Scenes or actual save files.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$identifierPolicy = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/IDENTIFIER_POLICY.json')) | ConvertFrom-Json
$fixture = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Fixtures/IdentifierPolicyCases.json')) | ConvertFrom-Json

function Assert-Object($Value) {
    if ($null -eq $Value -or $Value -isnot [PSCustomObject]) { throw 'InvalidShape' }
}
function Assert-Fields($Value, [string[]]$Fields) {
    Assert-Object $Value
    foreach ($field in $Fields) {
        if ($Value.PSObject.Properties.Name -cnotcontains $field) { throw 'MissingField' }
    }
}
function Assert-Array($Value) {
    if ($null -eq $Value -or $Value -isnot [System.Array]) { throw 'InvalidShape' }
}
function Assert-Version($Value) {
    if (($Value -isnot [int] -and $Value -isnot [long]) -or $Value -lt 1 -or $Value -gt 2147483647) { throw 'InvalidVersion' }
}
function Get-IdentifierCategory($Value, [string]$Kind) {
    if (@('game','feature','theme','slot','content') -cnotcontains $Kind) { throw 'UnknownIdentifierKind' }
    if ($Value -isnot [string] -or $Value.Length -gt $identifierPolicy.identifierMaxLength -or
        $Value -cnotmatch $identifierPolicy.identifierPattern) { throw 'InvalidIdentifier' }
    $prefix = $Matches['prefix']
    $number = $Matches['number']
    if ($number -ceq '0000') { throw 'InvalidIdentifier' }
    $categories = @($identifierPolicy.categories | Where-Object { $_.prefix -ceq $prefix -and $_.identifierKind -ceq $Kind })
    if ($categories.Count -ne 1) { throw 'InvalidIdentifier' }
    return $categories[0]
}
function Assert-Identifier($Value, [string]$Kind) {
    $null = Get-IdentifierCategory $Value $Kind
}
function Get-ContentKind($Value) {
    return (Get-IdentifierCategory $Value 'content').contentKind
}
function New-IdentifierSet {
    # Prevent PowerShell from enumerating an empty HashSet on return.
    return ,(New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal))
}
function Assert-Definition($Definition) {
    Assert-Fields $Definition @('definitionSchema','gameId','contentRevision','themeId','featureFlags','contents')
    Assert-Version $Definition.definitionSchema
    if ($Definition.definitionSchema -ne $identifierPolicy.definitionSchema) { throw 'UnsupportedDefinitionSchema' }
    Assert-Version $Definition.contentRevision
    Assert-Identifier $Definition.gameId 'game'
    Assert-Identifier $Definition.themeId 'theme'
    if ($identifierPolicy.themeIds -cnotcontains $Definition.themeId) { throw 'UnknownTheme' }
    Assert-Array $Definition.featureFlags
    Assert-Array $Definition.contents
    $featureIds = New-IdentifierSet
    foreach ($flag in $Definition.featureFlags) {
        Assert-Fields $flag @('id','requested')
        Assert-Identifier $flag.id 'feature'
        if ($flag.requested -isnot [bool]) { throw 'InvalidShape' }
        if (@($identifierPolicy.featureRegistry.id) -cnotcontains $flag.id) { throw 'UnknownFeature' }
        if (-not $featureIds.Add($flag.id)) { throw 'DuplicateFeature' }
    }
    $contentIds = New-IdentifierSet
    foreach ($content in $Definition.contents) {
        Assert-Fields $content @('id','references')
        Assert-Identifier $content.id 'content'
        Assert-Array $content.references
        if (-not $contentIds.Add($content.id)) { throw 'DuplicateContent' }
    }
    foreach ($content in $Definition.contents) {
        foreach ($reference in $content.references) {
            Assert-Fields $reference @('id','expectedKind')
            Assert-Identifier $reference.id 'content'
            if ($reference.expectedKind -isnot [string] -or $identifierPolicy.contentKinds -cnotcontains $reference.expectedKind) { throw 'InvalidReferenceKind' }
            if (-not $contentIds.Contains($reference.id)) { throw 'UnknownContentReference' }
            if ((Get-ContentKind $reference.id) -cne $reference.expectedKind) { throw 'ReferenceKindMismatch' }
        }
    }
}
function Get-SaveKey($GameId, $SlotId) {
    Assert-Identifier $GameId 'game'
    Assert-Identifier $SlotId 'slot'
    return "saves/$GameId/$SlotId/progress.json"
}
function Assert-Envelope($Envelope, $Definition, $SlotId) {
    Assert-Definition $Definition
    Assert-Identifier $SlotId 'slot'
    Assert-Fields $Envelope @('saveSchema','gameId','slotId','contentRevision','numericSchema','timeSchema','payload')
    Assert-Identifier $Envelope.gameId 'game'
    Assert-Identifier $Envelope.slotId 'slot'
    if ($Envelope.gameId -cne $Definition.gameId -or $Envelope.slotId -cne $SlotId) { throw 'SaveOwnerMismatch' }
    foreach ($versionField in @('saveSchema','contentRevision','numericSchema','timeSchema')) { Assert-Version $Envelope.$versionField }
    if ($Envelope.saveSchema -ne $identifierPolicy.saveSchema) { throw 'UnsupportedSaveSchema' }
    if ($Envelope.numericSchema -ne $identifierPolicy.numericSchema) { throw 'UnsupportedNumericSchema' }
    if ($Envelope.timeSchema -ne $identifierPolicy.timeSchema) { throw 'UnsupportedTimeSchema' }
    Assert-Object $Envelope.payload
    if ($Envelope.contentRevision -ne $Definition.contentRevision) { throw 'CompatibilityReviewRequired' }
    # Payload restoration and numeric/time/state semantics belong to Roadmap 03.
}
function Assert-RenamePlan($Plan, $Source, $Target) {
    Assert-Definition $Source
    Assert-Definition $Target
    Assert-Fields $Plan @('gameId','sourceRevision','targetRevision','renames')
    Assert-Identifier $Plan.gameId 'game'
    Assert-Version $Plan.sourceRevision
    Assert-Version $Plan.targetRevision
    Assert-Array $Plan.renames
    if ($Plan.gameId -cne $Source.gameId -or $Plan.gameId -cne $Target.gameId) { throw 'MigrationOwnerMismatch' }
    if ($Plan.sourceRevision -ne $Source.contentRevision -or $Plan.targetRevision -ne $Target.contentRevision -or
        $Plan.targetRevision -le $Plan.sourceRevision) { throw 'MigrationRevisionMismatch' }
    $sources = New-IdentifierSet
    $targets = New-IdentifierSet
    foreach ($rename in $Plan.renames) {
        Assert-Fields $rename @('source','target')
        Assert-Identifier $rename.source 'content'
        Assert-Identifier $rename.target 'content'
        if ($rename.source -ceq $rename.target) { throw 'SelfRename' }
        if ((Get-ContentKind $rename.source) -cne (Get-ContentKind $rename.target)) { throw 'RenameKindMismatch' }
        if (-not $sources.Add($rename.source)) { throw 'DuplicateRenameSource' }
        if (-not $targets.Add($rename.target)) { throw 'DuplicateRenameTarget' }
    }
    foreach ($rename in $Plan.renames) {
        if ($targets.Contains($rename.source)) { throw 'ChainedRename' }
    }
    foreach ($rename in $Plan.renames) {
        if (@($Source.contents.id) -cnotcontains $rename.source -or @($Target.contents.id) -cnotcontains $rename.target) { throw 'UnknownRenameEndpoint' }
        if (@($Target.contents.id) -ccontains $rename.source -or @($Source.contents.id) -ccontains $rename.target) { throw 'RenameEndpointCollision' }
    }
}

$failures = New-Object 'System.Collections.Generic.List[string]'
$passed = 0
$errorCases = 0
$featureIds = New-IdentifierSet
$documentNames = New-IdentifierSet
$categoryPrefixes = New-IdentifierSet
foreach ($category in $identifierPolicy.categories) {
    if ($category.prefix -cnotmatch '\A[a-z]+(?:-[a-z]+)*\z' -or
        -not $categoryPrefixes.Add($category.prefix)) { throw 'InvalidCategoryRegistry' }
    if (@('game','feature','theme','slot','content') -cnotcontains $category.identifierKind) { throw 'InvalidCategoryRegistry' }
    if ($category.identifierKind -ceq 'content' -and $identifierPolicy.contentKinds -cnotcontains $category.contentKind) { throw 'InvalidCategoryRegistry' }
}
foreach ($entry in $identifierPolicy.featureRegistry) {
    Assert-Identifier $entry.id 'feature'
    if (-not $featureIds.Add($entry.id) -or -not $documentNames.Add($entry.documentName)) { throw 'DuplicateFeatureRegistryEntry' }
    if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot "AI/03_Features/$($entry.documentName).md"))) { throw 'MissingFeatureDocument' }
}
$architecture = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/ARCHITECTURE_MAP.json')) | ConvertFrom-Json
$ownedFeatures = @($architecture.systems | ForEach-Object { $_.primaryFeatures })
if ($ownedFeatures.Count -ne $documentNames.Count) { throw 'FeatureRegistryCoverageMismatch' }
foreach ($feature in $ownedFeatures) {
    if (-not $documentNames.Contains($feature)) { throw 'FeatureRegistryCoverageMismatch' }
}
foreach ($theme in $identifierPolicy.themeIds) { Assert-Identifier $theme 'theme' }
$numeric = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/NUMERIC_POLICY.json')) | ConvertFrom-Json
$time = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/TIME_POLICY.json')) | ConvertFrom-Json
if ($identifierPolicy.numericSchema -ne $numeric.numericSchema -or $identifierPolicy.timeSchema -ne $time.timeSchema) { throw 'PolicySchemaMismatch' }

foreach ($testCase in $fixture.cases) {
    $before = $testCase | ConvertTo-Json -Depth 25 -Compress
    $actual = $null
    $actualError = $null
    try {
        switch -CaseSensitive ($testCase.operation) {
            'Identifier' { Assert-Identifier $testCase.value $testCase.kind; $actual = 'Valid' }
            'Definition' { Assert-Definition $testCase.definition; $actual = 'Valid' }
            'GameRegistry' {
                Assert-Array $testCase.ids
                $gameIds = New-IdentifierSet
                foreach ($gameId in $testCase.ids) {
                    Assert-Identifier $gameId 'game'
                    if (-not $gameIds.Add($gameId)) { throw 'DuplicateGame' }
                }
                $actual = 'Valid'
            }
            'SaveKey' { $actual = Get-SaveKey $testCase.gameId $testCase.slotId }
            'StableKey' {
                Assert-Definition $testCase.before
                Assert-Definition $testCase.after
                $first = Get-SaveKey $testCase.before.gameId $testCase.slotId
                $second = Get-SaveKey $testCase.after.gameId $testCase.slotId
                if ($first -cne $second -or $testCase.before.contents[0].id -cne $testCase.after.contents[0].id) { throw 'IdentityChanged' }
                $actual = $second
            }
            'Envelope' { Assert-Envelope $testCase.envelope $testCase.definition $testCase.slotId; $actual = 'ValidHeader' }
            'Rename' { Assert-RenamePlan $testCase.plan $testCase.source $testCase.target; $actual = 'ValidPlan' }
            default { throw 'UnknownReferenceOperation' }
        }
    } catch { $actualError = $_.Exception.Message }
    $after = $testCase | ConvertTo-Json -Depth 25 -Compress
    if ($before -cne $after) { $failures.Add("$($testCase.name): input mutated") }
    if ($null -ne $testCase.error) {
        $errorCases++
        if ($actualError -ceq $testCase.error) { $passed++ }
        else { $failures.Add("$($testCase.name): expected error $($testCase.error), got $actualError / $actual") }
    } elseif ($null -eq $actualError -and [string]$actual -ceq $testCase.expected) { $passed++ }
    else { $failures.Add("$($testCase.name): expected $($testCase.expected), got $actual / $actualError") }
}
[PSCustomObject]@{
    PolicySchema = $identifierPolicy.identifierPolicySchema
    FeatureRegistryEntries = $featureIds.Count
    Cases = @($fixture.cases).Count
    Passed = $passed
    ExpectedErrorCases = $errorCases
    InputPreservationChecks = @($fixture.cases).Count
    Failed = $failures.Count
    Failures = @($failures.ToArray())
    Errors = @($failures.ToArray())
    ProductContentStatus = 'Not present; design fixtures only'
    Scope = 'Host reference model only; no product NUnit, Unity, Scene or physical save verification.'
} | ConvertTo-Json -Depth 5
if ($failures.Count -gt 0) { exit 1 }
