function Get-OfflineCycleCount($Time, $Period, $Context, [string]$Field, [switch]$StrictlyBefore) {
    Use-SaveValidationBudget $Context.Budget $Field -Operations 1
    $numerator = $Time.Numerator * $Period.Denominator
    $denominator = $Time.Denominator * $Period.Numerator
    [Numerics.BigInteger]$remainder = 0
    $cycles = [Numerics.BigInteger]::DivRem($numerator,$denominator,[ref]$remainder)
    if ($StrictlyBefore -and $remainder.IsZero -and $cycles.Sign -gt 0) {
        return $cycles - [Numerics.BigInteger]::One
    }
    $cycles
}

function Get-OfflineCompletionsBefore($Boundary, $Progress, $Period, $From, $To, $Cycles, $Context, [string]$Field) {
    if ((Invoke-SaveExact $Boundary $From 'compare' $Context $Field) -le 0) { return [Numerics.BigInteger]::Zero }
    if ((Invoke-SaveExact $Boundary $To 'compare' $Context $Field) -gt 0) { return $Cycles }
    $elapsed = Invoke-SaveExact $Boundary $From 'subtract' $Context $Field
    $elapsed = Invoke-SaveExact $elapsed $Progress 'add' $Context $Field
    Get-OfflineCycleCount $elapsed $Period $Context $Field -StrictlyBefore
}

function Invoke-OfflineProductionSlice($Model, $From, $To, $Rate, $Context, [string]$Field) {
    if ($Model.Quantity.IsZero) { return [pscustomobject]@{ Cycles=[Numerics.BigInteger]::Zero; Payout=(New-SaveExact) } }
    $elapsed = Invoke-SaveExact $To $From 'subtract' $Context $Field
    $total = Invoke-SaveExact $Model.Progress $elapsed 'add' $Context $Field
    $cycles = Get-OfflineCycleCount $total $Model.Period $Context $Field
    $timeUsed = Invoke-SaveExact (New-SaveExact $cycles) $Model.Period 'multiply' $Context $Field
    $unweighted = New-SaveExact $cycles
    if ($null -ne $Model.Effect) {
        $effect = $Model.Effect
        $early = Get-OfflineCompletionsBefore $effect.Start $Model.Progress $Model.Period $From $To $cycles $Context $Field
        $late = Get-OfflineCompletionsBefore $effect.End $Model.Progress $Model.Period $From $To $cycles $Context $Field
        Use-SaveValidationBudget $Context.Budget $Field -Operations 2
        $boosted = $late - $early
        $weighted = Invoke-SaveExact (New-SaveExact $boosted) $effect.Multiplier 'multiply' $Context $Field
        $unweighted = Invoke-SaveExact (New-SaveExact ($cycles - $boosted)) $weighted 'add' $Context $Field
    }
    Use-SaveValidationBudget $Context.Budget $Field -Operations 1
    $quantity = New-SaveExact $Model.Quantity
    $amount = Invoke-SaveExact $unweighted $quantity 'multiply' $Context $Field
    $amount = Invoke-SaveExact $amount $Model.Production 'multiply' $Context $Field
    $payout = Invoke-SaveExact $amount $Rate 'multiply' $Context $Field
    $Model.Progress = Invoke-SaveExact $total $timeUsed 'subtract' $Context $Field
    [pscustomobject]@{ Cycles=$cycles * $Model.Quantity; Payout=$payout }
}

function Get-OfflineOpeningModels($Rows, $Definitions, $Context, [string]$Field) {
    if ($Rows -isnot [array]) { Stop-SaveOfflineInput 'InvalidShape' $Field }
    $items = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    for ($i=0; $i -lt $Rows.Length; $i++) {
        $row = $Rows[$i]
        $path = "$Field/$i"
        Use-SaveValidationBudget $Context.Budget $path
        Assert-SaveObject $row $path
        Assert-SaveFields $row @('contentId','quantity','progress') @('effect') $path
        $id = $row['contentId']
        if ($id -isnot [string] -or !$Definitions.ContainsKey($id) -or $items.ContainsKey($id)) {
            Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$path/contentId"
        }
        $quantity = Read-SaveOfflineCount $row['quantity'] $Context.Numeric "$path/quantity"
        $definition = $Definitions[$id]
        $period = Read-SaveExact $definition['period'] $Context "$path/period"
        $production = Read-SaveExact $definition['production'] $Context "$path/production"
        $progress = Read-SaveExact $row['progress'] $Context "$path/progress"
        if ((Invoke-SaveExact $progress $period 'compare' $Context "$path/progress") -ge 0 -or
            ($quantity.IsZero -and !$progress.Numerator.IsZero)) {
            Stop-SaveOfflineInput 'InvalidProgress' "$path/progress"
        }
        $effect = $null
        if ($row.ContainsKey('effect')) {
            $record = $row['effect']
            $effectPath = "$path/effect"
            Assert-SaveObject $record $effectPath 'CompatibilityReviewRequired'
            Assert-SaveFields $record @('start','end','multiplier','verified') @() $effectPath
            if ($record['verified'] -isnot [bool] -or !$record['verified']) {
                Stop-SaveOfflineInput 'CompatibilityReviewRequired' "$effectPath/verified"
            }
            $start = Read-SaveExact $record['start'] $Context "$effectPath/start"
            $end = Read-SaveExact $record['end'] $Context "$effectPath/end"
            if ((Invoke-SaveExact $start $end 'compare' $Context $effectPath) -ge 0) {
                Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$effectPath/end"
            }
            $effect = @{
                Start=$start; End=$end; Multiplier=(Read-SaveExact $record['multiplier'] $Context "$effectPath/multiplier")
            }
        }
        $items.Add($id,@{Quantity=$quantity; Progress=$progress; Period=$period; Production=$production; Effect=$effect
                Cycles=[Numerics.BigInteger]::Zero; Payout=(New-SaveExact)})
    }
    return ,$items
}

