function Get-SaveRecoveryDecision($Progress, $Storage, $Profile, $Context) {
    $field = '#/evidence/storage'
    Assert-SaveObject $Storage $field
    Assert-SaveFields $Storage @('stable','outcomeUnknown','unresolvedEvidence','entriesExamined','fileCount',
        'readWriteBytes','current','backup','temporaries','generations') @() $field
    foreach ($flag in @('stable','outcomeUnknown','unresolvedEvidence')) {
        if ($Storage[$flag] -isnot [bool]) { Stop-SaveOfflineInput 'InvalidShape' "$field/$flag" }
    }
    $limits = $Profile['limits']['ioJob']
    $measurements = @{ entriesExamined='maxDirectoryEntriesExamined'; fileCount='maxFilesObserved'; readWriteBytes='maxReadWriteBytes' }
    foreach ($name in $measurements.Keys) {
        $value = Read-SaveOfflineDecimal $Storage[$name] 19 "$field/$name" 'InvalidCount'
        if ($value -gt [long]$limits[$measurements[$name]].Token) {
            Stop-SaveOfflineInput 'SaveIoBudgetExceeded' "$field/$name" $measurements[$name]
        }
    }
    if ($Storage['temporaries'] -isnot [array] -or $Storage['generations'] -isnot [array]) {
        Stop-SaveOfflineInput 'InvalidShape' $field
    }
    $current = $Storage['current']
    $backup = $Storage['backup']
    foreach ($role in @('current','backup')) {
        $observation = $Storage[$role]
        Assert-SaveObject $observation "$field/$role"
        $status = $observation['status']
        if ($status -isnot [string] -or [Array]::IndexOf([string[]]@('Absent','Valid','Corrupt','Unverified'), $status) -lt 0) {
            Stop-SaveOfflineInput 'InvalidShape' "$field/$role/status"
        }
        if ($status -ceq 'Valid') {
            Assert-SaveFields $observation @('status','gameId','slotId','lineageId','generationId','sequence','version') @() "$field/$role"
            $null = Assert-ConfigurationId $observation['gameId'] 'game' "$field/$role/gameId" $Context.Identifier
            $null = Assert-ConfigurationId $observation['slotId'] 'slot' "$field/$role/slotId" $Context.Identifier
            foreach ($id in @('lineageId','generationId')) {
                Assert-SaveValue $observation[$id] 'OpaqueId' $Context "$field/$role/$id"
            }
            Assert-SaveValue $observation['sequence'] 'PositiveInt64' $Context "$field/$role/sequence"
            Assert-SaveValue $observation['version'] 'HashBase64' $Context "$field/$role/version"
        } else {
            Assert-SaveFields $observation @('status') @() "$field/$role"
        }
    }
    $candidates = @($current,$backup)
    $candidates += $Storage['temporaries']
    $observed = 0
    foreach ($candidate in $candidates) {
        Use-SaveValidationBudget $Context.Budget $field
        if ($candidate -isnot [Collections.Generic.Dictionary[string,object]]) {
            Stop-SaveOfflineInput 'InvalidShape' "$field/temporaries"
        }
        if ($candidate['status'] -ceq 'Unverified') { return 'RecoveryHeld' }
        if ($candidate['status'] -cne 'Absent') { $observed++ }
    }
    foreach ($temporary in $Storage['temporaries']) {
        Assert-SaveFields $temporary @('status') @() "$field/temporaries"
        if ($temporary['status'] -cnotin @('Valid','Corrupt','Unverified')) {
            Stop-SaveOfflineInput 'InvalidShape' "$field/temporaries/status"
        }
    }
    if ([long]$Storage['fileCount'] -lt $observed -or [long]$Storage['entriesExamined'] -lt $observed -or
        [long]$Storage['readWriteBytes'] -lt $Context.ProgressBytes) {
        Stop-SaveOfflineInput 'InvalidShape' $field
    }
    if (!$Storage['stable'] -or $Storage['outcomeUnknown'] -or $Storage['unresolvedEvidence']) { return 'RecoveryHeld' }
    $ledger = $Progress['payload']['ledger']
    $selected = if ($current['status'] -ceq 'Valid') { $current } else { $backup }
    if ($selected['status'] -cne 'Valid' -or !(Test-SaveOrdinal $selected['gameId'] $Progress['gameId']) -or
        !(Test-SaveOrdinal $selected['slotId'] $Progress['slotId']) -or
        !(Test-SaveOrdinal $selected['lineageId'] $ledger['lineageId']) -or
        !(Test-SaveOrdinal $selected['generationId'] $ledger['generationId']) -or $selected['sequence'] -cne $ledger['generationSequence'] -or
        !(Test-SaveOrdinal $selected['version'] $Context.ProgressVersion)) { return 'RecoveryHeld' }
    if ($current['status'] -ceq 'Valid') {
        if ($backup['status'] -ceq 'Valid') {
            if (!(Test-SaveOrdinal $backup['gameId'] $current['gameId']) -or !(Test-SaveOrdinal $backup['slotId'] $current['slotId']) -or
                !(Test-SaveOrdinal $backup['lineageId'] $current['lineageId'])) { return 'RecoveryHeld' }
            $sameBytes = Test-SaveOrdinal $backup['version'] $current['version']
            if ($sameBytes) {
                if (!(Test-SaveOrdinal $backup['generationId'] $current['generationId']) -or
                    $backup['sequence'] -cne $current['sequence']) { return 'RecoveryHeld' }
            } elseif (!(Test-SaveOrdinal $backup['generationId'] $ledger['parentGenerationId']) -or
                ([Numerics.BigInteger]::Parse($backup['sequence']) + 1) -ne [Numerics.BigInteger]::Parse($current['sequence'])) {
                return 'RecoveryHeld'
            }
        }
        if ($backup['status'] -ceq 'Corrupt' -or $Storage['temporaries'].Length) {
            return 'CurrentCandidateMaintenanceHeld'
        }
        return 'CurrentCandidate'
    }
    return 'ExplicitBackupCandidate'
}

