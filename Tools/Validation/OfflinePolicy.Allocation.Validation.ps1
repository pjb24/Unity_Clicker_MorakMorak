. (Join-Path $PSScriptRoot 'OfflinePolicy.Settlement.Validation.ps1')

function Get-OfflineMeasuredInterval($Interval, $Witness, $Context, $TicksPerSecond, [string]$Field) {
    Assert-SaveWitness $Interval['start'] $Witness['start'] $Context "$Field/start" 'CompatibilityReviewRequired'
    Assert-SaveWitness $Interval['end'] $Witness['end'] $Context "$Field/end" 'CompatibilityReviewRequired'
    $start = $Interval['start']
    $end = $Interval['end']
    if ($null -eq $end) {
        return [pscustomobject]@{ Status='Open'; Duration=$null; Diagnostic=$null }
    }
    if ($start['utcStatus'] -ceq 'Unmeasured' -or $end['utcStatus'] -ceq 'Unmeasured') {
        if ([string]::IsNullOrWhiteSpace($Interval['diagnostic'])) {
            Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/diagnostic"
        }
        return [pscustomobject]@{ Status='Unmeasured'; Duration=$null; Diagnostic=$Interval['diagnostic'] }
    }

    Use-SaveValidationBudget $Context.Budget "$Field/rawDuration" -Operations 1
    $ticks = [Numerics.BigInteger]::Parse($end['utcTicks']) - [Numerics.BigInteger]::Parse($start['utcTicks'])
    $diagnostic = $null
    $status = 'Forward'
    if ($ticks.Sign -lt 0) {
        $ticks = [Numerics.BigInteger]::Zero
        $diagnostic = 'ClockRollback'
        $status = 'Rollback'
    } elseif ($ticks.IsZero) { $status = 'Equal' }
    if (($status -cne 'Forward' -or $Interval['diagnostic'] -ceq 'ClockRollback') -and
        !(Test-SaveOrdinal $Interval['diagnostic'] $diagnostic)) {
        Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/diagnostic"
    }

    $gcd = [Numerics.BigInteger]::GreatestCommonDivisor($ticks,$TicksPerSecond)
    $raw = New-SaveExact ([Numerics.BigInteger]::Divide($ticks,$gcd)) ([Numerics.BigInteger]::Divide($TicksPerSecond,$gcd))
    Assert-SaveExact $Interval['rawDuration'] $raw $Context "$Field/rawDuration" 'InvalidOfflineAllocation'
    [pscustomobject]@{ Status=$status; Duration=$raw; Diagnostic=$diagnostic }
}

function Resolve-OfflineOriginal($Interval, $Witness, $Archives, $Context, [string]$Field) {
    $source = $Interval['policySource']
    $observed = $Witness['policySource']
    if ($null -eq $source -or $null -eq $observed) {
        if ($null -ne $source -or $null -ne $observed) {
            Stop-SaveOfflineInput 'CompatibilityReviewRequired' $Field
        }
        return $null
    }
    Assert-SaveWitness $source $observed $Context $Field 'CompatibilityReviewRequired'
    if (!(Test-SaveOrdinal $source['definitionIdentity'] $Context.OfflineProvenance['definitionIdentity']) -or
        !(Test-SaveOrdinal $source['supportIdentity'] $Context.OfflineProvenance['supportIdentity'])) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' $Field
    }
    $version = $source['offlinePolicyVersion']
    if (!$Archives.ContainsKey($version) -or
        !(Test-SaveOrdinal $source['offlinePolicySchema'].Token $Archives[$version].Schema)) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$Field/offlinePolicyVersion"
    }
    return $Archives[$version]
}

function Add-OfflineExpectedSpan($Plan, $From, $To, [string]$Disposition, $Reason, [string[]]$Targets) {
    $Plan.Add([pscustomobject]@{ From=$From; To=$To; Disposition=$Disposition; Reason=$Reason; Targets=$Targets })
}

