param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Fixed-input host reference model. No Unity, Scene, sleep, real clock changes or device use.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $ProjectRoot 'Tools/Validation/Test-NumericPolicy.ps1') -ProjectRoot $ProjectRoot -LibraryOnly
$timePolicy = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/TIME_POLICY.json')) | ConvertFrom-Json
$timeFixture = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Fixtures/TimePolicyCases.json')) | ConvertFrom-Json
$culture = [Globalization.CultureInfo]::InvariantCulture
$counterMin = [System.Numerics.BigInteger]::Parse($timePolicy.counterMinimum,$culture)
$counterMax = [System.Numerics.BigInteger]::Parse($timePolicy.counterMaximum,$culture)
$utcMax = [System.Numerics.BigInteger]::Parse($timePolicy.utcTickMaximum,$culture)
$utcTicksPerSecond = [System.Numerics.BigInteger]::Parse($timePolicy.utcTicksPerSecond,$culture)

function Read-Duration([string]$Text, [string]$ErrorCode = 'InvalidDuration') {
    try { Read-Rational $Text }
    catch { if ($_.Exception.Message -eq 'InvalidSign') { throw $ErrorCode }; throw }
}
function Read-Counter([string]$Text) {
    if ($Text.Length -gt 20 -or $Text -notmatch '\A-?(?:0|[1-9][0-9]*)\z') { throw 'CounterOutOfRange' }
    $value = [System.Numerics.BigInteger]::Parse($Text,$culture)
    if ($value -lt $counterMin -or $value -gt $counterMax) { throw 'CounterOutOfRange' }
    $value
}
function Read-UtcTicks([string]$Text) {
    if ($Text.Length -gt 19 -or $Text -notmatch '\A(?:0|[1-9][0-9]*)\z') { throw 'TimestampOutOfRange' }
    $value = [System.Numerics.BigInteger]::Parse($Text,$culture)
    if ($value -gt $utcMax) { throw 'TimestampOutOfRange' }
    $value
}
function Read-TimeSequence([string]$Text) {
    if ($Text.Length -gt 19 -or $Text -notmatch '\A(?:0|[1-9][0-9]*)\z') { throw 'InvalidTimeSequence' }
    $value = [System.Numerics.BigInteger]::Parse($Text,$culture)
    if ($value -gt $counterMax) { throw 'InvalidTimeSequence' }
    $value
}
function Get-MonotonicDelta($Previous,$Current) {
    if ([string]::IsNullOrWhiteSpace($Previous.epoch) -or $Previous.epoch -cne $Current.epoch) { throw 'ClockDomainMismatch' }
    $frequency = Read-Counter $Previous.frequency
    $currentFrequency = Read-Counter $Current.frequency
    if ($frequency -le 0 -or $currentFrequency -le 0) { throw 'InvalidFrequency' }
    if ($frequency -ne $currentFrequency) { throw 'FrequencyChanged' }
    $before = Read-Counter $Previous.counter
    $after = Read-Counter $Current.counter
    if ($after -lt $before) { throw 'CounterRegression' }
    New-Rational ($after - $before) $frequency
}
function Get-UtcGap([string]$Previous,[string]$Current) {
    $before = Read-UtcTicks $Previous
    $after = Read-UtcTicks $Current
    if ($after -lt $before) { return 'ClockRollback:0/1' }
    'Accepted:' + (Get-Canonical (New-Rational ($after - $before) $utcTicksPerSecond))
}
function Convert-UtcText([string]$Text) {
    if ($Text -notmatch '(?:Z|[+-][0-9]{2}:[0-9]{2})\z') { throw 'AmbiguousTimestamp' }
    if ($Text.Length -gt 33 -or $Text -notmatch '\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,7})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z') { throw 'InvalidTimestamp' }
    try { $instant = [DateTimeOffset]::Parse($Text,$culture,[Globalization.DateTimeStyles]::None) }
    catch { throw 'InvalidTimestamp' }
    $instant.UtcDateTime.Ticks.ToString($culture)
}
function Advance-Cycle($Case) {
    $period = Read-Duration $Case.period 'InvalidPeriod'
    if ($period.N.IsZero) { throw 'InvalidPeriod' }
    if ($null -ne $Case.previousPeriod) {
        $previousPeriod = Read-Duration $Case.previousPeriod 'InvalidPeriod'
        if ((Compare-Rational $period $previousPeriod) -ne 0) { throw 'UnsupportedPeriodTransition' }
    }
    $progress = Read-Duration $Case.progress 'InvalidProgress'
    if ((Compare-Rational $progress $period) -ge 0) { throw 'InvalidProgress' }
    $elapsed = Read-Duration $Case.elapsed
    $total = Add-Rational $progress $elapsed
    $count = [System.Numerics.BigInteger]::Divide(($total.N * $period.D),($total.D * $period.N))
    $countValue = New-Rational $count 1
    $remaining = Subtract-Rational $total (Multiply-Rational $countValue $period)
    $count.ToString($culture) + '|' + (Get-Canonical $remaining)
}
function Advance-SplitCycle($Case) {
    $period = Read-Duration $Case.period 'InvalidPeriod'
    if ($period.N.IsZero) { throw 'InvalidPeriod' }
    $progress = Read-Duration $Case.progress 'InvalidProgress'
    if ((Compare-Rational $progress $period) -ge 0) { throw 'InvalidProgress' }
    $count = [System.Numerics.BigInteger]0
    foreach ($part in $Case.parts) {
        $total = Add-Rational $progress (Read-Duration $part)
        $currentCount = [System.Numerics.BigInteger]::Divide(($total.N * $period.D),($total.D * $period.N))
        $count += $currentCount
        $null = New-Rational $count 1
        $progress = Subtract-Rational $total (Multiply-Rational (New-Rational $currentCount 1) $period)
    }
    $count.ToString($culture) + '|' + (Get-Canonical $progress)
}
function Get-TimerStatus($Case) {
    $start = Read-Duration $Case.start
    $duration = Read-Duration $Case.duration
    $now = Read-Duration $Case.now
    if ($duration.N.IsZero) { throw 'InvalidDuration' }
    $end = Add-Rational $start $duration
    if ((Compare-Rational $now $start) -lt 0) { return 'NotStarted|' + (Get-Canonical $duration) }
    if ((Compare-Rational $now $end) -ge 0) { return 'Expired|0/1' }
    'Active|' + (Get-Canonical (Subtract-Rational $end $now))
}
function Get-Allocation($Case) {
    switch ($Case.route) {
        'Running' { $delta = Read-Duration $Case.delta; $text = Get-Canonical $delta; return $text + '|' + $text }
        'GameplayPause' { $null = Read-Duration $Case.delta; return '0/1|0/1' }
        'OfflineAccepted' {
            $raw = Read-Duration $Case.raw
            $approved = Read-Duration $Case.approved
            if ((Compare-Rational $approved $raw) -gt 0) { throw 'InvalidOfflineAllocation' }
            return '0/1|' + (Get-Canonical $approved)
        }
        default { throw 'InvalidTimeRoute' }
    }
}
function Get-LifecycleTransition($Case) {
    $state = $Case.state
    if ($state -notin @('Running','Paused','Suspended','SuspendedPaused')) { throw 'InvalidLifecycleEvent' }
    if ($Case.event -eq 'FocusLost') { return $state + '|NoOp' }
    switch ($Case.event) {
        'Suspend' {
            if ($state -eq 'Running') { return 'Suspended|CaptureRunningAndOpenWall' }
            if ($state -eq 'Paused') { return 'SuspendedPaused|OpenExcludedPausedWall' }
            return $state + '|NoOp'
        }
        'Resume' {
            if ($state -eq 'Suspended') { return 'Running|CloseWallAndReanchor' }
            if ($state -eq 'SuspendedPaused') { return 'Paused|CloseExcludedWallAndReanchor' }
            return $state + '|NoOp'
        }
        'Pause' { if ($state -eq 'Running') { return 'Paused|CaptureRunningAndStop' }; return $state + '|NoOp' }
        'ResumePlay' { if ($state -eq 'Paused') { return 'Running|ReanchorWithoutOffline' }; return $state + '|NoOp' }
        default { throw 'InvalidLifecycleEvent' }
    }
}
function Get-LedgerResult($Case) {
    $sequence = Read-TimeSequence ([string]$Case.sequence)
    $lastSequence = Read-TimeSequence ([string]$Case.lastSequence)
    $take = Read-TimeSequence ([string]$Case.take)
    if ($sequence.IsZero) { throw 'InvalidTimeSequence' }
    $committed = Read-Duration $Case.committed
    $pending = @($Case.pending | ForEach-Object { Read-Duration $_ })
    $pendingTotal = New-Rational 0 1
    foreach ($part in $pending) { $pendingTotal = Add-Rational $pendingTotal $part }
    if ($sequence -le $lastSequence) {
        return (Get-Canonical $committed) + '|' + (Get-Canonical $pendingTotal) + '|' + $pending.Count + '|AlreadyApplied'
    }
    if ($sequence -ne ($lastSequence + [System.Numerics.BigInteger]1)) { throw 'OutOfOrder' }
    if ($take -gt $pending.Count) { throw 'InvalidTimeSequence' }
    if ($take -gt $timePolicy.maxSegmentsPerBatch) { throw 'TimeBatchLimitExceeded' }
    if (-not $Case.success) { return (Get-Canonical $committed) + '|' + (Get-Canonical $pendingTotal) + '|' + $pending.Count + '|Deferred' }
    $prefix = New-Rational 0 1
    for ($i = 0; $i -lt [int]$take; $i++) { $prefix = Add-Rational $prefix $pending[$i] }
    $newCommitted = Add-Rational $committed $prefix
    $newPending = Subtract-Rational $pendingTotal $prefix
    if ((Compare-Rational (Add-Rational $committed $pendingTotal) (Add-Rational $newCommitted $newPending)) -ne 0) { throw 'ReferenceConservationFailure' }
    (Get-Canonical $newCommitted) + '|' + (Get-Canonical $newPending) + '|' + ($pending.Count - [int]$take) + '|Applied'
}
function Get-CapturedDuration($Case) {
    $pending = Read-Duration $Case.pending
    $previous = $Case.previous
    foreach ($sample in $Case.samples) {
        $delta = Get-MonotonicDelta $previous $sample
        $pending = Add-Rational $pending $delta
        $previous = $sample
    }
    (Get-Canonical $pending) + '|' + $previous.counter
}
function Get-OrderedEvents($Case) {
    if (@($Case.events).Count -gt $timePolicy.maxSegmentsPerBatch) { throw 'TimeBatchLimitExceeded' }
    $sorted = [Collections.Generic.List[object]]::new()
    foreach ($event in $Case.events) {
        $priority = [Array]::IndexOf(@($timePolicy.sameTimeOrder),$event.kind)
        if ($priority -lt 0) { throw 'InvalidTimeSequence' }
        $candidate = [PSCustomObject]@{ Time = (Read-Duration $event.time); Priority = $priority; Sequence = (Read-TimeSequence ([string]$event.sequence)); Id = $event.id }
        $index = 0
        while ($index -lt $sorted.Count) {
            $other = $sorted[$index]
            $comparison = Compare-Rational $candidate.Time $other.Time
            if ($comparison -eq 0) {
                $comparison = $candidate.Priority.CompareTo($other.Priority)
                if ($comparison -eq 0) { $comparison = $candidate.Sequence.CompareTo($other.Sequence) }
            }
            if ($comparison -eq 0) { throw 'InvalidTimeSequence' }
            if ($comparison -lt 0) { break }
            $index++
        }
        $sorted.Insert($index,$candidate)
    }
    @($sorted | ForEach-Object Id) -join ','
}

