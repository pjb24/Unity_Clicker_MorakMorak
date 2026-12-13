function Convert-OfflineFixtureRatio([string]$Text) {
    $parts = $Text.Split('/')
    $denominator = if ($parts.Length -eq 2) { $parts[1] } else { '1' }
    New-CaseRatio $parts[0] $denominator
}

function Add-OfflineFixtureRatios($A, $B) {
    $left = [Numerics.BigInteger]::Parse($A.numerator)
    $right = [Numerics.BigInteger]::Parse($B.numerator)
    $da = [Numerics.BigInteger]::Parse($A.denominator)
    $db = [Numerics.BigInteger]::Parse($B.denominator)
    $n = $left * $db + $right * $da
    $d = $da * $db
    $gcd = [Numerics.BigInteger]::GreatestCommonDivisor($n,$d)
    New-CaseRatio ([Numerics.BigInteger]::Divide($n,$gcd)).ToString() ([Numerics.BigInteger]::Divide($d,$gcd)).ToString()
}

function New-OfflineFixtureSpans($Rows, [switch]$Witness) {
    $spans = [Collections.Generic.List[object]]::new()
    foreach ($row in $Rows) {
        $targets = @()
        if (($row[2] -cin @('Approved','Eligible')) -and ($row.Length -lt 5 -or $row[4])) { $targets = @('automation-0001') }
        $reason = if ($row.Length -gt 3) { $row[3] }
        if ($Witness) {
            $spans.Add([ordered]@{
                from=(Convert-OfflineFixtureRatio $row[0]); to=(Convert-OfflineFixtureRatio $row[1])
                status=$row[2]; reason=$reason; productionIds=$targets
            })
        } else {
            $spans.Add([ordered]@{
                rawFrom=(Convert-OfflineFixtureRatio $row[0]); rawTo=(Convert-OfflineFixtureRatio $row[1])
                disposition=$row[2]; reason=$reason; productionIds=$targets
            })
        }
    }
    return ,$spans.ToArray()
}