function Get-SaveGenerationIndex($Ledger, $Storage, $Context) {
    $field = '#/payload/ledger'
    $chain = [Collections.Generic.List[object]]::new()
    $anchor = $Ledger['checkpoint']['generationAnchor']
    if ($null -ne $anchor) { $chain.Add($anchor) }
    foreach ($link in $Ledger['priorGenerations']) { $chain.Add($link) }
    $current = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    $current.Add('generationId',$Ledger['generationId'])
    $current.Add('parentGenerationId',$Ledger['parentGenerationId'])
    $current.Add('sequence',$Ledger['generationSequence'])
    $chain.Add($current)
    $index = [Collections.Generic.Dictionary[string,long]]::new([StringComparer]::Ordinal)
    $previous = $null
    foreach ($generation in $chain) {
        Use-SaveValidationBudget $Context.Budget "$field/priorGenerations"
        $sequence = [long]$generation['sequence']
        if (($null -eq $generation['parentGenerationId']) -ne ($sequence -eq 1) -or
            $index.ContainsKey($generation['generationId']) -or
            ($null -ne $previous -and ($sequence - 1 -ne [long]$previous['sequence'] -or
                !(Test-SaveOrdinal $generation['parentGenerationId'] $previous['generationId']))) -or
            ($null -eq $previous -and $null -eq $anchor -and $sequence -ne 1)) {
            Stop-SaveOfflineInput 'InconsistentSaveHistory' "$field/priorGenerations"
        }
        $index.Add($generation['generationId'], $sequence)
        $previous = $generation
    }
    if ($null -ne $anchor -and !$Ledger['priorGenerations'].Length) {
        Stop-SaveOfflineInput 'InconsistentSaveHistory' "$field/priorGenerations"
    }
    Assert-SaveWitness $chain.ToArray() $Storage['generations'] $Context "$field/priorGenerations" 'CompatibilityReviewRequired'
    return ,$index
}

