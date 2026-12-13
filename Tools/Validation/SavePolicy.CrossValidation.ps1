. (Join-Path $PSScriptRoot 'SavePolicy.Ledger.Validation.ps1')

function New-SaveValidationBudget($Profile, $Numeric) {
    $limits = $Profile['limits']['validationJob']
    @{
        Visits = 0; Operations = 0; BatchOperations = 0
        MaxVisits = Read-SaveVersion $limits['maxStructuralAndReferenceVisits'] '#/limits/validationJob/maxStructuralAndReferenceVisits'
        MaxOperations = Read-SaveVersion $limits['maxNumericPrimitiveOperationsAcrossBatches'] '#/limits/validationJob/maxNumericPrimitiveOperationsAcrossBatches'
        MaxBatch = $Numeric.maxPrimitiveOperations
        Digits = $Numeric.maxCanonicalDigits
    }
}

function Use-SaveValidationBudget($Budget, [string]$Field, [int]$Visits = 1, [int]$Operations = 0) {
    $Budget.Visits += $Visits
    $Budget.Operations += $Operations
    if ($Budget.Visits -gt $Budget.MaxVisits) {
        Stop-SaveOfflineInput 'SaveValidationBudgetExceeded' $Field 'maxStructuralAndReferenceVisits'
    }
    if ($Budget.Operations -gt $Budget.MaxOperations) {
        Stop-SaveOfflineInput 'SaveValidationBudgetExceeded' $Field 'maxNumericPrimitiveOperationsAcrossBatches'
    }
    if ($Operations -gt $Budget.MaxBatch) {
        Stop-SaveOfflineInput 'SaveValidationBudgetExceeded' $Field 'maxNumericPrimitiveOperationsPerBatch'
    }
    if ($Budget.BatchOperations + $Operations -gt $Budget.MaxBatch) { $Budget.BatchOperations = 0 }
    $Budget.BatchOperations += $Operations
}

function Read-SaveExact($Value, $Context, [string]$Field) {
    Use-SaveValidationBudget $Context.Budget $Field -Operations 1
    Read-SaveOfflineRational $Value $Context.Numeric $Field
}

function New-SaveExact([Numerics.BigInteger]$Numerator = 0, [Numerics.BigInteger]$Denominator = 1) {
    [pscustomobject]@{ Numerator=$Numerator; Denominator=$Denominator }
}

function Invoke-SaveExact($Left, $Right, [string]$Operation, $Context, [string]$Field) {
    Use-SaveValidationBudget $Context.Budget $Field -Operations 1
    if ($Operation -ceq 'compare' -or $Operation -ceq 'equal') {
        $comparison = [Numerics.BigInteger]::Compare(
            ($Left.Numerator * $Right.Denominator), ($Right.Numerator * $Left.Denominator))
        if ($Operation -ceq 'equal') { return $comparison -eq 0 }
        return $comparison
    }
    $denominator = $Left.Denominator * $Right.Denominator
    $numerator = switch ($Operation) {
        'add' { ($Left.Numerator * $Right.Denominator) + ($Right.Numerator * $Left.Denominator) }
        'subtract' { ($Left.Numerator * $Right.Denominator) - ($Right.Numerator * $Left.Denominator) }
        'multiply' { $Left.Numerator * $Right.Numerator }
    }
    $gcd = [Numerics.BigInteger]::GreatestCommonDivisor([Numerics.BigInteger]::Abs($numerator), $denominator)
    $n = [Numerics.BigInteger]::Divide($numerator, $gcd)
    $d = [Numerics.BigInteger]::Divide($denominator, $gcd)
    if ([Numerics.BigInteger]::Abs($n).ToString().Length -gt $Context.Budget.Digits -or $d.ToString().Length -gt $Context.Budget.Digits) {
        Stop-SaveOfflineInput 'NumericLimitExceeded' $Field
    }
    New-SaveExact $n $d
}

function Assert-SaveExact($Value, $Expected, $Context, [string]$Field, [string]$Code) {
    $actual = Read-SaveExact $Value $Context $Field
    if (!(Invoke-SaveExact $actual $Expected 'equal' $Context $Field)) { Stop-SaveOfflineInput $Code $Field }
}

