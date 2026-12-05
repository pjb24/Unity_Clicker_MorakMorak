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
try {
    foreach ($name in @('Phase1Only','Phase1And2','InvalidPhase','MissingPhase','StringPhase','InvalidRoadmap','InvalidStep','DuplicateSuite')) {
        $root = Join-Path $fixtureRoot $name
        Write-Case $root 'Tools/Validation/Test-Phase02Contracts.ps1' ([IO.File]::ReadAllText($sourcePath))
        foreach ($helper in @('FeatureMutation.Manifest.ps1','FeatureConfiguration.Validation.ps1')) {
            Write-Case $root ('Tools/Validation/'+$helper) ([IO.File]::ReadAllText((Join-Path $PSScriptRoot $helper)))
        }
        Write-Case $root 'Tools/Validation/Roadmap02Phase02Mutations.json' '{"schemaVersion":1,"roadmap":2,"phase":2,"mutations":[]}'
        $old = [ordered]@{ suites=@(@{file='OldTests.cs';phase=1;contract='Historical fixture'});caseSources=@();mutations=@() }
        $old.schemaVersion = 1
        Write-Case $root 'Tools/Validation/Phase02Verification.json' ($old | ConvertTo-Json -Depth 6)
        Write-Case $root 'Tools/Validation/Phase03Verification.json' '{"schemaVersion":1,"suites":[],"mutations":[]}'
        $suites = @(@{file='PolicyTests.cs';roadmap=2;phase=1;step=6;contract='Policy fixture'})
        if ($name -ne 'Phase1Only') { $suites += @{file='StateTests.cs';roadmap=2;phase=2;step=2;contract='Gameplay fixture'} }
        switch ($name) {
            'InvalidPhase' { $suites[1].phase=3 }
            'MissingPhase' { $suites[1].Remove('phase') }
            'StringPhase' { $suites[1].phase='2' }
            'InvalidRoadmap' { $suites[1].roadmap=1 }
            'InvalidStep' { $suites[1].step=0 }
            'DuplicateSuite' { $suites += $suites[1] }
        }
        Write-Case $root 'Tools/Validation/Roadmap02Verification.json' (@{schemaVersion=1;suites=$suites} | ConvertTo-Json -Depth 6)
        $methods = @(@{File='OldTests.cs';Class='OldTests';Method='Old';Attributes=@(1..389 | ForEach-Object { 'TestCase(1)' })},
            @{File='PolicyTests.cs';Class='PolicyTests';Method='Policy';Attributes=@('Test','TestCase(1)','TestCase(2)')})
        if ($name -ne 'Phase1Only') { $methods += @{File='StateTests.cs';Class='StateTests';Method='State';Attributes=@('Test','TestCase(1)')} }
        $metadata = @{TestMethods=$methods} | ConvertTo-Json -Depth 8 -Compress
        $stub = 'param([string]$ProjectRoot)' + "`n" + "@'`n" + $metadata + "`n'@`nexit 0`n"
        Write-Case $root 'Tools/Validation/Test-CSharpAnalysis.ps1' $stub
        $before = Digest $root
        $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $root
        $code = $LASTEXITCODE
        $report = ($raw -join "`n") | ConvertFrom-Json
        $preserved = $before -ceq (Digest $root)
        $passed = if ($name -in @('Phase1Only','Phase1And2')) {
            $expectedNew = if ($name -eq 'Phase1Only') {0} else {2}
            $code -eq 0 -and $report.Errors.Count -eq 0 -and $report.Phase1PlannedCases -eq 389 -and
                $report.Roadmap2Phase1PlannedCases -eq 3 -and $report.Roadmap2Phase2PlannedCases -eq $expectedNew -and
                $report.TotalPlannedCases -eq (392 + $expectedNew) -and !$report.NUnitExecuted
        } else {
            $code -eq 1 -and $report.Errors.Count -gt 0
        }
        $results.Add([pscustomobject]@{ Name=$name; ExitCode=$code; Passed=($passed -and $preserved); InputsPreserved=$preserved; Errors=$report.Errors })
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
[pscustomobject]@{ Cases=$results.Count; Passed=($results.Count-$failed.Count); Results=@($results.ToArray()); Errors=@($issues); NUnitExecuted=$false;
    Scope='Isolated host metadata/manifest fixtures and exit codes; no actual CSharpAnalysis, Unity, compiler, Test Runner or Scene access.' } | ConvertTo-Json -Depth 7
if ($issues.Count -gt 0) { exit 1 }
