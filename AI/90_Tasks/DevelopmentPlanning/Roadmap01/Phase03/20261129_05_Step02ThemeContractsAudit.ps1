param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
$toolCases = [Collections.Generic.List[object]]::new()
$taskFolder = 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
function Read-AuditJson([string]$path) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $path)) | ConvertFrom-Json }
function Hash-AuditFile([string]$path) { (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $path) -Algorithm SHA256).Hash }
$baseline = Read-AuditJson ($taskFolder + '20261129_04_Step01ThemePolicyAudit.json')
$baselineFiles = @($baseline.PreservedFileHashes)
$oldSources = @($baselineFiles | Where-Object { $_.Path.EndsWith('.cs') })
$changedSources = @($oldSources | Where-Object { (Hash-AuditFile $_.Path) -cne $_.SHA256 } | ForEach-Object Path)
if ($oldSources.Count -ne 72 -or $changedSources.Count) { $errors.Add('Existing Phase 1/2 C# source baseline changed') }
$changedBaselineFiles = @($baselineFiles | Where-Object { (Hash-AuditFile $_.Path) -cne $_.SHA256 } | ForEach-Object Path)
$allowedChanges = @('Tools/Validation/Test-Phase02Contracts.ps1','Tools/Validation/README.md')
foreach ($path in $changedBaselineFiles) {
    if ($path -notin $allowedChanges) { $errors.Add('Unexpected baseline change: ' + $path) }
}
$sourceFiles = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$sourceHashes = @($sourceFiles | Sort-Object FullName | ForEach-Object {
    [pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
})
$oldPaths = @($oldSources | ForEach-Object Path)
$newSources = @($sourceHashes | Where-Object { $_.Path -notin $oldPaths } | ForEach-Object Path)
if ($sourceFiles.Count -ne 89 -or $newSources.Count -ne 17) { $errors.Add('Unexpected Step 2 source inventory') }
foreach ($path in $newSources) {
    if (!(Test-Path -LiteralPath (Join-Path $ProjectRoot ($path + '.meta')))) { $errors.Add('Missing metadata: ' + $path) }
}
$inventoryRaw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit = $LASTEXITCODE
$inventory = ($inventoryRaw -join "`n") | ConvertFrom-Json
if ($inventoryExit -ne 0 -or $inventory.Errors.Count -ne 0 -or $inventory.Phase1PlannedCases -ne 389 -or $inventory.Phase2PlannedCases -ne 393 -or $inventory.Phase3PlannedCases -lt 1) {
    $errors.Add('Static suite inventory failed')
}
$static = Read-AuditJson ($taskFolder + '20261129_05_Step02StaticValidationSummary.json')
if ($static.Status -notin @('Passed','KnownFindingsOnly') -or $static.NewFindingCount -ne 0 -or $static.Checks.Count -ne 14) { $errors.Add('Full static validation has missing checks or new findings') }
$fixtureRoot = Join-Path $ProjectRoot ('.utmp/Phase03Inventory-' + [Guid]::NewGuid().ToString('N'))
try {
    [IO.Directory]::CreateDirectory($fixtureRoot) | Out-Null
    foreach ($caseName in @('UnsupportedSchema','DuplicateSuite','MissingSuite','WrongPhase','MissingFile')) {
        $manifest = Read-AuditJson 'Tools/Validation/Phase03Verification.json'
        switch ($caseName) {
            'UnsupportedSchema' { $manifest.schemaVersion = 2 }
            'DuplicateSuite' { $manifest.suites = @($manifest.suites) + @($manifest.suites[0]) }
            'MissingSuite' { $manifest.suites = @($manifest.suites | Select-Object -Skip 1) }
            'WrongPhase' { $manifest.suites[0].phase = 2 }
        }
        $fixturePath = Join-Path $fixtureRoot ($caseName + '.json')
        if ($caseName -ne 'MissingFile') { [IO.File]::WriteAllText($fixturePath,($manifest | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false)) }
        $relativePath = $fixturePath.Substring($ProjectRoot.Length+1).Replace('\','/')
        $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot -Phase3ManifestPath $relativePath
        $caseExit = $LASTEXITCODE
        $report = ($raw -join "`n") | ConvertFrom-Json
        $expected = switch ($caseName) {
            'UnsupportedSchema' { 'Unsupported Phase 3 verification manifest' }
            'DuplicateSuite' { 'Duplicate or undocumented suite' }
            'MissingSuite' { 'Unmapped NUnit suite' }
            'WrongPhase' { 'Phase 3 suites require phase 3' }
            'MissingFile' { 'Could not find file' }
        }
        $diagnostic = @($report.Errors) -join ' | '
        $passed = $caseExit -eq 1 -and $report.Errors.Count -gt 0
        if ($caseName -ne 'MissingFile') { $passed = $passed -and $diagnostic.Contains($expected) }
        $toolCases.Add([pscustomobject]@{Case=$caseName;ExitCode=$caseExit;Passed=$passed;Diagnostic=$diagnostic})
        if (!$passed) { $errors.Add('Inventory tool failed to reject fixture: ' + $caseName) }
    }
}
finally {
    $resolved = [IO.Path]::GetFullPath($fixtureRoot)
    $allowedRoot = [IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowedRoot,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'Phase03Inventory-*') { throw 'Unsafe fixture cleanup target' }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
$analysis = @($static.Checks | Where-Object { $_.Check -ceq 'CSharpAnalysis' })
$documentResults = [Collections.Generic.List[object]]::new()
foreach ($check in @('StaticProject','RuleDocuments','Architecture')) {
    $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot ('Tools/Validation/Test-' + $check + '.ps1')) -ProjectRoot $ProjectRoot
    $code = $LASTEXITCODE
    $report = ($raw -join "`n") | ConvertFrom-Json
    $documentResults.Add([pscustomobject]@{Check=$check;ExitCode=$code;Errors=$report.Errors})
    if ($code -ne 0 -or $report.Errors.Count -ne 0) { $errors.Add('Final document check failed: ' + $check) }
}
[pscustomobject]@{
    Date='2026-11-29'; Task='Roadmap01.Phase03.Step02'; Status=$(if ($errors.Count) {'Failed'} else {'CompletePrepared'})
    CompletedSubsteps=@('2-1 immutable values','2-2 pure validation','2-3 NUnit and static preparation')
    ExistingCSharpSources=$oldSources.Count; ChangedExistingSources=$changedSources; NewCSharpSources=$newSources; CurrentCSharpSources=$sourceFiles.Count
    SourceHashes=$sourceHashes; ChangedBaselineFiles=$changedBaselineFiles
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
    Phase1PlannedCases=$inventory.Phase1PlannedCases; Phase2PlannedCases=$inventory.Phase2PlannedCases; Phase3PlannedCases=$inventory.Phase3PlannedCases; TotalPlannedCases=$inventory.TotalPlannedCases
    NewSuites=@($inventory.Methods | Where-Object { $_.Phase -eq 3 }); TestMethods=$inventory.Methods.Count
    InventoryToolFixtureCases=@($toolCases.ToArray()); CSharpStaticErrors=$analysis[0].Report.Errors; CSharpStaticWarnings=$analysis[0].Report.Warnings
    FinalDocumentChecks=@($documentResults.ToArray())
    FullStaticValidation=[pscustomobject]@{Status=$static.Status;ExitCode=$static.ExitCode;Checks=$static.Checks.Count;NewFindingCount=$static.NewFindingCount;KnownFindingCount=$static.KnownFindingCount}
    PriorUserNUnitSuccess=782; NewNUnitActualDiscovered=$null; NewNUnitActualExecuted=$null; NewNUnitActualPassed=$null
    NUnitExecutedByAI=$false; UnityExecutedByAI=$false; BuildExecutedByAI=$false; SceneOperationsByAI=$false; AdditionalManualWorkRequiredNow=$false
    Scope='Pure contract/validator and NUnit written/static preparation only. Actual NUnit/Unity verification is Phase 3 Step 9.'
    Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 12
if ($errors.Count) { exit 1 }