function Assert-SaveWitness($Value, $Expected, $Context, [string]$Field, [string]$Code) {
    Use-SaveValidationBudget $Context.Budget $Field
    if ($Value -is [Collections.Generic.Dictionary[string,object]] -and $Expected -is [Collections.Generic.Dictionary[string,object]]) {
        if ($Value.psbase.Count -ne $Expected.psbase.Count) { Stop-SaveOfflineInput $Code $Field }
        foreach ($name in $Value.psbase.Keys) {
            $path = Get-SaveField $Field $name
            if (!$Expected.ContainsKey($name)) { Stop-SaveOfflineInput $Code $path }
            Assert-SaveWitness $Value[$name] $Expected[$name] $Context $path $Code
        }
    } elseif ($Value -is [array] -and $Expected -is [array]) {
        if ($Value.Length -ne $Expected.Length) { Stop-SaveOfflineInput $Code $Field }
        for ($index = 0; $index -lt $Value.Length; $index++) {
            Assert-SaveWitness $Value[$index] $Expected[$index] $Context "$Field/$index" $Code
        }
    } elseif ($Value -is [MorakMorak.HostValidation.SaveOfflineJsonNumber] -and $Expected -is [MorakMorak.HostValidation.SaveOfflineJsonNumber]) {
        if (!(Test-SaveOrdinal $Value.Token $Expected.Token)) { Stop-SaveOfflineInput $Code $Field }
    } elseif ($Value -is [string] -and $Expected -is [string]) {
        if (!(Test-SaveOrdinal $Value $Expected)) { Stop-SaveOfflineInput $Code $Field }
    } elseif ($Value -is [bool] -and $Expected -is [bool]) {
        if ($Value -ne $Expected) { Stop-SaveOfflineInput $Code $Field }
    } elseif ($null -ne $Value -or $null -ne $Expected) {
        Stop-SaveOfflineInput $Code $Field
    }
}

function Assert-SaveCaptureAndPending($Payload, $Context) {
    $capture = $Payload['capture']
    $time = $Payload['time']
    if ($capture['observationRevision'] -cne $Payload['observation']['revision']) {
        Stop-SaveOfflineInput 'InconsistentSaveCapture' '#/payload/capture/observationRevision'
    }
    $field = '#/payload/time/headConsumed'
    $head = Read-SaveExact $time['headConsumed'] $Context $field
    if (!$time['pending'].Length -and !$head.Numerator.IsZero) {
        Stop-SaveOfflineInput 'InvalidProgress' $field
    }
    $next = [Numerics.BigInteger]::Parse($time['lastCompletedReceipt'])
    for ($index = 0; $index -lt $time['pending'].Length; $index++) {
        $pending = $time['pending'][$index]
        $path = "#/payload/time/pending/$index"
        Use-SaveValidationBudget $Context.Budget $path
        $next += [Numerics.BigInteger]::One
        if ($next -ne [Numerics.BigInteger]::Parse($pending['receipt'])) {
            Stop-SaveOfflineInput 'InvalidTimeSequence' "$path/receipt"
        }
        if (!(Test-SaveOrdinal $pending['context']['definitionIdentity'] $Payload['provenance']['definitionIdentity'])) {
            Stop-SaveOfflineInput 'InconsistentSaveCapture' "$path/context/definitionIdentity"
        }
        if ([long]$pending['context']['revision'] -gt [long]$capture['gameplayRevision']) {
            Stop-SaveOfflineInput 'InconsistentSaveCapture' "$path/context/revision"
        }
        for ($target = 0; $target -lt $pending['productionIds'].Length; $target++) {
            Use-SaveValidationBudget $Context.Budget "$path/productionIds/$target"
            if (!$Context.SourceIds.Contains($pending['productionIds'][$target])) {
                Stop-SaveOfflineInput 'UnknownContentReference' "$path/productionIds/$target"
            }
        }
        $duration = Read-SaveExact $pending['duration'] $Context "$path/duration"
        if ($index -eq 0 -and (Invoke-SaveExact $head $duration 'compare' $Context $field) -ge 0) {
            Stop-SaveOfflineInput 'InvalidProgress' $field
        }
        $span = $pending['offlineSpan']
        if (($pending['route'] -ceq 'OfflineAccepted') -ne ($null -ne $span)) {
            Stop-SaveOfflineInput 'InvalidTimeSequence' "$path/offlineSpan"
        }
        if ($null -ne $span) {
            $from = Read-SaveExact $span['from'] $Context "$path/offlineSpan/from"
            $to = Read-SaveExact $span['to'] $Context "$path/offlineSpan/to"
            $width = Invoke-SaveExact $to $from 'subtract' $Context "$path/offlineSpan"
            if (!(Invoke-SaveExact $duration $width 'equal' $Context "$path/offlineSpan")) {
                Stop-SaveOfflineInput 'InvalidTimeSequence' "$path/offlineSpan"
            }
        }
    }
}

function Get-SaveRowsById($Rows, [string]$Key) {
    $result = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($row in $Rows) {
        if ($result.ContainsKey($row[$Key])) { Stop-SaveOfflineInput 'DuplicateGameplayContent' "#/evidence/source/automations/$($row[$Key])" }
        $result.Add($row[$Key], $row)
    }
    return ,$result
}

