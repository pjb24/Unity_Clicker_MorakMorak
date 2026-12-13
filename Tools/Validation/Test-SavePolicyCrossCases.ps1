param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [switch]$OfflineLedger,
    [switch]$JsonReport,
    [string[]]$CaseIds,
    [scriptblock]$InvokeChecker
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SavePolicy.Validation.ps1')
. (Join-Path $PSScriptRoot 'SavePolicy.CrossValidation.ps1')
$root = [IO.Path]::GetFullPath($ProjectRoot)
$checker = Join-Path $PSScriptRoot 'Test-SavePolicy.ps1'
$fixtures = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Fixtures/SavePolicyCases.json'))
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$folder = Join-Path ([IO.Path]::GetTempPath()) ('MorakMorak-SaveCross-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($folder)
$progressPath = Join-Path $folder 'progress.json'
$evidencePath = Join-Path $folder 'evidence.json'
$archivePath = Join-Path $folder 'archive.json'
$laterArchivePath = Join-Path $folder 'later-profile.json'
$passed = 0
$passedIds = [Collections.Generic.List[string]]::new()

function New-CaseRatio([string]$Numerator, [string]$Denominator = '1') {
    [ordered]@{ numericSchema=1; numerator=$Numerator; denominator=$Denominator }
}

function New-CaseCurrent($Progress) {
    $ledger = $Progress.payload.ledger
    [ordered]@{
        status='Valid'; gameId=$Progress.gameId; slotId=$Progress.slotId
        lineageId=$ledger.lineageId; generationId=$ledger.generationId
        sequence=$ledger.generationSequence; version=$null
    }
}

function New-CaseBoundary([string]$Id, [string]$Generation, [string]$Ticks, [string]$Role) {
    [ordered]@{
        boundaryId=$Id; generationId=$Generation; observationRevision='0'; role=$Role
        utcStatus='Measured'; utcTicks=$Ticks; diagnostic=$null; paused=$false
    }
}

function New-CaseModel([string]$Mode) {
    $base = $fixtures | ConvertFrom-Json
    $progress = $base.progress
    $p = $progress.payload
    $ledger = $p.ledger
    $first = $ledger.generationId
    $backup = @{ status='Absent' }
    $genesis = [ordered]@{ generationId=$first; sequence='1'; parentGenerationId=$null }
    $generations = @($genesis)

    if ($Mode -cin @('L','R')) {
        $backup = New-CaseCurrent $progress
        $backup.version = 'AQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA='
        $current = '33333333333333333333333333333333'
        $ledger.generationId = $current
        $ledger.generationSequence = '2'
        $ledger.parentGenerationId = $first
        $ledger.priorGenerations = @($genesis)
        $ledger.nextIntervalOrdinal = '2'
        $generations += [ordered]@{ generationId=$current; sequence='2'; parentGenerationId=$first }
        $start = New-CaseBoundary ('4'*32) $first '0' 'Suspend'
        $end = New-CaseBoundary ('5'*32) $current '40000000' 'Resume'
        $targets = @('automation-0001')
        $delta = [ordered]@{ contentId='automation-0001'; completedUnitCycles='1'; produced=(New-CaseRatio '1' '2') }
        $approved = [ordered]@{
            rawFrom=(New-CaseRatio '0'); rawTo=(New-CaseRatio '4'); disposition='Approved'; reason=$null; productionIds=$targets
        }
        $ledger.intervals = @([ordered]@{
            ordinal='1'; start=$start; end=$end; diagnostic=$null; rawDuration=(New-CaseRatio '4')
            policySource=[ordered]@{
                definitionIdentity=$p.provenance.definitionIdentity; supportIdentity=$p.provenance.supportIdentity
                offlinePolicySchema=1; offlinePolicyVersion=$p.provenance.policySourceVersion
            }
            spans=@($approved); consumed=(New-CaseRatio '2')
        })
        $ledger.receipts = @([ordered]@{
            span=[ordered]@{ intervalOrdinal='1'; from=(New-CaseRatio '0'); to=(New-CaseRatio '2') }
            generationId=$current; gameplayRevision='0'; automationDeltas=@($delta)
        })
        $p.state.balance = New-CaseRatio '1' '2'
        $p.facts.automations[0].produced = New-CaseRatio '1' '2'
        $p.facts.automations[0].completedUnitCycles = '1'
        $p.facts.productionAcquired = New-CaseRatio '1' '2'
        $p.facts.totalAcquired = New-CaseRatio '1' '2'
        $p.time.activePlay = New-CaseRatio '4'
        $p.time.simulation = New-CaseRatio '6'
        $p.time.pending = @([ordered]@{
            receipt='1'; route='OfflineAccepted'; duration=(New-CaseRatio '2'); productionIds=$targets
            context=[ordered]@{ definitionIdentity=$p.provenance.definitionIdentity; revision='0' }
            offlineSpan=[ordered]@{ intervalOrdinal='1'; from=(New-CaseRatio '2'); to=(New-CaseRatio '4') }
        })
        if ($Mode -ceq 'R') {
            # The summarized original is fully settled: two paid seconds and
            # a final exclusion accounting for the other two.
            $ledger.checkpoint.retiredThroughIntervalOrdinal = '1'
            $ledger.checkpoint.consumedOfflineSeconds = New-CaseRatio '2'
            $ledger.checkpoint.automationTotals = @($delta)
            $ledger.intervals = @()
            $ledger.receipts = @()
            $p.time.pending = @()
            $p.time.lastCompletedReceipt = '1'
        }
    }
    $storage = [ordered]@{
        stable=$true; outcomeUnknown=$false; unresolvedEvidence=$false
        entriesExamined='3'; fileCount='3'; readWriteBytes='200000'
        current=(New-CaseCurrent $progress); backup=$backup
        temporaries=@(); generations=$generations
    }
    $evidence = [ordered]@{
        source=$base.crossSource; storage=$storage; checkpoint=$ledger.checkpoint; settlements=$ledger.receipts
        retiredBoundaries=[ordered]@{ '1'=('4'*32) }
    }
    # Freeze the observations before mutating any isolated progress record.
    $evidence = ($evidence | ConvertTo-Json -Depth 45 -Compress) | ConvertFrom-Json
    $progress = ($progress | ConvertTo-Json -Depth 45 -Compress) | ConvertFrom-Json
    [pscustomobject]@{ Progress=$progress; Evidence=$evidence }
}

function Set-CrossCaseField($Document, [string]$Field, $Value) {
    $parts = $Field.TrimStart('#','/').Split('/')
    for ($i = 0; $i -lt $parts.Length - 1; $i++) {
        $part = $parts[$i]
        $Document = if ($Document -is [array]) { ,$Document[[int]$part] } else { ,$Document.$part }
    }
    $name = $parts[-1]
    $Document | Add-Member -MemberType NoteProperty -Name $name -Value $Value -Force
}

function Get-CaseHash([string]$Path) {
    [Convert]::ToBase64String([byte[]]((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -split '(..)' |
        Where-Object { $_ } | ForEach-Object { [Convert]::ToByte($_,16) }))
}

try {
    $fixture = $fixtures | ConvertFrom-Json
    $cases = $fixture.crossCases
    if ($OfflineLedger) {
        . (Join-Path $PSScriptRoot 'OfflinePolicyCaseFixtures.ps1')
        $offlineFixture = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Fixtures/OfflinePolicyCases.json')) | ConvertFrom-Json
        $archiveText = [IO.File]::ReadAllText((Join-Path $root 'AI/00_Project/OFFLINE_POLICY.json'))
        $cases = $offlineFixture.ledgerCases
        if (!$cases.Count) { throw 'Missing offline ledger cases' }
    }
    if ($CaseIds) {
        $allCases = $cases
        $cases = foreach ($id in $CaseIds) {
            $match = @($allCases | Where-Object { $_.id -ceq $id })
            if ($match.Count -ne 1) { throw "Case ID must select exactly one case: $id" }
            $match[0]
        }
    }
    foreach ($case in $cases) {
        $mode = if ($OfflineLedger) { 'L' } else { $case.mode }
        $model = New-CaseModel $mode
        $options = @{}
        $archiveHash = $null
        $laterArchiveHash = $null
        if ($OfflineLedger) {
            Write-OfflineArchiveFixture $case $archiveText $archivePath $utf8
            New-OfflineFixtureProgress $case $model (Get-CaseHash $archivePath)
            if ($case.archivedTamper) { [IO.File]::AppendAllText($archivePath,' ',$utf8) }
            if (!$case.omitArchive) { $options.OfflinePolicyPaths = @($archivePath) }
            if ($case.alsoCurrentProfile) {
                [IO.File]::WriteAllText($laterArchivePath,$archiveText,$utf8)
                $laterArchiveHash = Get-CaseHash $laterArchivePath
                $options.OfflinePolicyPaths = @($laterArchivePath,$archivePath)
            }
            $archiveHash = Get-CaseHash $archivePath
        }
        foreach ($change in $case.changes) {
            $value = $change.value
            switch ($change.valueFrom) {
                'retiredReceipt' { $value = (New-CaseModel 'L').Evidence.settlements }
                'currentAsBackup' { $value = $model.Evidence.storage.current.PSObject.Copy() }
                'overHistoryLimit' { $value = @((New-CaseModel 'L').Progress.payload.ledger.intervals[0]) * 257 }
            }
            Set-CrossCaseField $model.($change.document) $change.field $value
        }
        $json = $model.Progress | ConvertTo-Json -Depth 45 -Compress
        if ($case.bom) { $json = [string][char]0xfeff + $json }
        [IO.File]::WriteAllBytes($progressPath, $utf8.GetBytes($json))
        $progressHash = Get-CaseHash $progressPath
        if (!$case.wrongVersion) {
            foreach ($role in @('current','backup')) {
                $candidate = $model.Evidence.storage.$role
                if ($candidate.status -ceq 'Valid' -and !$candidate.version) { $candidate.version = $progressHash }
            }
        } else {
            $model.Evidence.storage.current.version = 'AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA='
        }
        [IO.File]::WriteAllText($evidencePath, ($model.Evidence | ConvertTo-Json -Depth 45 -Compress), $utf8)
        $evidenceHash = Get-CaseHash $evidencePath
        $arguments = @{
            ProjectRoot=$root; ProgressPath=$progressPath; ExpectedGameId=$fixture.gameId
            ExpectedSlotId=$fixture.slotId; EvidencePath=$evidencePath
        }
        foreach ($name in $options.Keys) { $arguments.Add($name,$options[$name]) }
        if ($InvokeChecker) {
            $invocation = & $InvokeChecker $checker $arguments $case.id
            $exit = $invocation.ExitCode
            $result = $invocation.Report
            $report = $result | ConvertTo-Json -Depth 10 -Compress
        } else {
            $report = & $checker @arguments
            $exit = $LASTEXITCODE
            $result = ($report -join [Environment]::NewLine) | ConvertFrom-Json
        }
        if ($exit -ne $case.exit -or $result.RestoreEvaluated -ne $false -or $progressHash -cne (Get-CaseHash $progressPath) -or
            $evidenceHash -cne (Get-CaseHash $evidencePath) -or
            ($OfflineLedger -and $archiveHash -cne (Get-CaseHash $archivePath)) -or
            ($laterArchiveHash -and $laterArchiveHash -cne (Get-CaseHash $laterArchivePath))) {
            throw "Unexpected exit or byte change for $($case.id): $report"
        }
        if ($case.exit -eq 0) {
            if ($result.Status -cne 'ProgressCrossValidated' -or $result.RecoveryDecision -cne $case.recovery -or
                $result.SettlementDecision -cne $case.decision -or ($case.decision -and $result.AdditionalConsumedSeconds -cne '0')) {
                throw "Unexpected result for $($case.id): $report"
            }
            if ($OfflineLedger) { Assert-OfflineFixtureReport $case $result }
        } else {
            $path = if ($case.field.StartsWith('#/evidence/')) { $evidencePath } else { $progressPath }
            if ($result.Status -cne 'Failed' -or $null -ne $result.RecoveryDecision -or $null -ne $result.SettlementDecision -or
                $null -ne $result.OfflineIntervals -or $null -ne $result.AdditionalConsumedSeconds -or
                $result.Errors.Count -ne 1 -or $result.Errors[0].Code -cne $case.code -or
                $result.Errors[0].Field -cne $case.field -or $result.Errors[0].InputPath -cne $path -or
                ($case.limit -and $result.Errors[0].Limit -cne $case.limit)) {
                throw "Unexpected diagnostic for $($case.id): $report"
            }
        }
        $passed++
        $passedIds.Add($case.id)
    }
}
finally {
    [IO.File]::Delete($progressPath)
    [IO.File]::Delete($evidencePath)
    [IO.File]::Delete($archivePath)
    [IO.File]::Delete($laterArchivePath)
    [IO.Directory]::Delete($folder)
}

if ($OfflineLedger -or $CaseIds) {
    if ($JsonReport) {
        [pscustomobject]@{Cases=$passed; CaseIds=$passedIds.ToArray(); BudgetBoundaries=0; Errors=@()} | ConvertTo-Json -Depth 4
    } elseif ($OfflineLedger) {
        Write-Output "Save/offline ledger: $passed isolated CLI cases passed."
    } else {
        Write-Output "Save cross-validation: $passed isolated CLI cases passed."
    }
    return
}

$field = '#/budget'
$budget = @{ Visits=0; Operations=0; BatchOperations=0; MaxVisits=4; MaxOperations=4; MaxBatch=2 }
Use-SaveValidationBudget $budget $field -Operations 2
Use-SaveValidationBudget $budget $field -Operations 1
if ($budget.Operations -ne 3) { throw 'Expected one operation below the cumulative budget' }
Use-SaveValidationBudget $budget $field -Operations 1
if ($budget.BatchOperations -ne 2 -or $budget.Operations -ne 4) { throw 'Validation batch reset lost the cumulative count' }
try {
    Use-SaveValidationBudget $budget $field -Operations 1
    throw 'Cumulative validation budget overrun accepted'
} catch {
    if ($_.Exception.Data['Code'] -cne 'SaveValidationBudgetExceeded' -or
        $_.Exception.Data['Limit'] -cne 'maxNumericPrimitiveOperationsAcrossBatches') { throw }
}
$budget = @{ Visits=0; Operations=0; BatchOperations=0; MaxVisits=2; MaxOperations=4; MaxBatch=2 }
Use-SaveValidationBudget $budget $field
Use-SaveValidationBudget $budget $field
try {
    Use-SaveValidationBudget $budget $field
    throw 'Validation visit budget overrun accepted'
} catch {
    if ($_.Exception.Data['Code'] -cne 'SaveValidationBudgetExceeded' -or
        $_.Exception.Data['Limit'] -cne 'maxStructuralAndReferenceVisits') { throw }
}

$budget = @{ Visits=0; Operations=0; BatchOperations=0; MaxVisits=4; MaxOperations=10; MaxBatch=2 }
Use-SaveValidationBudget $budget $field -Operations 1
Use-SaveValidationBudget $budget $field -Operations 1
try {
    Use-SaveValidationBudget $budget $field -Operations 3
    throw 'Primitive batch overrun accepted'
} catch {
    if ($_.Exception.Data['Code'] -cne 'SaveValidationBudgetExceeded' -or
        $_.Exception.Data['Limit'] -cne 'maxNumericPrimitiveOperationsPerBatch') { throw }
}

if ($JsonReport) {
    [pscustomobject]@{Cases=$passed; CaseIds=$passedIds.ToArray(); BudgetBoundaries=3; Errors=@()} | ConvertTo-Json -Depth 4
} else {
    Write-Output "Save cross-validation: $passed isolated CLI cases and three budget boundaries passed."
}
