param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new(); $inventory=[Collections.Generic.List[object]]::new()
$phaseOne=0; $phaseTwo=0
try {
    $manifest=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Phase02Verification.json')) | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) {throw 'Unsupported verification manifest'}
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
    if ($LASTEXITCODE -ne 0) {throw 'CSharpAnalysis failed; cannot inventory unbound sources'}
    $analysis=($raw -join "`n") | ConvertFrom-Json
    if (!$analysis.TestMethods.Count) {throw 'No NUnit methods found'}
    $suiteNames=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($suite in $manifest.suites) {if (!$suiteNames.Add($suite.file) -or [string]::IsNullOrWhiteSpace($suite.contract)) {throw 'Duplicate or undocumented suite'}}
    foreach ($method in $analysis.TestMethods) {
        $suite=@($manifest.suites | Where-Object {$_.file -ceq $method.File})
        if ($suite.Count -ne 1) {throw ('Unmapped NUnit suite: '+$method.File)}
        $count=0
        foreach ($attribute in $method.Attributes) {
            if ($attribute -ceq 'Test' -or $attribute.StartsWith('TestCase(',[StringComparison]::Ordinal)) {$count++; continue}
            $source=@($manifest.caseSources | Where-Object {$_.attribute -ceq $attribute})
            if ($source.Count -ne 1) {throw ('Unresolved TestCaseSource: '+$attribute)}
            if ($source[0].fixture) {
                $provider=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/PolicyCases.cs'))
                if (!$provider.Contains($source[0].providerAnchor)) {throw 'Case provider changed; review its static count'}
                $fixture=[IO.File]::ReadAllText((Join-Path $ProjectRoot $source[0].fixture)) | ConvertFrom-Json
                if ($fixture.cases -isnot [array]) {throw 'Missing fixture cases'}
                $count+=$fixture.cases.Count
            } else {
                $provider=[IO.File]::ReadAllText((Join-Path $ProjectRoot ('Assets/MorakMorak/Tests/EditMode/'+$method.File)))
                if (!$provider.Contains($source[0].loopAnchor) -or $source[0].count -ne 64) {throw 'Truth table provider changed; review enumeration'}
                $count+=$source[0].count
            }
        }
        if ($count -lt 1) {throw 'Empty statically enumerated test method'}
        $fullName='MorakMorak.Tests.EditMode.'+$method.Class+'.'+$method.Method
        $inventory.Add([pscustomobject]@{Name=$fullName;File=$method.File;Phase=$suite[0].phase;Step=$suite[0].step;Contract=$suite[0].contract;PlannedCases=$count})
        if ($suite[0].phase -eq 1) {$phaseOne+=$count} else {$phaseTwo+=$count}
    }
    foreach ($suite in $manifest.suites) {if (@($inventory | Where-Object {$_.File -ceq $suite.file}).Count -eq 0) {throw ('Missing suite '+$suite.file)}}
    if ($phaseOne -ne 389) {throw ('Phase 1 baseline changed: '+$phaseOne)}
    foreach ($mutation in $manifest.mutations) {
        $source=[IO.File]::ReadAllText((Join-Path $ProjectRoot $mutation.path))
        if ([regex]::Matches($source,[regex]::Escape($mutation.from)).Count -ne 1) {throw ('Mutation anchor absent/ambiguous: '+$mutation.id)}
        if (@($inventory | Where-Object {$_.Name -ceq $mutation.test}).Count -ne 1 -or [string]::IsNullOrWhiteSpace($mutation.expected)) {throw ('Missing mutation test/expectation: '+$mutation.id)}
    }
    if (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakFeatureMutation.json')) {throw 'Active feature mutation backup exists; restore before normal validation'}
} catch {$errors.Add($_.Exception.Message)}
[pscustomobject]@{Phase1PlannedCases=$phaseOne;Phase2PlannedCases=$phaseTwo;TotalPlannedCases=($phaseOne+$phaseTwo);Methods=@($inventory.ToArray());Mutations=$manifest.mutations;Errors=@($errors.ToArray());ActualDiscovered=$null;ActualExecuted=$null;NUnitExecuted=$false;Scope='Roslyn AST inventory and reviewed static source-provider counts only. Names/counts are not executed NUnit, behavioral coverage or mutation detection evidence.'} | ConvertTo-Json -Depth 9
if ($errors.Count) {exit 1}
