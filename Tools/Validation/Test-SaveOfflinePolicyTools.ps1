param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
$hostExecutable = [Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
$saveTool = Join-Path $PSScriptRoot 'Test-SavePolicy.ps1'
$offlineTool = Join-Path $PSScriptRoot 'Test-OfflinePolicy.ps1'
$crossSuite = Join-Path $PSScriptRoot 'Test-SavePolicyCrossCases.ps1'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('MorakMorak Save Offline CLI ' + [Guid]::NewGuid().ToString('N'))
$utf8 = [Text.UTF8Encoding]::new($false,$true)
$scratchInputs = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$direct = [Collections.Generic.List[object]]::new()
$suites = [Collections.Generic.List[object]]::new()
$errors = [Collections.Generic.List[string]]::new()
$sourceHashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$isolatedChecks = 0
$sourceChecks = 0

function ConvertTo-PolicyLiteral([string]$Text) {
    "'" + $Text.Replace("'","''") + "'"
}

function Invoke-PolicyFixtureProcess([string]$Script, [System.Collections.IDictionary]$Parameters) {
    $ErrorActionPreference = 'Continue'
    $PSNativeCommandUseErrorActionPreference = $false
    $arguments = @('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass')
    $needsArrayBinding = $false
    foreach ($value in $Parameters.Values) {
        if ($value -is [array] -and $value.Length -ne 1) { $needsArrayBinding = $true }
    }
    if ($needsArrayBinding) {
        # Windows PowerShell -File binds native arguments as scalars. A
        # PowerShell invocation in a fresh process preserves array arguments.
        $command = [Text.StringBuilder]::new()
        $null = $command.Append('& ').Append((ConvertTo-PolicyLiteral $Script))
        foreach ($name in $Parameters.Keys) {
            $value = $Parameters[$name]
            if ($value -is [bool] -and !$value) { continue }
            $null = $command.Append(' -').Append($name)
            if ($value -is [bool]) { continue }
            if ($value -is [array]) {
                $parts = foreach ($item in $value) { ConvertTo-PolicyLiteral ([string]$item) }
                $null = $command.Append(' @(').Append(($parts -join ',')).Append(')')
            } else {
                $null = $command.Append(' ').Append((ConvertTo-PolicyLiteral ([string]$value)))
            }
        }
        $null = $command.Append([Environment]::NewLine).Append('exit $LASTEXITCODE')
        $arguments += @('-EncodedCommand',[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command.ToString())))
        $launch = 'PowerShellArrayInvocation'
    } else {
        $arguments += @('-File',$Script)
        foreach ($name in $Parameters.Keys) {
            $value = $Parameters[$name]
            if ($value -is [bool] -and !$value) { continue }
            $arguments += "-$name"
            if ($value -isnot [bool]) { $arguments += [string]@($value)[0] }
        }
        $launch = 'PowerShellFile'
    }
    $output = @(& $hostExecutable @arguments 2>&1)
    $code = $LASTEXITCODE
    $body = $output -join [Environment]::NewLine
    $stderr = @($output | Where-Object { $_ -is [System.Management.Automation.ErrorRecord] })
    if ($stderr.Count -gt 0 -or !$body.TrimStart().StartsWith('{',[StringComparison]::Ordinal)) {
        throw "Expected one JSON object from $([IO.Path]::GetFileName($Script)), exit $code. $body"
    }
    $report = ConvertFrom-Json -InputObject $body -ErrorAction Stop
    if ($report.Errors -isnot [array]) { throw "Missing Errors array from $([IO.Path]::GetFileName($Script))." }
    [pscustomobject]@{ExitCode=$code; Report=$report; Launch=$launch}
}