function Assert-SaveAutomationFacts($Payload, $Source, $OfflineTotals, $Context) {
    $state = $Payload['state']
    $facts = $Payload['facts']
    $definitions = Get-SaveRowsById $Source['automations'] 'contentId'
    $factRows = Get-SaveRowsById $facts['automations'] 'contentId'
    $code = 'InconsistentGameState'
    foreach ($area in @('state','facts')) {
        if (!(Test-SaveOrdinal $Payload[$area]['resourceId'] $Source['resourceId'])) {
            Stop-SaveOfflineInput $code "#/payload/$area/resourceId"
        }
        if ($Payload[$area]['automations'].Length -ne $definitions.psbase.Count) {
            Stop-SaveOfflineInput $code "#/payload/$area/automations"
        }
    }
    $produced = New-SaveExact
    $spent = New-SaveExact
    $index = 0
    foreach ($row in $state['automations']) {
        $path = "#/payload/state/automations/$index"
        Use-SaveValidationBudget $Context.Budget $path -Visits 3 -Operations 1
        $index++
        $id = $row['contentId']
        if (!$definitions.ContainsKey($id) -or !$factRows.ContainsKey($id)) { Stop-SaveOfflineInput $code "$path/contentId" }
        $definition = $definitions[$id]
        $fact = $factRows[$id]
        $factIndex = [Array]::IndexOf($facts['automations'], $fact)
        $factPath = "#/payload/facts/automations/$factIndex"
        if ($row['purchaseIndex'] -cne $fact['purchases']) { Stop-SaveOfflineInput $code "$path/purchaseIndex" }
        $owned = [Numerics.BigInteger]::Parse($row['owned'])
        if ($owned -ne ([Numerics.BigInteger]::Parse($definition['initialCount']) + [Numerics.BigInteger]::Parse($fact['purchases']))) {
            Stop-SaveOfflineInput $code "$path/owned"
        }
        $baseProduction = Read-SaveExact $definition['production'] $Context "$path/groups/0/production"
        if ($owned.IsZero -ne ($row['groups'].Length -eq 0)) { Stop-SaveOfflineInput $code "$path/groups" }
        if ($row['groups'].Length) {
            $group = $row['groups'][0]
            $groupPath = "$path/groups/0"
            $expected = @{ automationId=$id; resourceId=$Source['resourceId']; definitionIdentity=$Payload['provenance']['definitionIdentity']; quantity=$row['owned'] }
            foreach ($name in $expected.Keys) {
                if (!(Test-SaveOrdinal $group[$name] $expected[$name])) { Stop-SaveOfflineInput $code "$groupPath/$name" }
            }
            $period = Read-SaveExact $definition['period'] $Context "$groupPath/period"
            Assert-SaveExact $group['period'] $period $Context "$groupPath/period" $code
            Assert-SaveExact $group['production'] $baseProduction $Context "$groupPath/production" $code
            $progress = Read-SaveExact $group['progress'] $Context "$groupPath/progress"
            if ((Invoke-SaveExact $progress $period 'compare' $Context "$groupPath/progress") -ge 0) {
                Stop-SaveOfflineInput 'InvalidProgress' "$groupPath/progress"
            }
        }
        $offline = $OfflineTotals[$id]
        $cycles = [Numerics.BigInteger]::Parse($fact['completedUnitCycles'])
        if ($null -ne $offline) { $cycles -= $offline.Cycles }
        if ($cycles.Sign -lt 0) { Stop-SaveOfflineInput $code "$factPath/completedUnitCycles" }
        $amount = Invoke-SaveExact (New-SaveExact $cycles) $baseProduction 'multiply' $Context "$factPath/produced"
        if ($null -ne $offline) {
            $amount = Invoke-SaveExact $amount $offline.Amount 'add' $Context "$factPath/produced"
        }
        Assert-SaveExact $fact['produced'] $amount $Context "$factPath/produced" $code
        $produced = Invoke-SaveExact $produced $amount 'add' $Context '#/payload/facts/productionAcquired'
        $rowSpent = Read-SaveExact $fact['spent'] $Context "$factPath/spent"
        $spent = Invoke-SaveExact $spent $rowSpent 'add' $Context '#/payload/facts/purchaseSpent'
    }
    foreach ($id in $OfflineTotals.Keys) {
        if (!$definitions.ContainsKey($id)) { Stop-SaveOfflineInput $code '#/payload/ledger' }
    }
    Assert-SaveExact $facts['productionAcquired'] $produced $Context '#/payload/facts/productionAcquired' $code
    Assert-SaveExact $facts['purchaseSpent'] $spent $Context '#/payload/facts/purchaseSpent' $code
    $tapAmount = Read-SaveExact $Source['tapAmount'] $Context '#/evidence/source/tapAmount'
    $tapped = Invoke-SaveExact $tapAmount (New-SaveExact ([Numerics.BigInteger]::Parse($facts['tapCount']))) 'multiply' $Context '#/payload/facts/tapAcquired'
    Assert-SaveExact $facts['tapAcquired'] $tapped $Context '#/payload/facts/tapAcquired' $code
    $total = Invoke-SaveExact $tapped $produced 'add' $Context '#/payload/facts/totalAcquired'
    Assert-SaveExact $facts['totalAcquired'] $total $Context '#/payload/facts/totalAcquired' $code
    $initial = Read-SaveExact $Source['initialAmount'] $Context '#/evidence/source/initialAmount'
    $balance = Invoke-SaveExact $initial $total 'add' $Context '#/payload/state/balance'
    $balance = Invoke-SaveExact $balance $spent 'subtract' $Context '#/payload/state/balance'
    Assert-SaveExact $state['balance'] $balance $Context '#/payload/state/balance' $code
}