function Add-SaveProductionTotals($Totals, $Rows, $Context, [string]$Field) {
    $item = 0
    foreach ($row in $Rows) {
        $path = "$Field/$item"
        Use-SaveValidationBudget $Context.Budget $path -Operations 1
        $item++
        $id = $row['contentId']
        $amount = Read-SaveExact $row['produced'] $Context "$path/produced"
        $cycles = [Numerics.BigInteger]::Parse($row['completedUnitCycles'])
        if ($Totals.ContainsKey($id)) {
            $cycles += $Totals[$id].Cycles
            $amount = Invoke-SaveExact $Totals[$id].Amount $amount 'add' $Context "$path/produced"
        }
        $Totals[$id] = @{ Cycles=$cycles; Amount=$amount }
    }
}

function Get-SaveInterval($Value, $Generations, $Context, [string]$Field) {
    $start = $Value['start']
    $end = $Value['end']
    foreach ($name in @('start','end')) {
        $boundary = $Value[$name]
        if ($null -ne $boundary -and (!$Generations.ContainsKey($boundary['generationId']) -or
            (Test-SaveOrdinal $boundary['generationId'] $Context.GenerationAnchor))) {
            Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$Field/$name/generationId"
        }
    }
    if ($null -ne $end -and ((Test-SaveOrdinal $start['boundaryId'] $end['boundaryId']) -or
        $Generations[$end['generationId']] -lt $Generations[$start['generationId']] -or
        [long]$end['observationRevision'] -lt [long]$start['observationRevision'])) {
        Stop-SaveOfflineInput 'InconsistentSaveHistory' "$Field/end"
    }
    $measured = $null -ne $end -and $start['utcStatus'] -ceq 'Measured' -and $end['utcStatus'] -ceq 'Measured'
    $raw = New-SaveExact
    if ($measured) {
        if ($null -eq $Value['rawDuration']) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/rawDuration" }
        $raw = Read-SaveExact $Value['rawDuration'] $Context "$Field/rawDuration"
    } elseif ($null -ne $Value['rawDuration'] -or $Value['spans'].Length) {
        Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/rawDuration"
    }
    $approved = New-SaveExact
    $rawCursor = New-SaveExact
    $ranges = [Collections.Generic.List[object]]::new()
    $held = !$measured
    $i = 0
    foreach ($span in $Value['spans']) {
        $path = "$Field/spans/$i"
        $i++
        $from = Read-SaveExact $span['rawFrom'] $Context "$path/rawFrom"
        $to = Read-SaveExact $span['rawTo'] $Context "$path/rawTo"
        if (!(Invoke-SaveExact $from $rawCursor 'equal' $Context "$path/rawFrom") -or
            (Invoke-SaveExact $to $from 'compare' $Context "$path/rawTo") -le 0) {
            Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path
        }
        $rawCursor = $to
        if ($span['disposition'] -ceq 'Approved') {
            if ($held -or $null -eq $Value['policySource'] -or $null -ne $span['reason']) {
                Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path
            }
            $width = Invoke-SaveExact $to $from 'subtract' $Context $path
            $next = Invoke-SaveExact $approved $width 'add' $Context $path
            $targets = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            foreach ($id in $span['productionIds']) {
                Use-SaveValidationBudget $Context.Budget "$path/productionIds"
                if (!$Context.SourceIds.Contains($id)) { Stop-SaveOfflineInput 'UnknownContentReference' "$path/productionIds" }
                $null = $targets.Add($id)
            }
            $ranges.Add(@{ From=$approved; To=$next; Targets=$targets })
            $approved = $next
        } else {
            if ($null -eq $span['reason'] -or $span['productionIds'].Length) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' $path }
            if ($span['disposition'] -ceq 'Held') { $held = $true }
        }
    }
    if (!(Invoke-SaveExact $rawCursor $raw 'equal' $Context "$Field/spans")) {
        Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$Field/spans"
    }
    $consumed = Read-SaveExact $Value['consumed'] $Context "$Field/consumed"
    if ((Invoke-SaveExact $consumed $approved 'compare' $Context "$Field/consumed") -gt 0) {
        $code = if ($Context.OfflineCheck) { 'OutOfOrder' } else { 'InvalidOfflineAllocation' }
        Stop-SaveOfflineInput $code "$Field/consumed"
    }
    @{
        Boundary=$start['boundaryId']; End=$end; Approved=$approved; Ranges=$ranges; Held=$held
        Consumed=$consumed; ReceiptCursor=(New-SaveExact); QueueCursor=$consumed
        ReceiptRangeIndex=0; QueueRangeIndex=0
        Receipts=[Collections.Generic.List[object]]::new(); HasQueue=$false; Field=$Field
    }
}

