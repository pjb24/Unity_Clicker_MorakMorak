param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Tests only the inventory tool's phase routing with isolated metadata stubs, never C#/NUnit.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$fixtureRoot = Join-Path $ProjectRoot ('.utmp/roadmap02-inventory-' + [Guid]::NewGuid().ToString('N'))
$results = [Collections.Generic.List[object]]::new()
$utf8 = New-Object Text.UTF8Encoding($false)
function Write-Case([string]$Root, [string]$Relative, [string]$Text) {
    $target = Join-Path $Root $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
    [IO.File]::WriteAllText($target, $Text, $utf8)
}
function Digest([string]$Root) {
    return (@(Get-ChildItem -LiteralPath $Root -File -Recurse | Sort-Object FullName | ForEach-Object {
        $_.FullName.Substring($Root.Length) + ':' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }) -join '|')
}
$sourcePath = Join-Path $PSScriptRoot 'Test-Phase02Contracts.ps1'
$sourceHash = (Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
$protectedPaths = @('Test-Phase02Contracts.ps1','Test-Roadmap02InventoryTools.ps1','Roadmap02Verification.json','Phase02Verification.json','Phase03Verification.json')
$protectedHashes = @{}
foreach ($relative in $protectedPaths) { $protectedHashes[$relative] = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $relative) -Algorithm SHA256).Hash }
$validCases = @('Phase1Only','Phase1And2','Phase1And2And3','Phase3Only')
$cases = $validCases + @('InvalidPhase','MissingPhase','StringPhase','InvalidRoadmap','InvalidStep','MissingStep','StringStep',
    'DuplicateSuite','CrossManifestDuplicate','MissingSuite','UnmappedSuite','MissingContract','UnknownAttribute','NoMethods','AnalysisFailure','StringSchema')