function Invoke-SaveCrossValidation($Progress, $Evidence, $Context, $Profile) {
    Assert-SaveObject $Evidence '#/evidence'
    Assert-SaveFields $Evidence @('source','storage','checkpoint','settlements') @('request','retiredBoundaries','offline') '#/evidence'
    $source = $Evidence['source']
    Assert-SaveObject $source '#/evidence/source'
    Assert-SaveFields $source @('gameId','contentRevision','provenance','resourceId','initialAmount','tapAmount','automations') @() '#/evidence/source'
    $payload = $Progress['payload']
    if (!(Test-SaveOrdinal $Progress['gameId'] $source['gameId']) -or
        $Progress['contentRevision'].Token -cne $source['contentRevision'].Token -or $null -eq $source['provenance']) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' '#/payload/provenance'
    }
    if ($source['automations'] -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' '#/evidence/source/automations' }
    Assert-SaveValue $source['resourceId'] 'ResourceId' $Context '#/evidence/source/resourceId'
    Assert-SaveValue $source['tapAmount'] 'PositiveRatio' $Context '#/evidence/source/tapAmount'
    Assert-SaveValue $source['initialAmount'] 'Ratio' $Context '#/evidence/source/initialAmount'
    $sourceProvenance = $source['provenance']
    if ($sourceProvenance -isnot [Collections.Generic.Dictionary[string,object]]) {
        Stop-SaveOfflineInput 'CompatibilityReviewRequired' '#/payload/provenance'
    }
    $Context.SourceIds = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $sourceIndex = 0
    foreach ($row in $source['automations']) {
        $path = "#/evidence/source/automations/$sourceIndex"
        Use-SaveValidationBudget $Context.Budget $path -Operations 1
        Assert-SaveObject $row $path
        Assert-SaveFields $row @('contentId','initialCount','period','production') @() $path
        Assert-SaveValue $row['contentId'] 'AutomationId' $Context "$path/contentId"
        if (!$Context.SourceIds.Add($row['contentId'])) { Stop-SaveOfflineInput 'DuplicateGameplayContent' "$path/contentId" }
        Assert-SaveValue $row['initialCount'] 'UIntCount' $Context "$path/initialCount"
        Assert-SaveValue $row['period'] 'PositiveRatio' $Context "$path/period"
        Assert-SaveValue $row['production'] 'PositiveRatio' $Context "$path/production"
        $sourceIndex++
    }
    # The optional key is a label; it does not select or authorize an original file.
    foreach ($key in $payload['provenance'].psbase.Keys) {
        if ($key -cne 'policySourceKey') {
            if (!$sourceProvenance.ContainsKey($key)) { Stop-SaveOfflineInput 'CompatibilityReviewRequired' "#/payload/provenance/$key" }
            Assert-SaveWitness $payload['provenance'][$key] $sourceProvenance[$key] $Context "#/payload/provenance/$key" 'InconsistentSaveProvenance'
        }
    }
    $recovery = Get-SaveRecoveryDecision $Progress $Evidence['storage'] $Profile $Context
    if ($recovery -ceq 'RecoveryHeld') { Stop-SaveOfflineInput 'CompatibilityReviewRequired' '#/payload/ledger' }
    Assert-SaveCaptureAndPending $payload $Context
    $ledger = Get-SaveLedgerTotals $payload $Evidence $Context
    Assert-SaveAutomationFacts $payload $source $ledger.AutomationTotals $Context
    $active = Read-SaveExact $payload['time']['activePlay'] $Context '#/payload/time/activePlay'
    $simulation = Invoke-SaveExact $active $ledger.Consumed 'add' $Context '#/payload/time/simulation'
    Assert-SaveExact $payload['time']['simulation'] $simulation $Context '#/payload/time/simulation' 'InconsistentGameTime'
    [pscustomobject]@{ Recovery=$recovery; Request=$ledger.Request }
}