function Find-SaveApprovedRange($Interval, $From, $To, [string]$Cursor, $Context, [string]$Field, [string]$Code) {
    for ($index = [int]$Interval[$Cursor]; $index -lt $Interval.Ranges.Count; $index++) {
        $range = $Interval.Ranges[$index]
        if ((Invoke-SaveExact $From $range.To 'compare' $Context $Field) -ge 0) { continue }
        if ((Invoke-SaveExact $From $range.From 'compare' $Context $Field) -ge 0 -and
            (Invoke-SaveExact $To $range.To 'compare' $Context $Field) -le 0 -and
            (Invoke-SaveExact $From $To 'compare' $Context $Field) -lt 0) {
            $Interval[$Cursor] = $index
            return $range
        }
        break
    }
    Stop-SaveOfflineInput $Code $Field
}

function Add-SaveLedgerReceipts($Receipts, $Intervals, $Generations, $Retired, $Capture, $Totals, $Context) {
    $total = New-SaveExact
    $previousOrdinal = 0L
    $previousGeneration = 0L
    $previousRevision = 0L
    for ($index = 0; $index -lt $Receipts.Length; $index++) {
        $receipt = $Receipts[$index]
        $path = "#/payload/ledger/receipts/$index"
        Use-SaveValidationBudget $Context.Budget $path -Visits 2
        $span = $receipt['span']
        $ordinal = [long]$span['intervalOrdinal']
        if ($ordinal -le $Retired -or !$Intervals.ContainsKey($ordinal)) {
            Stop-SaveOfflineInput 'InconsistentSaveHistory' "$path/span/intervalOrdinal"
        }
        $interval = $Intervals[$ordinal]
        $generation = $receipt['generationId']
        $revision = [long]$receipt['gameplayRevision']
        if (!$Generations.ContainsKey($generation) -or $null -eq $interval.End -or
            (Test-SaveOrdinal $generation $Context.GenerationAnchor) -or
            $Generations[$generation] -lt $Generations[$interval.End['generationId']] -or
            $Generations[$generation] -lt $previousGeneration) {
            Stop-SaveOfflineInput 'InconsistentSaveHistory' "$path/generationId"
        }
        if ($revision -lt $previousRevision -or $revision -gt [long]$Capture['gameplayRevision']) {
            Stop-SaveOfflineInput 'InconsistentSaveHistory' "$path/gameplayRevision"
        }
        $from = Read-SaveExact $span['from'] $Context "$path/span/from"
        $to = Read-SaveExact $span['to'] $Context "$path/span/to"
        if ($ordinal -lt $previousOrdinal -or !(Invoke-SaveExact $from $interval.ReceiptCursor 'equal' $Context "$path/span/from")) {
            Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/span/from"
        }
        $range = Find-SaveApprovedRange $interval $from $to 'ReceiptRangeIndex' $Context "$path/span" 'InvalidOfflineAllocation'
        foreach ($delta in $receipt['automationDeltas']) {
            if (!$range.Targets.Contains($delta['contentId'])) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/automationDeltas" }
        }
        $width = Invoke-SaveExact $to $from 'subtract' $Context "$path/span"
        $total = Invoke-SaveExact $total $width 'add' $Context $path
        $interval.ReceiptCursor = $to
        $interval.Receipts.Add(@{ From=$from; To=$to; GenerationId=$generation })
        $previousOrdinal = $ordinal
        $previousGeneration = $Generations[$generation]
        $previousRevision = $revision
        Add-SaveProductionTotals $Totals $receipt['automationDeltas'] $Context "$path/automationDeltas"
    }
    $total
}