function Get-PolicyInputHash([string]$Path) {
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Write-PolicyCliSeed([string]$Name, [byte[]]$Bytes) {
    $path = Join-Path $scratch $Name
    [IO.File]::WriteAllBytes($path,$Bytes)
    $scratchInputs.Add($path,(Get-PolicyInputHash $path))
    $path
}

try {
    $protectedPaths = @(
        'AI/00_Project/SAVE_POLICY.json','AI/00_Project/OFFLINE_POLICY.json','AI/00_Project/NUMERIC_POLICY.json',
        'AI/00_Project/TIME_POLICY.json','AI/00_Project/IDENTIFIER_POLICY.json',
        'Assets/MorakMorak/Configuration/FeatureDependencies.json','Assets/MorakMorak/Configuration/PrototypeGame.json'
    )
    foreach ($path in $protectedPaths) {
        $absolute = Join-Path $root $path
        $sourceHashes.Add($absolute,(Get-PolicyInputHash $absolute))
    }
    $saveFixturePath = Join-Path $PSScriptRoot 'Fixtures/SavePolicyCases.json'
    $offlineFixturePath = Join-Path $PSScriptRoot 'Fixtures/OfflinePolicyCases.json'
    foreach ($path in @($saveFixturePath,$offlineFixturePath)) { $sourceHashes.Add($path,(Get-PolicyInputHash $path)) }
    $saveFixture = [IO.File]::ReadAllText($saveFixturePath) | ConvertFrom-Json
    $offlineFixture = [IO.File]::ReadAllText($offlineFixturePath) | ConvertFrom-Json
    $null = [IO.Directory]::CreateDirectory($scratch)
    $goodSave = Write-PolicyCliSeed 'valid save.json' $utf8.GetBytes(($saveFixture.progress | ConvertTo-Json -Depth 45 -Compress))
    $saveFixture.progress.saveSchema = 2
    $badSave = Write-PolicyCliSeed 'unsupported save.json' $utf8.GetBytes(($saveFixture.progress | ConvertTo-Json -Depth 45 -Compress))
    $badJson = Write-PolicyCliSeed 'duplicate save key.json' $utf8.GetBytes('{"saveSchema":1,"saveSchema":1}')
    $badEvidence = Write-PolicyCliSeed 'array evidence.json' $utf8.GetBytes('[]')
    $absent = Join-Path $scratch 'missing save.json'
    $actualOffline = Join-Path $root 'AI/00_Project/OFFLINE_POLICY.json'
    $goodOffline = Write-PolicyCliSeed 'valid offline profile.json' ([IO.File]::ReadAllBytes($actualOffline))
    $offlineCandidate = [IO.File]::ReadAllText($actualOffline) | ConvertFrom-Json
    $offlineCandidate.settlement.cap.PSObject.Properties.Remove('seconds')
    $badOffline = Write-PolicyCliSeed 'missing cap seconds.json' $utf8.GetBytes(($offlineCandidate | ConvertTo-Json -Depth 45 -Compress))
    $badEncoding = Write-PolicyCliSeed 'invalid offline utf8.json' ([byte[]]@(0x7b,0xc0,0xaf,0x7d))

    $cases = @(
        @{Name='SaveAuthoredProfile'; Tool=$saveTool; Arguments=@{}; Status='ProfileStructureValidated'}
        @{Name='SaveProgressStructure'; Tool=$saveTool; Arguments=@{ProgressPath=$goodSave}; Status='ProgressStructureValidated'}
        @{Name='SaveWrongOwner'; Tool=$saveTool; Arguments=@{ProgressPath=$goodSave; ExpectedSlotId='slot-0002'}; Code='SaveOwnerMismatch'; Field='#/slotId'; Path=$goodSave}
        @{Name='SaveUnsupportedSchema'; Tool=$saveTool; Arguments=@{ProgressPath=$badSave}; Code='UnsupportedSaveSchema'; Field='#/saveSchema'; Path=$badSave}
        @{Name='SaveDuplicateKey'; Tool=$saveTool; Arguments=@{ProgressPath=$badJson}; Code='DuplicateJsonKey'; Field='#/saveSchema'; Path=$badJson; Offset=16; Unit='utf16'}
        @{Name='SaveMissingInput'; Tool=$saveTool; Arguments=@{ProgressPath=$absent}; Code='InputReadFailed'; Field='#'; Path=$absent}
        @{Name='SaveNonObjectEvidence'; Tool=$saveTool; Arguments=@{ProgressPath=$goodSave; EvidencePath=$badEvidence}; Code='InvalidShape'; Field='#/evidence'; Path=$badEvidence}
        @{Name='SaveAfterRejection'; Tool=$saveTool; Arguments=@{ProgressPath=$goodSave}; Status='ProgressStructureValidated'}
        @{Name='OfflineAuthoredProfile'; Tool=$offlineTool; Arguments=@{}; Status='ProfileStructureValidated'}
        @{Name='OfflineAuthoredRequest'; Tool=$offlineTool; Arguments=@{PolicyPath=$goodOffline; DefinitionPath='Assets/MorakMorak/Configuration/PrototypeGame.json'}; Status='ProfileStructureValidated'; Admission='AvailabilityUnverified'; ExplicitRequest=$true}
        @{Name='OfflineMissingCap'; Tool=$offlineTool; Arguments=@{PolicyPath=$badOffline}; Code='InvalidOfflinePolicy'; Field='#/settlement/cap/seconds'; Path=$badOffline}
        @{Name='OfflineInvalidEncoding'; Tool=$offlineTool; Arguments=@{PolicyPath=$badEncoding}; Code='InvalidEncoding'; Field='#'; Path=$badEncoding; Offset=1; Unit='byte'}
        @{Name='OfflineAfterRejection'; Tool=$offlineTool; Arguments=@{PolicyPath=$goodOffline}; Status='ProfileStructureValidated'}
    )
    foreach ($case in $cases) {
        $parameters = $case.Arguments.Clone()
        $parameters.Add('ProjectRoot',$root)
        if ($case.Tool -ceq $saveTool -and $parameters.ContainsKey('ProgressPath')) {
            $parameters.Add('ExpectedGameId',$saveFixture.gameId)
            if (!$parameters.ContainsKey('ExpectedSlotId')) { $parameters.Add('ExpectedSlotId',$saveFixture.slotId) }
        }
        $call = Invoke-PolicyFixtureProcess $case.Tool $parameters
        $result = $call.Report
        foreach ($source in $scratchInputs.Keys) {
            $isolatedChecks++
            if ((Get-PolicyInputHash $source) -cne $scratchInputs[$source]) { throw "Input bytes changed for $($case.Name): $source" }
        }
        if ([IO.File]::Exists($absent)) { throw "Missing input was created by $($case.Name)." }
        $exit = if ($case.Code) { 1 } else { 0 }
        $status = if ($case.Code) { 'Failed' } else { $case.Status }
        $valid = $call.ExitCode -eq $exit -and $result.Status -ceq $status
        if ($case.Tool -ceq $saveTool) {
            $valid = $valid -and $result.RestoreEvaluated -is [bool] -and !$result.RestoreEvaluated
        } else {
            $valid = $valid -and $result.ProductRuntimeEvaluated -is [bool] -and !$result.ProductRuntimeEvaluated -and
                $result.PayoutEvaluated -is [bool] -and !$result.PayoutEvaluated
        }
        if ($case.Code) {
            $diagnostic = $result.Errors[0]
            $valid = $valid -and $result.Errors.Count -eq 1 -and $diagnostic.Code -ceq $case.Code -and
                $diagnostic.Field -ceq $case.Field -and $diagnostic.InputPath -ceq $case.Path
            if ($case.Unit) { $valid = $valid -and $diagnostic.OffsetUnit -ceq $case.Unit -and $diagnostic.Offset -eq $case.Offset }
        } else {
            $valid = $valid -and $result.Errors.Count -eq 0
            if ($case.Admission) { $valid = $valid -and $result.Admission.Status -ceq $case.Admission }
            if ($case.ExplicitRequest) {
                $valid = $valid -and $result.Admission.Source -ceq 'Explicit' -and $result.Admission.Requested -eq $true
            }
        }
        if (!$valid) { throw "Unexpected result for $($case.Name). $($result | ConvertTo-Json -Depth 8 -Compress)" }
        $direct.Add([pscustomobject]@{Name=$case.Name; Launch=$call.Launch; ExitCode=$call.ExitCode; Code=$case.Code; Field=$case.Field})
    }

    $invokeStandalone = {
        param($Script,$Parameters,$CaseId)
        $call = Invoke-PolicyFixtureProcess $Script $Parameters
        $direct.Add([pscustomobject]@{
            Name=$CaseId; Launch=$call.Launch; ExitCode=$call.ExitCode
            Code=$call.Report.Errors[0].Code; Field=$call.Report.Errors[0].Field
        })
        $call
    }
    foreach ($group in @(
        @{Name='SaveCrossStandalone'; Offline=$false; Ids=@('S01-cross','S10-balance','S18-io-overflow')}
        @{Name='OfflineLedgerStandalone'; Offline=$true; Ids=@('O07-archived-source','O07-same-schema-other-bytes','O10-split-and-retry','O12-current-blocked','O14-expiry-tie')}
    )) {
        $report = & $crossSuite -ProjectRoot $root -OfflineLedger:$group.Offline -CaseIds $group.Ids -InvokeChecker $invokeStandalone -JsonReport |
            ConvertFrom-Json
        if ($report.Cases -ne $group.Ids.Length -or $report.Errors.Count -or ($report.CaseIds -join ',') -cne ($group.Ids -join ',')) {
            throw "Incomplete standalone coverage for $($group.Name)."
        }
    }

    foreach ($suite in @(
        @{Name='CommonInput'; File='Test-SaveOfflineInput.ps1'}
        @{Name='SaveStructure'; File='Test-SavePolicyCases.ps1'; Count=$saveFixture.progressCases.Count+$saveFixture.profileCases.Count}
        @{Name='OfflineStructure'; File='Test-OfflinePolicyCases.ps1'; Count=$offlineFixture.cases.Count}
        @{Name='SaveCross'; File='Test-SavePolicyCrossCases.ps1'; Count=$saveFixture.crossCases.Count; BudgetBoundaries=3}
        @{Name='OfflineLedger'; File='Test-SavePolicyCrossCases.ps1'; Count=$offlineFixture.ledgerCases.Count; Offline=$true}
    )) {
        $parameters = @{ProjectRoot=$root; JsonReport=$true}
        if ($suite.Offline) { $parameters.Add('OfflineLedger',$true) }
        $call = Invoke-PolicyFixtureProcess (Join-Path $PSScriptRoot $suite.File) $parameters
        $report = $call.Report
        if ($call.ExitCode -ne 0 -or $report.Errors.Count -or $report.Cases -lt 1 -or
            ($suite.ContainsKey('Count') -and $report.Cases -ne $suite.Count) -or
            ($suite.BudgetBoundaries -and $report.BudgetBoundaries -ne $suite.BudgetBoundaries)) {
            throw "Incomplete fixture suite $($suite.Name). $($report | ConvertTo-Json -Depth 5 -Compress)"
        }
        $suites.Add([pscustomobject]@{
            Name=$suite.Name; Cases=$report.Cases; BudgetBoundaries=[int]$report.BudgetBoundaries; ExitCode=$call.ExitCode
        })
    }
} catch { $errors.Add($_.Exception.Message) }
finally {
    foreach ($path in $sourceHashes.Keys) {
        $sourceChecks++
        try {
            if ((Get-PolicyInputHash $path) -cne $sourceHashes[$path]) { $errors.Add("Repository input bytes changed: $path") }
        } catch { $errors.Add($_.Exception.Message) }
    }
    foreach ($path in $scratchInputs.Keys) {
        $isolatedChecks++
        try {
            if ((Get-PolicyInputHash $path) -cne $scratchInputs[$path]) { $errors.Add("Isolated input bytes changed: $path") }
        } catch { $errors.Add($_.Exception.Message) }
        [IO.File]::Delete($path)
    }
    if ([IO.Directory]::Exists($scratch)) { [IO.Directory]::Delete($scratch) }
}

[pscustomobject]@{
    StandaloneCases=$direct.Count; StandaloneResults=$direct.ToArray()
    FixtureCases=[int](($suites | Measure-Object Cases -Sum).Sum); FixtureSuites=$suites.ToArray()
    StandaloneInputChecks=$isolatedChecks; RepositoryInputChecks=$sourceChecks; Errors=$errors.ToArray()
    Scope='Read-only host policy CLI and isolated fixture verification.'
} | ConvertTo-Json -Depth 7
if ($errors.Count) { exit 1 }
exit 0