function Get-OfflineApprovalPlan($Witness, $Raw, $Original, $Context, [string]$Field, [string]$LedgerField) {
    if ($Witness['eligibility'] -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' "$Field/eligibility" }
    $expected = [Collections.Generic.List[object]]::new()
    $cursor = New-SaveExact
    $approved = New-SaveExact
    $excluded = New-SaveExact
    $held = New-SaveExact
    $paused = New-SaveExact
    $exhausted = $null -ne $Original -and $Original.CapMode -ceq 'Finite' -and $Original.CapSeconds.Numerator.IsZero
    $unresolved = $false
    for ($i=0; $i -lt $Witness['eligibility'].Length; $i++) {
        $path = "$Field/eligibility/$i"
        $record = $Witness['eligibility'][$i]
        Use-SaveValidationBudget $Context.Budget $path
        Assert-OfflineFields $record @('from','to','status','reason','productionIds') $path
        $from = Read-SaveExact $record['from'] $Context "$path/from"
        $to = Read-SaveExact $record['to'] $Context "$path/to"
        if (!(Invoke-SaveExact $from $cursor 'equal' $Context "$path/from") -or
            (Invoke-SaveExact $to $from 'compare' $Context "$path/to") -le 0) {
            Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path
        }
        $cursor = $to
        $width = Invoke-SaveExact $to $from 'subtract' $Context $path
        if ($record['productionIds'] -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' "$path/productionIds" }
        $targets = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($target in $record['productionIds']) {
            Use-SaveValidationBudget $Context.Budget "$path/productionIds"
            if ($target -isnot [string] -or !$Context.SourceIds.Contains($target) -or !$targets.Add($target)) {
                Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/productionIds"
            }
        }
        $status = $record['status']
        $reason = $record['reason']
        if ($status -isnot [string]) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/status" }
        switch -CaseSensitive ($status) {
            'Excluded' {
                if ($reason -cnotin @('GameplayPauseExcluded','HistoricalPolicyBlocked') -or $targets.Count) {
                    Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/reason"
                }
                Add-OfflineExpectedSpan $expected $from $to 'Excluded' $reason @()
                $excluded = Invoke-SaveExact $excluded $width 'add' $Context $path
                if ($reason -ceq 'GameplayPauseExcluded') { $paused = Invoke-SaveExact $paused $width 'add' $Context $path }
            }
            'Held' {
                if ($reason -cnotin @('CompatibilityReviewRequired','CurrentAvailabilityBlocked','UnresolvedEarlierRange','OutcomeUnknown') -or $targets.Count) {
                    Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/reason"
                }
                Add-OfflineExpectedSpan $expected $from $to 'Held' $reason @()
                $held = Invoke-SaveExact $held $width 'add' $Context $path
                $unresolved = $true
            }
            'Eligible' {
                if ($null -ne $reason) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/reason" }
                if ($null -eq $Original) { Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$LedgerField/policySource" }
                if ($unresolved -and !$exhausted) {
                    Add-OfflineExpectedSpan $expected $from $to 'Held' 'UnresolvedEarlierRange' @()
                    $held = Invoke-SaveExact $held $width 'add' $Context $path
                    continue
                }
                $allowance = $width
                if ($Original.CapMode -ceq 'Finite') {
                    $remaining = Invoke-SaveExact $Original.CapSeconds $approved 'subtract' $Context $path
                    if ((Invoke-SaveExact $remaining $width 'compare' $Context $path) -lt 0) { $allowance = $remaining }
                }
                $split = Invoke-SaveExact $from $allowance 'add' $Context $path
                if (!$allowance.Numerator.IsZero) {
                    Add-OfflineExpectedSpan $expected $from $split 'Approved' $null ([string[]]@($targets))
                    $approved = Invoke-SaveExact $approved $allowance 'add' $Context $path
                }
                if ((Invoke-SaveExact $split $to 'compare' $Context $path) -lt 0) {
                    Add-OfflineExpectedSpan $expected $split $to 'Excluded' 'CapExceeded' @()
                    $overflow = Invoke-SaveExact $to $split 'subtract' $Context $path
                    $excluded = Invoke-SaveExact $excluded $overflow 'add' $Context $path
                }
                $exhausted = $Original.CapMode -ceq 'Finite' -and (Invoke-SaveExact $approved $Original.CapSeconds 'equal' $Context $path)
            }
            default { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/status" }
        }
    }
    if (!(Invoke-SaveExact $cursor $Raw 'equal' $Context "$Field/eligibility")) {
        Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/eligibility"
    }
    [pscustomobject]@{ Spans=$expected.ToArray(); Approved=$approved; Excluded=$excluded; Held=$held; Paused=$paused }
}

function Assert-OfflineSavedPartition($Values, $Plan, $Context, [string]$Field) {
    # Walk both partitions on the raw axis. Identical adjacent ranges may have
    # different subdivisions in a capture produced by a retry.
    $index = 0
    $rawCursor = New-SaveExact
    for ($i=0; $i -lt $Values.Length; $i++) {
        $value = $Values[$i]
        $path = "$Field/$i"
        $to = Read-SaveExact $value['rawTo'] $Context "$path/rawTo"
        while ((Invoke-SaveExact $rawCursor $to 'compare' $Context $path) -lt 0) {
            if ($index -ge $Plan.Spans.Length) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path }
            $span = $Plan.Spans[$index]
            $targets = [Collections.Generic.HashSet[string]]::new([string[]]$span.Targets,[StringComparer]::Ordinal)
            if (!(Test-SaveOrdinal $value['disposition'] $span.Disposition) -or
                !(Test-SaveOrdinal $value['reason'] $span.Reason) -or !$targets.SetEquals([string[]]$value['productionIds'])) {
                Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path
            }
            if ((Invoke-SaveExact $to $span.To 'compare' $Context $path) -ge 0) {
                $rawCursor = $span.To
                $index++
            } else { $rawCursor = $to }
        }
    }
    if ($index -ne $Plan.Spans.Length) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' $Field }
}

function Get-OfflineRawCursor($Plan, $Consumed, $Context, [string]$Field) {
    $left = $Consumed
    $cursor = New-SaveExact
    foreach ($span in $Plan.Spans) {
        if ($left.Numerator.IsZero) { break }
        $cursor = $span.To
        if ($span.Disposition -cne 'Approved') { continue }
        $width = Invoke-SaveExact $span.To $span.From 'subtract' $Context $Field
        if ((Invoke-SaveExact $left $width 'compare' $Context $Field) -lt 0) {
            return Invoke-SaveExact $span.From $left 'add' $Context $Field
        }
        $left = Invoke-SaveExact $left $width 'subtract' $Context $Field
    }
    $cursor
}

function Convert-OfflineExactText($Value) {
    if ($null -eq $Value) { return $null }
    $culture = [Globalization.CultureInfo]::InvariantCulture
    $Value.Numerator.ToString($culture) + '/' + $Value.Denominator.ToString($culture)
}

function Invoke-OfflineLedgerValidation($Payload, $Evidence, $Archives, $SaveResult, $Context, $TicksPerSecond) {
    $field = '#/evidence/offline'
    $offline = $Evidence['offline']
    Assert-SaveObject $offline $field 'CompatibilityReviewRequired'
    Assert-SaveFields $offline @('intervals') @('requestState') $field
    if ($offline['intervals'] -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' "$field/intervals" }
    $saved = $Payload['ledger']['intervals']
    if ($offline['intervals'].Length -ne $saved.Length) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' '#/payload/ledger/intervals'
    }
    $Context.OfflineProvenance = $Evidence['source']['provenance']
    $receipts = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    for ($i=0; $i -lt $Payload['ledger']['receipts'].Length; $i++) {
        $row = $Payload['ledger']['receipts'][$i]
        $ordinal = $row['span']['intervalOrdinal']
        if (!$receipts.ContainsKey($ordinal)) { $receipts.Add($ordinal,[Collections.Generic.List[object]]::new()) }
        $receipts[$ordinal].Add([pscustomobject]@{Row=$row; Field="#/payload/ledger/receipts/$i"})
    }
    $results = [Collections.Generic.List[object]]::new()
    $definitions = Get-SaveRowsById $Evidence['source']['automations'] 'contentId'
    for ($i=0; $i -lt $saved.Length; $i++) {
        $witness = $offline['intervals'][$i]
        $interval = $saved[$i]
        $path = "$field/intervals/$i"
        $ledgerPath = "#/payload/ledger/intervals/$i"
        Assert-OfflineFields $witness @('ordinal','start','end','policySource','eligibility','opening') $path
        if ($witness['ordinal'] -isnot [string] -or !(Test-SaveOrdinal $witness['ordinal'] $interval['ordinal'])) {
            Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$ledgerPath/ordinal"
        }
        $measurement = Get-OfflineMeasuredInterval $interval $witness $Context $TicksPerSecond $ledgerPath
        $original = Resolve-OfflineOriginal $interval $witness $Archives $Context "$ledgerPath/policySource"
        $plan = Get-OfflineApprovalPlan $witness $(if ($null -ne $measurement.Duration) { $measurement.Duration } else { New-SaveExact }) $original $Context $path $ledgerPath
        Assert-OfflineSavedPartition $interval['spans'] $plan $Context "$ledgerPath/spans"
        $consumed = Read-SaveExact $interval['consumed'] $Context "$ledgerPath/consumed"
        $remaining = Invoke-SaveExact $plan.Approved $consumed 'subtract' $Context "$ledgerPath/consumed"
        $rawCursor = Get-OfflineRawCursor $plan $consumed $Context "$ledgerPath/consumed"
        $production = Test-OfflineReceiptProduction $receipts[$interval['ordinal']] $witness['opening'] $definitions $original $plan $consumed $Context "$path/opening"
        $results.Add([pscustomobject]@{
            Ordinal=$interval['ordinal']; Measurement=$measurement.Status; Diagnostic=$measurement.Diagnostic
            Raw=(Convert-OfflineExactText $measurement.Duration); Approved=(Convert-OfflineExactText $plan.Approved)
            Excluded=(Convert-OfflineExactText $plan.Excluded); Paused=(Convert-OfflineExactText $plan.Paused); Held=(Convert-OfflineExactText $plan.Held)
            Consumed=(Convert-OfflineExactText $consumed); Remaining=(Convert-OfflineExactText $remaining)
            ConsumedRawPosition=(Convert-OfflineExactText $rawCursor); Production=$production
        })
    }
    $decision = $SaveResult.Request
    if ($offline.ContainsKey('requestState')) {
        $state = $offline['requestState']
        if ($state -isnot [string] -or $state -cnotin @('Ready','CurrentAvailabilityBlocked','ProcessingFailed') -or $null -eq $decision) {
            Stop-SaveOfflineInput 'InvalidShape' "$field/requestState"
        }
        if ($decision -ceq 'NextPrefix' -and $state -cne 'Ready') {
            $decision = if ($state -ceq 'CurrentAvailabilityBlocked') { 'Held' } else { 'ApprovedUnconsumed' }
        }
    }
    [pscustomobject]@{ Intervals=$results.ToArray(); Request=$decision }
}
