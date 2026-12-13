param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$OutputPath
)

# Strict aggregate: known findings remain visible and retain exit code 1.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$checks = @(
    'StaticProject','ProjectBaseline','RuleDocuments','Architecture','NumericPolicy','TimePolicy','IdentifierPolicy',
    'SavePolicy','OfflinePolicy','SaveOfflinePolicyTools',
    'FeatureGraph','FeatureGraphTools','FeatureConfiguration','PrototypePolicy','PrototypePolicyTools','PrototypeGame',
    'PresentationPackage','PresentationTools','PlayerThemeMedia','ThemeSchemaV2Design','Phase02Contracts',
    'Roadmap02InventoryTools','AndroidPreparation','AndroidPreparationTools','FeaturePreparationTools','CSharpAnalysis','ValidationTools'
)
$results = [Collections.Generic.List[object]]::new()
$newFindings = [Collections.Generic.List[object]]::new()
$knownFindings = [Collections.Generic.List[object]]::new()
$registered = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'KnownFindings.json')) | ConvertFrom-Json
if ($registered.schemaVersion -ne 1) { throw 'Unsupported known findings registry' }
$knownIndex = @{}
foreach ($finding in $registered.findings) {
    if ($finding.status -ne 'open' -or [string]::IsNullOrWhiteSpace($finding.followup) -or
        -not (Test-Path -LiteralPath (Join-Path $ProjectRoot $finding.sourceTask)) -or $knownIndex.ContainsKey($finding.message)) {
        throw 'Invalid or duplicate known finding registration'
    }
    $knownIndex[$finding.message] = $finding
}
foreach ($check in $checks) {
    $scriptPath = Join-Path $PSScriptRoot ("Test-$check.ps1")
    # Capture a failed child without allowing stderr to terminate the remaining checks.
    $ErrorActionPreference = 'Continue'
    $raw = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -ProjectRoot $ProjectRoot 2>&1)
    $childCode = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    $report = $null
    $rawText = ($raw | ForEach-Object { $_.ToString() }) -join [Environment]::NewLine
    try { $report = $rawText | ConvertFrom-Json }
    catch {
        $newFindings.Add([PSCustomObject]@{Check=$check; Code='ToolFailure'; Message=$rawText.Substring(0,[Math]::Min(4000,$rawText.Length))})
    }
    $results.Add([PSCustomObject]@{Check=$check; ExitCode=$childCode; Report=$report})
    # A JSON array can pass PowerShell's PSCustomObject type test.
    if (!$rawText.TrimStart().StartsWith('{', [StringComparison]::Ordinal) -or $null -eq $report -or
        $report -isnot [pscustomobject] -or $report.PSObject.Properties.Name -notcontains 'Errors' -or $report.Errors -isnot [array]) {
        $newFindings.Add([PSCustomObject]@{Check=$check; Code='ToolFailure'; Message='Expected a JSON object with an Errors array; empty/null/malformed reports cannot pass.'})
        continue
    }
    $errors = @($report.Errors)
    foreach ($errorValue in $errors) {
        if ($null -eq $errorValue) { continue }
        $message = if ($errorValue -is [string]) { $errorValue } else { $errorValue | ConvertTo-Json -Depth 5 -Compress }
        $normalized = $message.Replace(($ProjectRoot.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar),'').Replace('\','/')
        if ($check -eq 'ProjectBaseline' -and $knownIndex.ContainsKey($normalized)) {
            $knownFindings.Add($knownIndex[$normalized])
        } else { $newFindings.Add([PSCustomObject]@{Check=$check; Code='ValidationFinding'; Message=$normalized}) }
    }
    if ($childCode -ne 0 -and @($errors | Where-Object { $null -ne $_ }).Count -eq 0) {
        $newFindings.Add([PSCustomObject]@{Check=$check; Code='ToolOrCaseFailure'; Message="Exit $childCode; inspect the full child report."})
    }
}
$observedIds = @($knownFindings | ForEach-Object { $_.id })
$notObserved = @($registered.findings | Where-Object { $_.id -notin $observedIds } | ForEach-Object { $_.id })
$status = if ($newFindings.Count -gt 0) { 'Failed' } elseif ($knownFindings.Count -gt 0) { 'KnownFindingsOnly' } else { 'Passed' }
$result = [PSCustomObject]@{
    Status=$status; ExitCode=$(if ($status -eq 'Passed') {0} else {1})
    NewFindingCount=$newFindings.Count; KnownFindingCount=$knownFindings.Count
    NewFindings=@($newFindings.ToArray()); KnownFindings=@($knownFindings.ToArray())
    RegisteredButNotObserved=$notObserved; Checks=@($results.ToArray())
    Scope='Read-only host project validation and isolated non-Scene fixtures; no Unity/compiler/Test Runner/build.'
}
$json = $result | ConvertTo-Json -Depth 25
if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
    $target = if ([IO.Path]::IsPathRooted($OutputPath)) { [IO.Path]::GetFullPath($OutputPath) }
        else { [IO.Path]::GetFullPath((Join-Path $ProjectRoot $OutputPath)) }
    $rootPrefix = $ProjectRoot.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if (-not $target.StartsWith($rootPrefix,[StringComparison]::OrdinalIgnoreCase)) { throw 'Output must stay inside ProjectRoot' }
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
    [IO.File]::WriteAllText($target,$json + [Environment]::NewLine,[Text.UTF8Encoding]::new($false))
}
$json
if ($result.ExitCode -ne 0) { exit 1 }