function Get-OfflineProductionRanges($Spans, $Context, [string]$Field) {
    $cursor = New-SaveExact
    $ranges = [Collections.Generic.List[object]]::new()
    foreach ($span in $Spans) {
        if ($span.Disposition -cne 'Approved') { continue }
        $elapsed = Invoke-SaveExact $span.To $span.From 'subtract' $Context $Field
        $end = Invoke-SaveExact $cursor $elapsed 'add' $Context $Field
        $targets = [Collections.Generic.HashSet[string]]::new([string[]]$span.Targets,[StringComparer]::Ordinal)
        $ranges.Add([pscustomobject]@{From=$cursor; To=$end; Targets=$targets})
        $cursor = $end
    }
    return ,$ranges
}

function Get-OfflineReceiptTargets($Ranges, [ref]$Cursor, $From, $To, $Context, [string]$Field) {
    $targets = $null
    for ($index = $Cursor.Value; $index -lt $Ranges.Count; $index++) {
        $range = $Ranges[$index]
        if ((Invoke-SaveExact $From $range.To 'compare' $Context $Field) -ge 0) { continue }
        if ($null -eq $targets) {
            if ((Invoke-SaveExact $From $range.From 'compare' $Context $Field) -lt 0) { break }
            $targets = $range.Targets
        } elseif (!$targets.SetEquals($range.Targets)) { break }
        if ((Invoke-SaveExact $To $range.To 'compare' $Context $Field) -le 0) {
            $Cursor.Value = $index
            return ,$targets
        }
    }
    Stop-SaveOfflineInput 'InvalidOfflineAllocation' $Field
}

function Test-OfflineReceiptProduction($Receipts, $Opening, $Definitions, $Original, $Plan, $Consumed, $Context, [string]$Field) {
    $models = Get-OfflineOpeningModels $Opening $Definitions $Context $Field
    $ranges = Get-OfflineProductionRanges $Plan.Spans $Context $Field
    foreach ($range in $ranges) {
        foreach ($id in $range.Targets) {
            Use-SaveValidationBudget $Context.Budget $Field
            if (!$models.ContainsKey($id)) { Stop-SaveOfflineInput 'CompatibilityReviewRequired' $Field }
        }
    }
    $cursor = 0
    foreach ($receipt in $Receipts) {
        $path = $receipt.Field
        $span = $receipt.Row['span']
        $from = Read-SaveExact $span['from'] $Context "$path/span/from"
        $to = Read-SaveExact $span['to'] $Context "$path/span/to"
        $targets = Get-OfflineReceiptTargets $ranges ([ref]$cursor) $from $to $Context "$path/span"
        $deltas = Get-SaveRowsById $receipt.Row['automationDeltas'] 'contentId'
        foreach ($id in $targets) {
            Use-SaveValidationBudget $Context.Budget $path
            $model = $models[$id]
            $slice = Invoke-OfflineProductionSlice $model $from $to $Original.Rate $Context "$path/automationDeltas"
            $delta = $deltas[$id]
            if ($null -eq $delta) {
                if (!$slice.Cycles.IsZero) { Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$path/automationDeltas" }
                continue
            }
            $index = [array]::IndexOf($receipt.Row['automationDeltas'],$delta)
            $deltaPath = "$path/automationDeltas/$index"
            if ([Numerics.BigInteger]::Parse($delta['completedUnitCycles']) -ne $slice.Cycles) {
                Stop-SaveOfflineInput 'InvalidOfflineAllocation' "$deltaPath/completedUnitCycles"
            }
            Assert-SaveExact $delta['produced'] $slice.Payout $Context "$deltaPath/produced" 'InvalidOfflineAllocation'
            Use-SaveValidationBudget $Context.Budget $deltaPath -Operations 1
            $model.Cycles += $slice.Cycles
            $model.Payout = Invoke-SaveExact $model.Payout $slice.Payout 'add' $Context "$deltaPath/produced"
        }
    }
    $result = [Collections.Generic.List[object]]::new()
    $ordered = [Collections.Generic.SortedSet[string]]::new($models.psbase.Keys,[StringComparer]::Ordinal)
    foreach ($id in $ordered) {
        $model = $models[$id]
        $remaining = $null
        if ($null -ne $model.Effect) {
            $timer = if ((Invoke-SaveExact $Consumed $model.Effect.Start 'compare' $Context "$Field/effect") -lt 0) {
                $model.Effect.Start
            } else { $Consumed }
            $remaining = Invoke-SaveExact $model.Effect.End $timer 'subtract' $Context "$Field/effect"
            if ($remaining.Numerator.Sign -lt 0) { $remaining = New-SaveExact }
        }
        $result.Add([pscustomobject]@{
            ContentId=$id; Cycles=$model.Cycles.ToString([Globalization.CultureInfo]::InvariantCulture)
            Payout=(Convert-OfflineExactText $model.Payout); Progress=(Convert-OfflineExactText $model.Progress)
            EffectRemaining=(Convert-OfflineExactText $remaining)
        })
    }
    return ,$result.ToArray()
}
