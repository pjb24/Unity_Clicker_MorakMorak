param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$PolicyPath = 'AI/00_Project/OFFLINE_POLICY.json',
    [string]$TimePolicyPath = 'AI/00_Project/TIME_POLICY.json',
    [string]$GraphPath = 'Assets/MorakMorak/Configuration/FeatureDependencies.json',
    [string]$DefinitionPath,
    [string]$AvailabilityEvidencePath
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'OfflinePolicy.Validation.ps1')
$root = [IO.Path]::GetFullPath($ProjectRoot)
$policyDirectory = Join-Path $root 'AI/00_Project'
$errorResult = $null
$policyVersion = $null
$model = $null
$rate = $null
$seconds = $null
$admission = $null
$initial = $null
$missing = $null
$capOmitted = $false

function Resolve-OfflineInputPath([string]$Path) {
    if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
    [IO.Path]::GetFullPath((Join-Path $root $Path))
}

function Convert-OfflineRatio($Ratio) {
    $culture = [Globalization.CultureInfo]::InvariantCulture
    [pscustomobject]@{Numerator=$Ratio.Numerator.ToString($culture); Denominator=$Ratio.Denominator.ToString($culture)}
}

try {
    $offlinePath = Resolve-OfflineInputPath $PolicyPath
    $inputPath = $offlinePath
    $document = Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded' -MeasureSource
    $policy = $document.Value
    $inputPath = Join-Path $policyDirectory 'NUMERIC_POLICY.json'
    $numeric = Read-ConfigurationFile $inputPath
    $inputPath = Join-Path $policyDirectory 'IDENTIFIER_POLICY.json'
    $identifier = Read-ConfigurationFile $inputPath
    $inputPath = Resolve-OfflineInputPath $TimePolicyPath
    $time = (Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value
    Assert-OfflineSharedTime $time
    $inputPath = Join-Path $policyDirectory 'SAVE_POLICY.json'
    $save = (Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value
    $timeVersion = Read-SaveVersion $time['timeSchema'] '#/references/time/schema' 'InvalidOfflinePolicy'
    $null = Get-SaveProfileSchema $save $save $numeric @{timeSchema=$timeVersion} $identifier
    $inputPath = Resolve-OfflineInputPath $GraphPath
    $graph = Get-OfflineGraphContract (Read-ConfigurationFile $inputPath) $identifier
    $inputPath = $offlinePath
    $model = Get-OfflinePolicyStructure $policy $numeric $time $identifier $save $graph
    $policyVersion = $document.SourceVersion
    $initial = [pscustomobject]@{Source=$policy['configuration']['initialProductRequest']['source']; Requested=$policy['configuration']['initialProductRequest']['requested']}
    $missing = [pscustomobject]@{Source=$policy['configuration']['missingFeatureRequest']['source']; Requested=$policy['configuration']['missingFeatureRequest']['requested']}
    $rate = Convert-OfflineRatio $model.Rate
    if ($null -ne $model.CapSeconds) { $seconds = Convert-OfflineRatio $model.CapSeconds }
    $capOmitted = $true
    if ($PSBoundParameters.ContainsKey('AvailabilityEvidencePath') -and !$PSBoundParameters.ContainsKey('DefinitionPath')) {
        Stop-SaveOfflineInput 'InvalidOfflinePolicy' '#/request/definitionPath'
    }
    if ($PSBoundParameters.ContainsKey('DefinitionPath')) {
        $definitionFile = Resolve-OfflineInputPath $DefinitionPath
        $inputPath = $definitionFile
        $definition = Read-ConfigurationFile $inputPath
        $evidence = $null
        if ($PSBoundParameters.ContainsKey('AvailabilityEvidencePath')) {
            $inputPath = Resolve-OfflineInputPath $AvailabilityEvidencePath
            $evidence = (Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value
            Assert-SaveObject $evidence '#/availabilityEvidence' 'InvalidOfflinePolicy'
        }
        $admission = Get-OfflineAdmission $definition $evidence $graph $identifier
    }
} catch {
    $failure = $_.Exception
    while ($null -ne $failure.InnerException -and !$failure.Data.Contains('Code')) { $failure = $failure.InnerException }
    $code = if ($failure.Data['Code']) { $failure.Data['Code'] } else { 'OfflinePolicyToolFailure' }
    $field = $failure.Data['Field']
    if ($definitionFile -and ([string]$field).StartsWith('definition', [StringComparison]::Ordinal)) { $inputPath = $definitionFile }
    $errorResult = [pscustomobject]@{
        Code=$code; Field=$field; Limit=$failure.Data['Limit']; Offset=$failure.Data['Offset']; OffsetUnit=$failure.Data['OffsetUnit']
        InputPath=$(if ($failure.Data['InputPath']) { $failure.Data['InputPath'] } else { $inputPath })
        Message=$failure.Message
    }
}

$status = if ($null -eq $errorResult) { 'ProfileStructureValidated' } else { 'Failed' }
[pscustomobject]@{
    Status=$status; ProfileVersion=$policyVersion; InitialProductRequest=$initial; MissingFeatureRequest=$missing
    Rate=$rate; CapMode=$model.CapMode; CapSeconds=$seconds; SharedTimeCapUnspecified=$capOmitted
    Admission=$admission; ProductRuntimeEvaluated=$false; PayoutEvaluated=$false
    Errors=@(if ($null -ne $errorResult) { $errorResult })
} | ConvertTo-Json -Depth 7
if ($null -ne $errorResult) { exit 1 }
exit 0
