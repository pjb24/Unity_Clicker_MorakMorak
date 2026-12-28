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
$manifestHelpers = @('FeatureMutation.Manifest.ps1','FeatureConfiguration.Validation.ps1')
$protectedPaths = @('Test-Phase02Contracts.ps1','Test-Roadmap02InventoryTools.ps1','Roadmap02Verification.json','Roadmap03Verification.json','Phase02Verification.json','Phase03Verification.json') + $manifestHelpers
$protectedHashes = @{}
foreach ($relative in $protectedPaths) { $protectedHashes[$relative] = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $relative) -Algorithm SHA256).Hash }
$roadmap3Phase3Cases = @('Roadmap3Phase3Only','Roadmap3AllPhases')
$roadmap3Phase3Failures = @(
    'Roadmap3Phase3DuplicateSuite','Roadmap3Phase3CrossManifestDuplicate','Roadmap3Phase3StringPhase',
    'Roadmap3Phase3MissingSuite','Roadmap3Phase3UnregisteredMetadata'
)
$validCases = @('Phase1Only','Phase1And2','Phase1And2And3','Phase3Only','Roadmap3ValidEntry','Roadmap3ProviderEntry','Roadmap3MixedPhases') + $roadmap3Phase3Cases
$roadmap3RoutingFailures = @(
    'Roadmap3MissingRoadmap','Roadmap3StringRoadmap','Roadmap3MissingPhase','Roadmap3StringPhase',
    'Roadmap3DuplicateSuite','Roadmap3DuplicateRoadmap1','Roadmap3DuplicateRoadmap1Phase3','Roadmap3DuplicateRoadmap2',
    'Roadmap3MissingMetadata','Roadmap3UnregisteredMetadata','Roadmap3UnknownProvider','Roadmap3ChangedProviderAnchor',
    'Roadmap3Phase2Duplicate','Roadmap3Phase2InvalidStep','Roadmap3Phase2MissingSuite'
) + $roadmap3Phase3Failures
$cases = $validCases + @('InvalidPhase','MissingPhase','StringPhase','InvalidRoadmap','InvalidStep','MissingStep','StringStep',
    'DuplicateSuite','CrossManifestDuplicate','MissingSuite','UnmappedSuite','MissingContract','UnknownAttribute','NoMethods','AnalysisFailure','StringSchema',
    'Roadmap3PathEscape','Roadmap3WrongExtension','Roadmap3MissingFile','Roadmap3WrongSchema','Roadmap3WrongSuitesShape',
    'Roadmap3WrongNumber','Roadmap3WrongPhase','Roadmap3MissingStep','Roadmap3StringStep','Roadmap3DecimalStep','Roadmap3ZeroStep',
    'Roadmap3SuitePath','Roadmap3BlankContract','Roadmap3DuplicateKey') + $roadmap3RoutingFailures