function Assert-SaveOfflineQueue($Time, $Intervals, $Retired, $Context) {
    $previousOrdinal = 0L
    for ($index = 0; $index -lt $Time['pending'].Length; $index++) {
        $pending = $Time['pending'][$index]
        $span = $pending['offlineSpan']
        if ($null -eq $span) { continue }
        $path = "#/payload/time/pending/$index/offlineSpan"
        $ordinal = [long]$span['intervalOrdinal']
        Use-SaveValidationBudget $Context.Budget $path
        if ($ordinal -le $Retired) { Stop-SaveOfflineInput 'InconsistentSaveHistory' "$path/intervalOrdinal" }
        if ($ordinal -lt $previousOrdinal -or !$Intervals.ContainsKey($ordinal)) {
            Stop-SaveOfflineInput 'OutOfOrder' "$path/intervalOrdinal"
        }
        $interval = $Intervals[$ordinal]
        $from = Read-SaveExact $span['from'] $Context "$path/from"
        $to = Read-SaveExact $span['to'] $Context "$path/to"
        $range = Find-SaveApprovedRange $interval $from $to 'QueueRangeIndex' $Context $path 'OutOfOrder'
        if ($index -eq 0) {
            $head = Read-SaveExact $Time['headConsumed'] $Context '#/payload/time/headConsumed'
            $from = Invoke-SaveExact $from $head 'add' $Context "$path/from"
        }
        if (!(Invoke-SaveExact $from $interval.QueueCursor 'equal' $Context "$path/from")) {
            Stop-SaveOfflineInput 'OutOfOrder' "$path/from"
        }
        if (!$range.Targets.SetEquals([string[]]$pending['productionIds'])) {
            Stop-SaveOfflineInput 'OutOfOrder' "#/payload/time/pending/$index/productionIds"
        }
        $interval.QueueCursor = $to
        $interval.HasQueue = $true
        $previousOrdinal = $ordinal
    }
    foreach ($interval in $Intervals.Values) {
        if ($interval.HasQueue -and !(Invoke-SaveExact $interval.QueueCursor $interval.Approved 'equal' $Context $interval.Field)) {
            Stop-SaveOfflineInput 'OutOfOrder' '#/payload/time/pending'
        }
    }
}

function Get-SaveRequestDecision($Request, $Retired, $Boundaries, $Intervals, $Context) {
    if ($null -eq $Request) { return $null }
    $field = '#/evidence/request'
    Assert-SaveObject $Request $field
    Assert-SaveFields $Request @('intervalOrdinal','boundaryId','generationId','from','to') @() $field
    Assert-SaveValue $Request['intervalOrdinal'] 'PositiveInt64' $Context "$field/intervalOrdinal"
    foreach ($id in @('boundaryId','generationId')) { Assert-SaveValue $Request[$id] 'OpaqueId' $Context "$field/$id" }
    $from = Read-SaveExact $Request['from'] $Context "$field/from"
    $to = Read-SaveExact $Request['to'] $Context "$field/to"
    if ((Invoke-SaveExact $from $to 'compare' $Context "$field/to") -ge 0) { Stop-SaveOfflineInput 'OutOfOrder' "$field/to" }
    $ordinal = [long]$Request['intervalOrdinal']
    if ($ordinal -le $Retired) {
        if ($Boundaries -is [Collections.Generic.Dictionary[string,object]] -and
            (Test-SaveOrdinal $Boundaries[$Request['intervalOrdinal']] $Request['boundaryId'])) { return 'RetiredInterval' }
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$field/boundaryId"
    }
    if (!$Intervals.ContainsKey($ordinal) -or !(Test-SaveOrdinal $Intervals[$ordinal].Boundary $Request['boundaryId'])) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$field/boundaryId"
    }
    $interval = $Intervals[$ordinal]
    foreach ($receipt in $interval.Receipts) {
        if ((Test-SaveOrdinal $receipt.GenerationId $Request['generationId']) -and
            (Invoke-SaveExact $from $receipt.From 'equal' $Context "$field/from") -and
            (Invoke-SaveExact $to $receipt.To 'equal' $Context "$field/to")) { return 'AlreadyApplied' }
    }
    if (!(Invoke-SaveExact $from $interval.Consumed 'equal' $Context "$field/from") -or
        !(Test-SaveOrdinal $Context.CurrentGeneration $Request['generationId'])) { Stop-SaveOfflineInput 'OutOfOrder' "$field/from" }
    $null = Find-SaveApprovedRange $interval $from $to 'ReceiptRangeIndex' $Context "$field/to" 'OutOfOrder'
    return 'NextPrefix'
}

