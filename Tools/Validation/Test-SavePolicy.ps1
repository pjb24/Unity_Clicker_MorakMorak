param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$PolicyPath = 'AI/00_Project/SAVE_POLICY.json',
    [string]$ProgressPath,
    [string]$ExpectedGameId,
    [string]$ExpectedSlotId,
    [string]$EvidencePath,
    [string[]]$OfflinePolicyPaths
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SavePolicy.Validation.ps1')
. (Join-Path $PSScriptRoot 'SavePolicy.CrossValidation.ps1')
$root = [IO.Path]::GetFullPath($ProjectRoot)
$policyDirectory = Join-Path $root 'AI/00_Project'
$authoredPath = Join-Path $policyDirectory 'SAVE_POLICY.json'

function Resolve-SaveInputPath([string]$Path) {
    if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
    [IO.Path]::GetFullPath((Join-Path $root $Path))
}

$status = 'ProfileStructureValidated'
$errorResult = $null
$crossResult = $null
$offlineResult = $null
$additionalConsumed = $null
$inputPath = $authoredPath
try {
    $baseline = (Read-SaveOfflineJson $authoredPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value
    $inputPath = Resolve-SaveInputPath $PolicyPath
    $profile = if (Test-SaveOrdinal $inputPath $authoredPath) { $baseline }
        else { (Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value }
    $numeric = Read-ConfigurationFile (Join-Path $policyDirectory 'NUMERIC_POLICY.json')
    $time = Read-ConfigurationFile (Join-Path $policyDirectory 'TIME_POLICY.json')
    $identifier = Read-ConfigurationFile (Join-Path $policyDirectory 'IDENTIFIER_POLICY.json')
    $schema = Get-SaveProfileSchema $profile $baseline $numeric $time $identifier
    $crossCheck = $PSBoundParameters.ContainsKey('EvidencePath')
    $archivesRequested = $PSBoundParameters.ContainsKey('OfflinePolicyPaths')
    if ($archivesRequested -and !$crossCheck) {
        Stop-SaveOfflineInput 'MissingField' '#/request/evidencePath'
    }
    if ($crossCheck -and !$PSBoundParameters.ContainsKey('ProgressPath')) {
        Stop-SaveOfflineInput 'MissingField' '#/request/progressPath'
    }
    if ($PSBoundParameters.ContainsKey('ProgressPath')) {
        $inputPath = Resolve-SaveInputPath $ProgressPath
        $document = Read-SaveOfflineJson $inputPath $saveDocumentLimits.progress 'SaveInputBudgetExceeded' -MeasureSource:$crossCheck
        $progress = $document.Value
        $context = @{ Schema=$schema; Numeric=$numeric; Identifier=$identifier }
        if ($crossCheck) {
            $context.Budget = New-SaveValidationBudget $baseline $numeric
            $context.ProgressVersion = $document.SourceVersion
            $context.ProgressBytes = $document.ByteCount
        }
        Assert-SaveProgressStructure $progress $context $ExpectedGameId $ExpectedSlotId
        $status = 'ProgressStructureValidated'
        if ($crossCheck) {
            $progressInputPath = $inputPath
            $inputPath = Resolve-SaveInputPath $EvidencePath
            $evidence = (Read-SaveOfflineJson $inputPath $saveDocumentLimits.progress 'SaveInputBudgetExceeded').Value
            $evidenceInputPath = $inputPath
            $inputPath = $progressInputPath
            $context.OfflineCheck = $archivesRequested -or
                ($evidence -is [Collections.Generic.Dictionary[string,object]] -and $evidence.ContainsKey('offline'))
            $crossResult = Invoke-SaveCrossValidation $progress $evidence $context $baseline
            if ($context.OfflineCheck) {
                . (Join-Path $PSScriptRoot 'OfflinePolicy.Validation.ps1')
                . (Join-Path $PSScriptRoot 'OfflinePolicy.Allocation.Validation.ps1')
                $inputPath = Join-Path $policyDirectory 'TIME_POLICY.json'
                $timeDocument = (Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded').Value
                Assert-OfflineSharedTime $timeDocument
                $tickUnit = [TimeSpan]::TicksPerSecond.ToString([Globalization.CultureInfo]::InvariantCulture)
                Assert-OfflineDeclaration $timeDocument['utcTicksPerSecond'] $tickUnit '#/references/time/utcTicksPerSecond'
                $ticksPerSecond = [Numerics.BigInteger][TimeSpan]::TicksPerSecond
                $inputPath = Join-Path $root 'Assets/MorakMorak/Configuration/FeatureDependencies.json'
                $graph = Get-OfflineGraphContract (Read-ConfigurationFile $inputPath) $identifier
                $archives = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
                if ($OfflinePolicyPaths.Count -gt [int]$baseline['limits']['ioJob']['maxFilesObserved'].Token) {
                    Stop-SaveOfflineInput 'SaveIoBudgetExceeded' '#/request/offlinePolicyPaths' 'maxFilesObserved'
                }
                foreach ($path in $OfflinePolicyPaths) {
                    $inputPath = Resolve-SaveInputPath $path
                    $archive = Read-SaveOfflineJson $inputPath $saveDocumentLimits.policy 'PolicyInputBudgetExceeded' -MeasureSource
                    if (!$archives.ContainsKey($archive.SourceVersion)) {
                        $model = Get-OfflinePolicyStructure $archive.Value $numeric $timeDocument $identifier $profile $graph
                        $archives.Add($archive.SourceVersion,[pscustomobject]@{
                            Schema=$archive.Value['offlinePolicySchema'].Token; Rate=$model.Rate
                            CapMode=$model.CapMode; CapSeconds=$model.CapSeconds
                        })
                    }
                }
                $inputPath = $progressInputPath
                $offlineResult = Invoke-OfflineLedgerValidation $progress['payload'] $evidence $archives $crossResult $context $ticksPerSecond
                $crossResult.Request = $offlineResult.Request
            }
            if ($crossResult.Request) { $additionalConsumed = '0' }
            $status = 'ProgressCrossValidated'
        }
    }
} catch {
    $status = 'Failed'
    $crossResult = $null
    $offlineResult = $null
    $additionalConsumed = $null
    $failure = $_.Exception
    while ($null -ne $failure.InnerException -and !$failure.Data.Contains('Code')) { $failure = $failure.InnerException }
    $code = if ($failure.Data['Code']) { $failure.Data['Code'] } else { 'SavePolicyToolFailure' }
    if ($evidenceInputPath -and ([string]$failure.Data['Field']).StartsWith('#/evidence', [StringComparison]::Ordinal)) {
        $inputPath = $evidenceInputPath
    }
    $errorResult = [pscustomobject]@{
        Code = $code
        Field = $failure.Data['Field']
        InputPath = if ($failure.Data['InputPath']) { $failure.Data['InputPath'] } else { $inputPath }
        Limit = $failure.Data['Limit']
        Offset = $failure.Data['Offset']
        OffsetUnit = $failure.Data['OffsetUnit']
        Message = $failure.Message
    }
}
[pscustomobject]@{
    Status = $status
    RestoreEvaluated = $false
    RecoveryDecision = $crossResult.Recovery
    SettlementDecision = $crossResult.Request
    OfflineIntervals = $offlineResult.Intervals
    AdditionalConsumedSeconds = $additionalConsumed
    Errors = @(if ($null -ne $errorResult) { $errorResult })
} | ConvertTo-Json -Depth 5
if ($null -ne $errorResult) { exit 1 }
exit 0