if ($timePolicy.timeSchema -ne 1 -or $timePolicy.discardUnprocessedElapsed -ne $false -or
    $timePolicy.durationRepresentation -ne 'ExactNonNegativeRationalSeconds' -or
    $timePolicy.utcTicksPerSecond -ne '10000000' -or $timePolicy.maxSegmentsPerBatch -ne 128 -or
    $timePolicy.utcTickMinimum -ne '0' -or $timePolicy.requireVerifiedMonotonicSource -ne $true -or
    ($timePolicy.clockDomains -join '|') -cne 'ActivePlay|Simulation' -or
    $timePolicy.rollback -ne 'ZeroWithClockRollbackDiagnosticAndReanchor' -or
    $timeFixture.timeSchema -ne $timePolicy.timeSchema -or
    $timePolicy.implementationStatus -notin @('design-only','code-written-awaiting-unity-tests','policy-tests-verified') -or $null -ne $timePolicy.offlineRewardCapSeconds) { throw 'Invalid time policy contract' }
$failures = [Collections.Generic.List[string]]::new()
$passed = 0
$errorCases = 0
$timer = [Diagnostics.Stopwatch]::StartNew()
foreach ($timeCase in $timeFixture.cases) {
    $script:operationCount = 0
    $before = $timeCase | ConvertTo-Json -Depth 12 -Compress
    $actual = $null
    $actualError = $null
    try {
        switch ($timeCase.op) {
            'Monotonic' { $actual = Get-Canonical (Get-MonotonicDelta $timeCase.previous $timeCase.current) }
            'UtcGap' { $actual = Get-UtcGap $timeCase.previous $timeCase.current }
            'UtcText' { $actual = Convert-UtcText $timeCase.text }
            'Cycle' { $actual = Advance-Cycle $timeCase }
            'SplitCycle' { $actual = Advance-SplitCycle $timeCase }
            'Timer' { $actual = Get-TimerStatus $timeCase }
            'Allocation' { $actual = Get-Allocation $timeCase }
            'Lifecycle' { $actual = Get-LifecycleTransition $timeCase }
            'Ledger' { $actual = Get-LedgerResult $timeCase }
            'Capture' { $actual = Get-CapturedDuration $timeCase }
            'Order' { $actual = Get-OrderedEvents $timeCase }
            default { throw 'Unknown reference operation' }
        }
    } catch { $actualError = $_.Exception.Message }
    $after = $timeCase | ConvertTo-Json -Depth 12 -Compress
    if ($before -cne $after) { $failures.Add("$($timeCase.id): input mutated") }
    if ($null -ne $timeCase.error) {
        $errorCases++
        if ($actualError -eq $timeCase.error) { $passed++ }
        else { $failures.Add("$($timeCase.id): expected $($timeCase.error), got $actualError / $actual") }
    } elseif ($null -eq $actualError -and [string]$actual -ceq $timeCase.expected) { $passed++ }
    else { $failures.Add("$($timeCase.id): expected $($timeCase.expected), got $actual / $actualError") }
}
$timer.Stop()
[PSCustomObject]@{
    TimeSchema = $timePolicy.timeSchema
    Cases = @($timeFixture.cases).Count
    Passed = $passed
    ExpectedErrorCases = $errorCases
    InputPreservationChecks = @($timeFixture.cases).Count
    Failed = $failures.Count
    Failures = @($failures.ToArray())
    Errors = @($failures.ToArray())
    HostElapsedMilliseconds = $timer.ElapsedMilliseconds
    Scope = 'Fixed-input .NET/PowerShell reference model; no real sleeping, Unity, lifecycle callback or device verification.'
} | ConvertTo-Json -Depth 5
if ($failures.Count -gt 0) { exit 1 }