function Get-SaveLedgerTotals($Payload, $Evidence, $Context) {
    $ledger = $Payload['ledger']
    $Context.CurrentGeneration = $ledger['generationId']
    $checkpoint = $ledger['checkpoint']
    $Context.GenerationAnchor = $null
    if ($null -ne $checkpoint['generationAnchor']) { $Context.GenerationAnchor = $checkpoint['generationAnchor']['generationId'] }
    Assert-SaveWitness $checkpoint $Evidence['checkpoint'] $Context '#/payload/ledger/checkpoint' 'InconsistentSaveHistory'
    $generations = Get-SaveGenerationIndex $ledger $Evidence['storage'] $Context
    $retired = [long]$checkpoint['retiredThroughIntervalOrdinal']
    if ([long]$ledger['nextIntervalOrdinal'] -le $retired) {
        Stop-SaveOfflineInput 'InconsistentSaveHistory' '#/payload/ledger/nextIntervalOrdinal'
    }
    $intervals = [Collections.Generic.Dictionary[long,object]]::new()
    $boundaries = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $last = $retired
    $held = $false
    for ($i = 0; $i -lt $ledger['intervals'].Length; $i++) {
        $value = $ledger['intervals'][$i]
        $field = "#/payload/ledger/intervals/$i"
        Use-SaveValidationBudget $Context.Budget $field
        $ordinal = [long]$value['ordinal']
        if ($ordinal -le $last -or $ordinal -ge [long]$ledger['nextIntervalOrdinal'] -or
            !$boundaries.Add($value['start']['boundaryId'])) { Stop-SaveOfflineInput 'InconsistentSaveHistory' "$field/ordinal" }
        $interval = Get-SaveInterval $value $generations $Context $field
        if ($held -and !$interval.Approved.Numerator.IsZero) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$field/spans" }
        $held = $held -or $interval.Held
        $intervals.Add($ordinal,$interval)
        $last = $ordinal
    }
    $totals = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    Add-SaveProductionTotals $totals $checkpoint['automationTotals'] $Context '#/payload/ledger/checkpoint/automationTotals'
    $detailed = Add-SaveLedgerReceipts $ledger['receipts'] $intervals $generations $retired $Payload['capture'] $totals $Context
    Assert-SaveWitness $ledger['receipts'] $Evidence['settlements'] $Context '#/payload/ledger/receipts' 'InconsistentSaveHistory'
    foreach ($interval in $intervals.Values) {
        if (!(Invoke-SaveExact $interval.Consumed $interval.ReceiptCursor 'equal' $Context "$($interval.Field)/consumed")) {
            Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$($interval.Field)/consumed"
        }
    }
    Assert-SaveOfflineQueue $Payload['time'] $intervals $retired $Context
    $checkpointTime = Read-SaveExact $checkpoint['consumedOfflineSeconds'] $Context '#/payload/ledger/checkpoint/consumedOfflineSeconds'
    if ($retired -eq 0 -and (!$checkpointTime.Numerator.IsZero -or $checkpoint['automationTotals'].Length)) {
        Stop-SaveOfflineInput 'InconsistentSaveHistory' '#/payload/ledger/checkpoint'
    }
    $consumed = Invoke-SaveExact $checkpointTime $detailed 'add' $Context '#/payload/ledger'
    $request = Get-SaveRequestDecision $Evidence['request'] $retired $Evidence['retiredBoundaries'] $intervals $Context
    [pscustomobject]@{ AutomationTotals=$totals; Consumed=$consumed; Request=$request }
}