try {
    foreach ($name in $cases) {
        $root = Join-Path $fixtureRoot $name
        Write-Case $root 'Tools/Validation/Test-Phase02Contracts.ps1' ([IO.File]::ReadAllText($sourcePath))
        foreach ($helper in @('FeatureMutation.Manifest.ps1','FeatureConfiguration.Validation.ps1')) {
            Write-Case $root ('Tools/Validation/'+$helper) ([IO.File]::ReadAllText((Join-Path $PSScriptRoot $helper)))
        }
        Write-Case $root 'Tools/Validation/Roadmap02Phase02Mutations.json' '{"schemaVersion":1,"roadmap":2,"phase":2,"mutations":[]}'
        Write-Case $root 'Tools/Validation/Roadmap02Phase03Mutations.json' '{"schemaVersion":1,"roadmap":2,"phase":3,"mutations":[]}'
        $old = [ordered]@{ suites=@(@{file='OldTests.cs';phase=1;contract='Historical fixture'},
            @{file='OldStateTests.cs';phase=2;contract='Historical phase2 fixture'});caseSources=@();mutations=@() }
        $old.schemaVersion = 1
        Write-Case $root 'Tools/Validation/Phase02Verification.json' ($old | ConvertTo-Json -Depth 6)
        Write-Case $root 'Tools/Validation/Phase03Verification.json' '{"schemaVersion":1,"suites":[{"file":"OldThemeTests.cs","phase":3,"step":1,"contract":"Historical phase3 fixture"}],"mutations":[]}'
        $suites = @()
        if ($name -ne 'Phase3Only') { $suites += @{file='PolicyTests.cs';roadmap=2;phase=1;step=6;contract='Policy fixture'} }
        if ($name -notin @('Phase1Only','Phase3Only')) { $suites += @{file='StateTests.cs';roadmap=2;phase=2;step=2;contract='Gameplay fixture'} }
        $hasPhase3 = $name -notin @('Phase1Only','Phase1And2')
        if ($hasPhase3) { $suites += @{file='AndroidTests.cs';roadmap=2;phase=3;step=3;contract='Android fixture'} }
        $phase3Suite = @($suites | Where-Object { $_.file -eq 'AndroidTests.cs' }) | Select-Object -First 1
        $expectedError = $null
        switch ($name) {
            'InvalidPhase' { $phase3Suite.phase=4; $expectedError='Roadmap 2 suites require' }
            'MissingPhase' { $phase3Suite.Remove('phase'); $expectedError='Roadmap 2 suites require' }
            'StringPhase' { $phase3Suite.phase='3'; $expectedError='Roadmap 2 suites require' }
            'InvalidRoadmap' { $phase3Suite.roadmap=1; $expectedError='Roadmap 2 suites require' }
            'InvalidStep' { $phase3Suite.step=0; $expectedError='Roadmap 2 suites require' }
            'MissingStep' { $phase3Suite.Remove('step'); $expectedError='Roadmap 2 suites require' }
            'StringStep' { $phase3Suite.step='3'; $expectedError='Roadmap 2 suites require' }
            'DuplicateSuite' { $suites += $phase3Suite; $expectedError='Duplicate or undocumented suite' }
            'CrossManifestDuplicate' { $phase3Suite.file='OldThemeTests.cs'; $expectedError='Duplicate or undocumented suite' }
            'MissingSuite' { $expectedError='Missing suite AndroidTests.cs' }
            'UnmappedSuite' { $suites=@($suites | Where-Object { $_.file -ne 'AndroidTests.cs' }); $expectedError='Unmapped NUnit suite: AndroidTests.cs' }
            'MissingContract' { $phase3Suite.Remove('contract'); $expectedError='Duplicate or undocumented suite' }
            'UnknownAttribute' { $expectedError='Unresolved TestCaseSource: TestCaseSource("MissingProvider")' }
            'NoMethods' { $expectedError='No NUnit methods found' }
            'AnalysisFailure' { $expectedError='CSharpAnalysis failed; cannot inventory unbound sources' }
            'StringSchema' { $expectedError='Unsupported Roadmap 2 verification manifest' }
        }
        $schema = if ($name -eq 'StringSchema') {'1'} else {1}
        Write-Case $root 'Tools/Validation/Roadmap02Verification.json' (@{schemaVersion=$schema;suites=$suites} | ConvertTo-Json -Depth 6)
        $methods = @(@{File='OldTests.cs';Class='OldTests';Method='Old';Attributes=@(1..389 | ForEach-Object { 'TestCase(1)' })},
            @{File='OldStateTests.cs';Class='OldStateTests';Method='State';Attributes=@(1..5 | ForEach-Object { 'TestCase(1)' })},
            @{File='OldThemeTests.cs';Class='OldThemeTests';Method='Theme';Attributes=@(1..7 | ForEach-Object { 'TestCase(1)' })})
        if ($name -ne 'Phase3Only') { $methods += @{File='PolicyTests.cs';Class='PolicyTests';Method='Policy';Attributes=@('Test','TestCase(1)','TestCase(2)')} }
        if ($name -notin @('Phase1Only','Phase3Only')) { $methods += @{File='StateTests.cs';Class='StateTests';Method='State';Attributes=@('Test','TestCase(1)')} }
        if ($hasPhase3 -and $name -ne 'MissingSuite') {
            $attributes = if ($name -eq 'UnknownAttribute') { @('TestCaseSource("MissingProvider")') } else { @('Test','TestCase(1)','TestCase(2)','TestCase(3)') }
            $methods += @{File='AndroidTests.cs';Class='AndroidTests';Method='Android';Attributes=$attributes}
        }
        if ($name -eq 'NoMethods') { $methods=@() }
        $metadata = @{TestMethods=$methods} | ConvertTo-Json -Depth 8 -Compress
        $analysisExit = if ($name -eq 'AnalysisFailure') {1} else {0}
        $stub = 'param([string]$ProjectRoot)' + "`n" + "@'`n" + $metadata + "`n'@`nexit " + $analysisExit + "`n"
        Write-Case $root 'Tools/Validation/Test-CSharpAnalysis.ps1' $stub
        $before = Digest $root
        $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $root
        $code = $LASTEXITCODE
        $report = ($raw -join "`n") | ConvertFrom-Json
        $preserved = $before -ceq (Digest $root)
        $passed = if ($name -in $validCases) {
            $expectedPolicy = if ($name -eq 'Phase3Only') {0} else {3}
            $expectedState = if ($name -in @('Phase1Only','Phase3Only')) {0} else {2}
            $expectedAndroid = if ($hasPhase3) {4} else {0}
            $androidRows = @($report.Methods | Where-Object { $_.File -eq 'AndroidTests.cs' })
            $routing = if ($hasPhase3) { $androidRows.Count -eq 1 -and $androidRows[0].Roadmap -eq 2 -and $androidRows[0].Phase -eq 3 -and $androidRows[0].Step -eq 3 } else { $androidRows.Count -eq 0 }
            $code -eq 0 -and $report.Errors.Count -eq 0 -and $report.Phase1PlannedCases -eq 389 -and
                $report.Phase2PlannedCases -eq 5 -and $report.Phase3PlannedCases -eq 7 -and
                $report.Roadmap2Phase1PlannedCases -eq $expectedPolicy -and $report.Roadmap2Phase2PlannedCases -eq $expectedState -and
                $report.Roadmap2Phase3PlannedCases -eq $expectedAndroid -and $routing -and
                $report.TotalPlannedCases -eq (401 + $expectedPolicy + $expectedState + $expectedAndroid) -and
                $null -eq $report.ActualDiscovered -and $null -eq $report.ActualExecuted -and !$report.NUnitExecuted
        } else {
            $code -eq 1 -and @($report.Errors | Where-Object { $_.StartsWith($expectedError, [StringComparison]::Ordinal) }).Count -eq 1
        }
        $results.Add([pscustomobject]@{ Name=$name; ExitCode=$code; Passed=($passed -and $preserved); InputsPreserved=$preserved; ExpectedError=$expectedError; Errors=$report.Errors })
    }
} finally {
    $resolved = [IO.Path]::GetFullPath($fixtureRoot)
    $allowed = [IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe fixture cleanup target' }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
$failed = @($results | Where-Object { !$_.Passed })
$issues = @($failed | ForEach-Object { 'Inventory fixture failed: ' + $_.Name })
if ((Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash -cne $sourceHash) { $issues += 'Inventory tool changed during fixtures' }
foreach ($relative in $protectedPaths) {
    if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $relative) -Algorithm SHA256).Hash -cne $protectedHashes[$relative]) { $issues += 'Original input changed during fixtures: ' + $relative }
}
[pscustomobject]@{ Cases=$results.Count; Passed=($results.Count-$failed.Count); Results=@($results.ToArray()); Errors=@($issues); NUnitExecuted=$false;
    Scope='Isolated host metadata/manifest fixtures and exit codes; no actual CSharpAnalysis, Unity, compiler, Test Runner or Scene access.' } | ConvertTo-Json -Depth 7
if ($issues.Count -gt 0) { exit 1 }