function New-OfflineFixtureProgress($Case, $Model, [string]$Version) {
    $p = $Model.Progress.payload
    $source = $Model.Evidence.source
    $ledger = $p.ledger
    $interval = $ledger.intervals[0]
    $interval.start.utcTicks = $Case.startTicks
    $interval.end.utcTicks = $Case.endTicks
    if ($Case.offsetPair) {
        $culture = [Globalization.CultureInfo]::InvariantCulture
        $format = "yyyy-MM-dd'T'HH:mm:sszzz"
        $interval.start.utcTicks = [DateTimeOffset]::ParseExact($Case.offsetPair[0],$format,$culture).UtcTicks.ToString($culture)
        $interval.end.utcTicks = [DateTimeOffset]::ParseExact($Case.offsetPair[1],$format,$culture).UtcTicks.ToString($culture)
    }
    if ($Case.unmeasured) {
        $interval.end.utcStatus = 'Unmeasured'
        $interval.end.utcTicks = $null
        $interval.end.diagnostic = 'UtcUnavailable'
    }
    if ($Case.open) { $interval.end = $null }
    $interval.diagnostic = $Case.diagnostic
    $interval.rawDuration = $null
    if ($null -ne $Case.raw) { $interval.rawDuration = Convert-OfflineFixtureRatio $Case.raw }
    if ($Case.noSource) {
        $interval.policySource = $null
    } else {
        $interval.policySource.offlinePolicyVersion = $Version
    }
    $interval.spans = New-OfflineFixtureSpans $Case.saved
    $interval.consumed = Convert-OfflineFixtureRatio $Case.consumed
    if ($Case.baseProduction) {
        $p.state.automations[0].groups[0].production = Convert-OfflineFixtureRatio $Case.baseProduction
        $source.automations[0].production = Convert-OfflineFixtureRatio $Case.baseProduction
    }
    $quantity = if ($Case.quantity) { $Case.quantity } else { '1' }
    $progress = if ($Case.openingProgress) { $Case.openingProgress } else { '0' }
    $opening = [ordered]@{contentId='automation-0001'; quantity=$quantity; progress=(Convert-OfflineFixtureRatio $progress)}
    if ($Case.effect) {
        $opening.effect = [ordered]@{
            start=(Convert-OfflineFixtureRatio $Case.effect.start); end=(Convert-OfflineFixtureRatio $Case.effect.end)
            multiplier=(Convert-OfflineFixtureRatio $Case.effect.multiplier); verified=$Case.effect.verified
        }
    }
    if ($Case.quantity) {
        $p.state.automations[0].owned = $quantity
        $p.state.automations[0].groups[0].quantity = $quantity
        $source.automations[0].initialCount = $quantity
    }
    $total = New-CaseRatio '0'
    [Numerics.BigInteger]$cycles = 0
    $ledger.receipts = @(
        foreach ($row in $Case.receipts) {
            $payout = Convert-OfflineFixtureRatio $row[3]
            $total = Add-OfflineFixtureRatios $total $payout
            $cycles += [Numerics.BigInteger]::Parse($row[2])
            $deltas = @()
            if ($row[2] -cne '0' -or $row[3] -cne '0') {
                $deltas = @([ordered]@{contentId='automation-0001';completedUnitCycles=$row[2];produced=$payout})
            }
            [ordered]@{
                span=[ordered]@{intervalOrdinal='1';from=(Convert-OfflineFixtureRatio $row[0]);to=(Convert-OfflineFixtureRatio $row[1])}
                generationId=$ledger.generationId;gameplayRevision='0';automationDeltas=$deltas
            }
        }
    )
    $p.facts.automations[0].completedUnitCycles = $cycles.ToString()
    $p.facts.automations[0].produced = $total
    $p.facts.productionAcquired = $total
    $p.facts.totalAcquired = $total
    $p.state.balance = $total
    $p.time.simulation = Add-OfflineFixtureRatios $p.time.activePlay $interval.consumed
    $p.time.pending = @(
        $serial = 0
        foreach ($row in $Case.pending) {
            $serial++
            [ordered]@{
                receipt=$serial.ToString();route='OfflineAccepted';duration=(Convert-OfflineFixtureRatio $row[2])
                productionIds=@('automation-0001')
                context=[ordered]@{definitionIdentity=$p.provenance.definitionIdentity;revision='0'}
                offlineSpan=[ordered]@{intervalOrdinal='1';from=(Convert-OfflineFixtureRatio $row[0]);to=(Convert-OfflineFixtureRatio $row[1])}
            }
        }
    )
    if ($Case.request) {
        $request = [ordered]@{
            intervalOrdinal='1';boundaryId=$interval.start.boundaryId;generationId=$ledger.generationId
            from=(Convert-OfflineFixtureRatio $Case.request[0]);to=(Convert-OfflineFixtureRatio $Case.request[1])
        }
        $Model.Evidence | Add-Member -MemberType NoteProperty -Name request -Value $request -Force
    }
    $witness = [ordered]@{
        ordinal='1'; start=$interval.start; end=$interval.end; policySource=$interval.policySource
        eligibility=(New-OfflineFixtureSpans $Case.eligibility -Witness); opening=@($opening)
    }
    $offline = [ordered]@{intervals=@($witness)}
    if ($Case.requestState) { $offline.requestState = $Case.requestState }
    $Model.Evidence.settlements = $ledger.receipts
    $Model.Evidence | Add-Member -MemberType NoteProperty -Name offline -Value $offline
    # Freeze independent archive/observation records before corrupting a candidate.
    $Model.Evidence = ($Model.Evidence | ConvertTo-Json -Depth 45 -Compress) | ConvertFrom-Json
    $Model.Progress = ($Model.Progress | ConvertTo-Json -Depth 45 -Compress) | ConvertFrom-Json
}

function Write-OfflineArchiveFixture($Case, [string]$ProfileText, [string]$Path, $Encoding) {
    $archive = $ProfileText | ConvertFrom-Json
    if ($Case.PSObject.Properties['capOverride']) {
        if ($null -eq $Case.capOverride) {
            $archive.settlement.cap = [ordered]@{mode='Unlimited'}
        } else {
            $archive.settlement.cap.seconds = Convert-OfflineFixtureRatio $Case.capOverride
        }
    }
    if ($Case.rateOverride) { $archive.settlement.rate = Convert-OfflineFixtureRatio $Case.rateOverride }
    [IO.File]::WriteAllText($Path,($archive | ConvertTo-Json -Depth 45 -Compress),$Encoding)
}

function Assert-OfflineFixtureReport($Case, $Result) {
    if ($Result.SettlementDecision -cne $Case.decision -or
        ($Case.decision -and $Result.AdditionalConsumedSeconds -cne '0') -or $Result.OfflineIntervals.Count -ne 1) {
        throw "Unexpected offline decisions for $($Case.id)"
    }
    $interval = $Result.OfflineIntervals[0]
    foreach ($expected in $Case.expected.PSObject.Properties) {
        if ($interval.($expected.Name) -cne $expected.Value) {
            throw "Unexpected $($expected.Name) for $($Case.id): $($interval.($expected.Name))"
        }
    }
    foreach ($expected in $Case.production.PSObject.Properties) {
        if ($interval.Production[0].($expected.Name) -cne $expected.Value) {
            throw "Unexpected production $($expected.Name) for $($Case.id): $($interval.Production[0].($expected.Name))"
        }
    }
}