try {
    foreach ($name in $cases) {
        $root = Join-Path $fixtureRoot $name
        Write-Case $root 'Tools/Validation/Test-Phase02Contracts.ps1' ([IO.File]::ReadAllText($sourcePath))
        foreach ($helper in $manifestHelpers) {
            Write-Case $root ('Tools/Validation/'+$helper) ([IO.File]::ReadAllText((Join-Path $PSScriptRoot $helper)))
        }
        Write-Case $root 'Tools/Validation/Roadmap02Phase02Mutations.json' '{"schemaVersion":1,"roadmap":2,"phase":2,"mutations":[]}'
        Write-Case $root 'Tools/Validation/Roadmap02Phase03Mutations.json' '{"schemaVersion":1,"roadmap":2,"phase":3,"mutations":[]}'
        $old = [ordered]@{ suites=@(@{file='OldTests.cs';phase=1;contract='Historical fixture'},
            @{file='OldStateTests.cs';phase=2;contract='Historical phase2 fixture'});caseSources=@();mutations=@() }
        $old.schemaVersion = 1
        if ($name -in @('Roadmap3ProviderEntry','Roadmap3ChangedProviderAnchor')) {
            $old.caseSources = @(@{
                attribute='TestCaseSource("FixtureCases")'
                fixture='Tools/Validation/Fixtures/InventoryProviderCases.json'
                providerAnchor='FixtureCases()'
            })
            $providerAnchor = if ($name -eq 'Roadmap3ProviderEntry') { 'FixtureCases()' } else { 'RenamedCases()' }
            Write-Case $root 'Assets/MorakMorak/Tests/EditMode/PolicyCases.cs' $providerAnchor
            Write-Case $root 'Tools/Validation/Fixtures/InventoryProviderCases.json' '{"cases":[{"id":"one"},{"id":"two"},{"id":"three"},{"id":"four"}]}'
        }
        Write-Case $root 'Tools/Validation/Phase02Verification.json' ($old | ConvertTo-Json -Depth 6)
        Write-Case $root 'Tools/Validation/Phase03Verification.json' '{"schemaVersion":1,"suites":[{"file":"OldThemeTests.cs","phase":3,"step":1,"contract":"Historical phase3 fixture"}],"mutations":[]}'
        $suites = @()
        if ($name -ne 'Phase3Only') { $suites += @{file='PolicyTests.cs';roadmap=2;phase=1;step=6;contract='Policy fixture'} }
        if ($name -notin @('Phase1Only','Phase3Only')) { $suites += @{file='StateTests.cs';roadmap=2;phase=2;step=2;contract='Gameplay fixture'} }
        $hasPhase3 = $name -notin @('Phase1Only','Phase1And2')
        if ($hasPhase3) { $suites += @{file='AndroidTests.cs';roadmap=2;phase=3;step=3;contract='Android fixture'} }
        $phase3Suite = @($suites | Where-Object { $_.file -eq 'AndroidTests.cs' }) | Select-Object -First 1
        $expectedError = $null
        $roadmap3Path = 'Tools/Validation/Roadmap03Verification.json'
        $roadmap3Suite = @{ file='PolicyInputTests.cs'; roadmap=3; phase=1; step=9; contract='Registration input fixture' }
        $roadmap3 = @{ schemaVersion=1; suites=@() }
        if ($name.StartsWith('Roadmap3',[StringComparison]::Ordinal) -and $name -ne 'Roadmap3Phase3Only' -and $name -notin $roadmap3Phase3Failures) {
            $roadmap3.suites = @($roadmap3Suite)
        }
        $hasMixedRoadmap3Phases = $name -in @('Roadmap3MixedPhases','Roadmap3AllPhases')
        if ($hasMixedRoadmap3Phases -or $name -in @('Roadmap3Phase2Duplicate','Roadmap3Phase2InvalidStep','Roadmap3Phase2MissingSuite')) {
            $phase2Suite = @{ file='ProgressTests.cs'; roadmap=3; phase=2; step=2; contract='Progress input fixture' }
            $roadmap3.suites += $phase2Suite
        }
        $hasRoadmap3Phase3 = $name -in $roadmap3Phase3Cases -or $name -in $roadmap3Phase3Failures
        if ($hasRoadmap3Phase3) {
            $roadmap3Phase3Suite = @{ file='ProgressPublicationTests.cs'; roadmap=3; phase=3; step=5; contract='Progress publication fixture' }
            $roadmap3.suites += $roadmap3Phase3Suite
        }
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
            'Roadmap3PathEscape' { $expectedError='Roadmap 3 manifest InvalidManifestPath: roadmap03Manifest.path' }
            'Roadmap3WrongExtension' { $expectedError='Roadmap 3 manifest InvalidManifestPath: roadmap03Manifest.path' }
            'Roadmap3MissingFile' { $expectedError='Roadmap 3 manifest ManifestFileMissing: roadmap03Manifest.path' }
            'Roadmap3WrongSchema' { $roadmap3.schemaVersion=2; $expectedError='Roadmap 3 manifest UnsupportedManifestSchema: roadmap03Manifest.schemaVersion' }
            'Roadmap3WrongSuitesShape' { $roadmap3.suites=@{}; $expectedError='Roadmap 3 manifest InvalidShape: roadmap03Manifest.suites' }
            'Roadmap3WrongNumber' { $roadmap3Suite.roadmap=2; $expectedError='Roadmap 3 manifest InvalidRoadmap: roadmap03Manifest.suites[0].roadmap' }
            'Roadmap3WrongPhase' { $roadmap3Suite.phase=4; $expectedError='Roadmap 3 manifest InvalidPhase: roadmap03Manifest.suites[0].phase' }
            'Roadmap3MissingStep' { $roadmap3Suite.Remove('step'); $expectedError='Roadmap 3 manifest MissingField: roadmap03Manifest.suites[0].step' }
            'Roadmap3StringStep' { $roadmap3Suite.step='8-1'; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].step' }
            'Roadmap3DecimalStep' { $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].step' }
            'Roadmap3ZeroStep' { $roadmap3Suite.step=0; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].step' }
            'Roadmap3SuitePath' { $roadmap3Suite.file='Nested/PolicyInputTests.cs'; $expectedError='Roadmap 3 manifest InvalidSuiteFile: roadmap03Manifest.suites[0].file' }
            'Roadmap3BlankContract' { $roadmap3Suite.contract=' '; $expectedError='Roadmap 3 manifest InvalidSuiteContract: roadmap03Manifest.suites[0].contract' }
            'Roadmap3DuplicateKey' { $expectedError='Roadmap 3 manifest DuplicateJsonProperty:' }
            'Roadmap3MissingRoadmap' { $roadmap3Suite.Remove('roadmap'); $expectedError='Roadmap 3 manifest MissingField: roadmap03Manifest.suites[0].roadmap' }
            'Roadmap3StringRoadmap' { $roadmap3Suite.roadmap='3'; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].roadmap' }
            'Roadmap3MissingPhase' { $roadmap3Suite.Remove('phase'); $expectedError='Roadmap 3 manifest MissingField: roadmap03Manifest.suites[0].phase' }
            'Roadmap3StringPhase' { $roadmap3Suite.phase='1'; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].phase' }
            'Roadmap3DuplicateSuite' { $roadmap3.suites += $roadmap3Suite.Clone(); $expectedError='Duplicate or undocumented suite' }
            'Roadmap3DuplicateRoadmap1' { $roadmap3Suite.file='OldTests.cs'; $expectedError='Duplicate or undocumented suite' }
            'Roadmap3DuplicateRoadmap1Phase3' { $roadmap3Suite.file='OldThemeTests.cs'; $expectedError='Duplicate or undocumented suite' }
            'Roadmap3DuplicateRoadmap2' { $roadmap3Suite.file='PolicyTests.cs'; $expectedError='Duplicate or undocumented suite' }
            'Roadmap3MissingMetadata' { $expectedError='Missing suite PolicyInputTests.cs' }
            'Roadmap3UnregisteredMetadata' { $roadmap3.suites=@(); $expectedError='Unmapped NUnit suite: PolicyInputTests.cs' }
            'Roadmap3UnknownProvider' { $expectedError='Unresolved TestCaseSource: TestCaseSource("MissingProvider")' }
            'Roadmap3ChangedProviderAnchor' { $expectedError='Case provider changed; review its static count' }
            'Roadmap3Phase2Duplicate' { $phase2Suite.file=$roadmap3Suite.file; $expectedError='Duplicate or undocumented suite' }
            'Roadmap3Phase2InvalidStep' { $phase2Suite.step='2-1'; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[1].step' }
            'Roadmap3Phase2MissingSuite' { $expectedError='Missing suite ProgressTests.cs' }
            'Roadmap3Phase3DuplicateSuite' { $roadmap3.suites += $roadmap3Phase3Suite.Clone(); $expectedError='Duplicate or undocumented suite' }
            'Roadmap3Phase3CrossManifestDuplicate' { $roadmap3Phase3Suite.file='AndroidTests.cs'; $expectedError='Duplicate or undocumented suite' }
            'Roadmap3Phase3StringPhase' { $roadmap3Phase3Suite.phase='3'; $expectedError='Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].phase' }
            'Roadmap3Phase3MissingSuite' { $expectedError='Missing suite ProgressPublicationTests.cs' }
            'Roadmap3Phase3UnregisteredMetadata' { $roadmap3.suites=@(); $expectedError='Unmapped NUnit suite: ProgressPublicationTests.cs' }
        }
        $roadmap3Text = if ($name -eq 'Roadmap3DuplicateKey') {
            '{"schemaVersion":1,"schemaVersion":1,"suites":[]}'
        } elseif ($name -eq 'Roadmap3DecimalStep') {
            '{"schemaVersion":1,"suites":[{"file":"PolicyInputTests.cs","roadmap":3,"phase":1,"step":9.0,"contract":"Registration input fixture"}]}'
        } else { $roadmap3 | ConvertTo-Json -Depth 6 }
        if ($name -ne 'Roadmap3MissingFile') { Write-Case $root $roadmap3Path $roadmap3Text }
        $roadmap3Argument = switch ($name) {
            'Roadmap3PathEscape' { '../outside.json' }
            'Roadmap3WrongExtension' { 'Tools/Validation/Roadmap03Verification.txt' }
            'Roadmap3ValidEntry' { Join-Path $root $roadmap3Path }
            default { $roadmap3Path }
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
        if ($hasMixedRoadmap3Phases -or $name -in @('Roadmap3ValidEntry','Roadmap3ProviderEntry','Roadmap3ChangedProviderAnchor','Roadmap3UnregisteredMetadata','Roadmap3UnknownProvider','Roadmap3Phase2MissingSuite')) {
            $attributes = switch ($name) {
                'Roadmap3UnknownProvider' { 'TestCaseSource("MissingProvider")' }
                { $_ -in @('Roadmap3ProviderEntry','Roadmap3ChangedProviderAnchor') } { 'TestCaseSource("FixtureCases")' }
                default { 'TestCase(1)'; 'TestCase(2)' }
            }
            $methods += @{File='PolicyInputTests.cs';Class='PolicyInputTests';Method='Read';Attributes=@($attributes)}
            $methods += @{File='PolicyInputTests.cs';Class='PolicyInputTests';Method='Reject';Attributes=@('Test')}
        }
        if ($hasMixedRoadmap3Phases) {
            $methods += @{File='ProgressTests.cs';Class='ProgressTests';Method='Read';Attributes=@('TestCase(1)','TestCase(2)')}
        }
        if ($hasRoadmap3Phase3 -and $name -ne 'Roadmap3Phase3MissingSuite') {
            $methods += @{File='ProgressPublicationTests.cs';Class='ProgressPublicationTests';Method='Publish';Attributes=@('TestCase(1)','TestCase(2)','TestCase(3)','TestCase(4)')}
            $methods += @{File='ProgressPublicationTests.cs';Class='ProgressPublicationTests';Method='Reject';Attributes=@('Test')}
        }
        if ($name -eq 'NoMethods') { $methods=@() }
        $metadata = @{TestMethods=$methods} | ConvertTo-Json -Depth 8 -Compress
        $analysisExit = if ($name -eq 'AnalysisFailure') {1} else {0}
        $stub = 'param([string]$ProjectRoot)' + "`n" + "@'`n" + $metadata + "`n'@`nexit " + $analysisExit + "`n"
        Write-Case $root 'Tools/Validation/Test-CSharpAnalysis.ps1' $stub
        $before = Digest $root
        $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $root -Roadmap3ManifestPath $roadmap3Argument
        $code = $LASTEXITCODE
        $report = ($raw -join "`n") | ConvertFrom-Json
        $preserved = $before -ceq (Digest $root)
        $passed = if ($name -in $validCases) {
            $expectedPolicy = if ($name -eq 'Phase3Only') {0} else {3}
            $expectedState = if ($name -in @('Phase1Only','Phase3Only')) {0} else {2}
            $expectedAndroid = if ($hasPhase3) {4} else {0}
            $androidRows = @($report.Methods | Where-Object { $_.File -eq 'AndroidTests.cs' })
            $routing = if ($hasPhase3) { $androidRows.Count -eq 1 -and $androidRows[0].Roadmap -eq 2 -and $androidRows[0].Phase -eq 3 -and $androidRows[0].Step -eq 3 } else { $androidRows.Count -eq 0 }
            $expectedRoadmap3ReadCases = switch ($name) {
                'Roadmap3ValidEntry' {2}
                'Roadmap3ProviderEntry' {4}
                { $_ -in @('Roadmap3MixedPhases','Roadmap3AllPhases') } {2}
                default {0}
            }
            $expectedRoadmap3Entries = if ($expectedRoadmap3ReadCases) {1} else {0}
            $expectedRoadmap3Cases = $expectedRoadmap3ReadCases + $expectedRoadmap3Entries
            $roadmap3Methods = @($report.Methods | Where-Object { $_.Roadmap -eq 3 -and $_.Phase -eq 1 })
            $phase2Methods = @($report.Methods | Where-Object { $_.Roadmap -eq 3 -and $_.Phase -eq 2 })
            $expectedPhase2Cases = if ($hasMixedRoadmap3Phases) {2} else {0}
            $phase3Methods = @($report.Methods | Where-Object { $_.Roadmap -eq 3 -and $_.Phase -eq 3 })
            $expectedPhase3Cases = if ($hasRoadmap3Phase3) {5} else {0}
            $expectedPhase3Suites = if ($hasRoadmap3Phase3) {1} else {0}
            $phase3Routing = if ($hasRoadmap3Phase3) {
                $publish = @($phase3Methods | Where-Object { $_.Name -ceq 'MorakMorak.Tests.EditMode.ProgressPublicationTests.Publish' })
                $reject = @($phase3Methods | Where-Object { $_.Name -ceq 'MorakMorak.Tests.EditMode.ProgressPublicationTests.Reject' })
                $phase3Methods.Count -eq 2 -and @($phase3Methods | Where-Object {
                    $_.Step -eq 5 -and $_.File -ceq 'ProgressPublicationTests.cs' -and $_.Contract -ceq 'Progress publication fixture'
                }).Count -eq 2 -and $publish.Count -eq 1 -and $publish[0].PlannedCases -eq 4 -and
                    $reject.Count -eq 1 -and $reject[0].PlannedCases -eq 1
            } else { $phase3Methods.Count -eq 0 }
            $phase2Routing = if ($expectedPhase2Cases) {
                $phase2Methods.Count -eq 1 -and $phase2Methods[0].Step -eq 2 -and
                    $phase2Methods[0].File -ceq 'ProgressTests.cs' -and $phase2Methods[0].PlannedCases -eq 2
            } else { $phase2Methods.Count -eq 0 }
            $roadmap3Routing = if ($expectedRoadmap3Entries) {
                $roadmap3Methods.Count -eq 2 -and @($roadmap3Methods | Where-Object {
                    $_.Phase -eq 1 -and $_.Step -eq 9 -and $_.File -ceq 'PolicyInputTests.cs' -and
                    $_.Contract -ceq 'Registration input fixture'
                }).Count -eq 2 -and ($roadmap3Methods.Name -join ',') -ceq (
                    'MorakMorak.Tests.EditMode.PolicyInputTests.Read,MorakMorak.Tests.EditMode.PolicyInputTests.Reject'
                ) -and ($roadmap3Methods.PlannedCases -join ',') -ceq "$expectedRoadmap3ReadCases,1"
            } else { $roadmap3Methods.Count -eq 0 }
            $code -eq 0 -and $report.Errors.Count -eq 0 -and $report.Phase1PlannedCases -eq 389 -and
                $report.Roadmap3ManifestSuiteCount -eq ($expectedRoadmap3Entries + $phase2Methods.Count + $expectedPhase3Suites) -and
                $report.Roadmap3Phase1PlannedCases -eq $expectedRoadmap3Cases -and $roadmap3Routing -and
                $report.Roadmap3Phase2PlannedCases -eq $expectedPhase2Cases -and $phase2Routing -and
                $report.Roadmap3Phase3PlannedCases -eq $expectedPhase3Cases -and $phase3Routing -and
                $report.Phase2PlannedCases -eq 5 -and $report.Phase3PlannedCases -eq 7 -and
                $report.Roadmap2Phase1PlannedCases -eq $expectedPolicy -and $report.Roadmap2Phase2PlannedCases -eq $expectedState -and
                $report.Roadmap2Phase3PlannedCases -eq $expectedAndroid -and $routing -and
                $report.TotalPlannedCases -eq (401 + $expectedPolicy + $expectedState + $expectedAndroid + $expectedRoadmap3Cases + $expectedPhase2Cases + $expectedPhase3Cases) -and
                $null -eq $report.ActualDiscovered -and $null -eq $report.ActualExecuted -and !$report.NUnitExecuted
        } elseif ($name -in $roadmap3RoutingFailures) {
            $code -eq 1 -and $report.Errors.Count -eq 1 -and $report.Errors[0] -ceq $expectedError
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
