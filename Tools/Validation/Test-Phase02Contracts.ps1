param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),
    [string]$Phase3ManifestPath='Tools/Validation/Phase03Verification.json',
    [string]$Roadmap2ManifestPath='Tools/Validation/Roadmap02Verification.json'
)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new(); $inventory=[Collections.Generic.List[object]]::new()
$phaseOne=0; $phaseTwo=0; $phaseThree=0; $roadmapTwoPhaseOne=0; $roadmapTwoPhaseTwo=0; $roadmapTwoPhaseThree=0
try {
    $manifest=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Phase02Verification.json')) | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) {throw 'Unsupported verification manifest'}
    $phaseThreePath=[IO.Path]::GetFullPath((Join-Path $ProjectRoot $Phase3ManifestPath))
    if (!$phaseThreePath.StartsWith($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetExtension($phaseThreePath) -cne '.json') {throw 'Phase 3 manifest must be project-local JSON'}
    $phaseThreeManifest=[IO.File]::ReadAllText($phaseThreePath) | ConvertFrom-Json
    if ($phaseThreeManifest.schemaVersion -isnot [int] -or $phaseThreeManifest.schemaVersion -ne 1 -or $phaseThreeManifest.suites -isnot [array]) {throw 'Unsupported Phase 3 verification manifest'}
    foreach ($suite in $phaseThreeManifest.suites) {
        if ($suite.phase -ne 3 -or $suite.step -lt 1) {throw 'Phase 3 suites require phase 3 and a positive step'}
    }
    $roadmapTwoPath=[IO.Path]::GetFullPath((Join-Path $ProjectRoot $Roadmap2ManifestPath))
    if (!$roadmapTwoPath.StartsWith($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetExtension($roadmapTwoPath) -cne '.json') {throw 'Roadmap 2 manifest must be project-local JSON'}
    $roadmapTwoManifest=[IO.File]::ReadAllText($roadmapTwoPath) | ConvertFrom-Json
    if ($roadmapTwoManifest.schemaVersion -isnot [int] -or $roadmapTwoManifest.schemaVersion -ne 1 -or $roadmapTwoManifest.suites -isnot [array]) {throw 'Unsupported Roadmap 2 verification manifest'}
    foreach ($suite in $roadmapTwoManifest.suites) {if ($suite.roadmap -isnot [int] -or $suite.roadmap -ne 2 -or $suite.phase -isnot [int] -or $suite.phase -notin @(1,2,3) -or $suite.step -isnot [int] -or $suite.step -lt 1) {throw 'Roadmap 2 suites require explicit roadmap 2, phase 1, 2 or 3 and positive integer step'}}
    $suites=@($manifest.suites)+@($phaseThreeManifest.suites)+@($roadmapTwoManifest.suites)
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
    if ($LASTEXITCODE -ne 0) {throw 'CSharpAnalysis failed; cannot inventory unbound sources'}
    $analysis=($raw -join "`n") | ConvertFrom-Json
    if (!$analysis.TestMethods.Count) {throw 'No NUnit methods found'}
    $suiteNames=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($suite in $suites) {
        if (!$suiteNames.Add($suite.file) -or [string]::IsNullOrWhiteSpace($suite.contract)) {throw 'Duplicate or undocumented suite'}
        if ($suite.phase -notin @(1,2,3) -or ($suite.phase -eq 3 -and $suite.step -lt 1)) {throw 'Unsupported suite phase or step'}
    }
    foreach ($method in $analysis.TestMethods) {
        $suite=@($suites | Where-Object {$_.file -ceq $method.File})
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
        $roadmap=if ($suite[0].roadmap -eq 2) {2} else {1}
        $inventory.Add([pscustomobject]@{Name=$fullName;File=$method.File;Roadmap=$roadmap;Phase=$suite[0].phase;Step=$suite[0].step;Contract=$suite[0].contract;PlannedCases=$count})
        if ($roadmap -eq 2) {if ($suite[0].phase -eq 1) {$roadmapTwoPhaseOne+=$count} elseif ($suite[0].phase -eq 2) {$roadmapTwoPhaseTwo+=$count} else {$roadmapTwoPhaseThree+=$count}} elseif ($suite[0].phase -eq 1) {$phaseOne+=$count} elseif ($suite[0].phase -eq 2) {$phaseTwo+=$count} else {$phaseThree+=$count}
    }
    foreach ($suite in $suites) {if (@($inventory | Where-Object {$_.File -ceq $suite.file}).Count -eq 0) {throw ('Missing suite '+$suite.file)}}
    if ($phaseOne -ne 389) {throw ('Phase 1 baseline changed: '+$phaseOne)}
    if ($phaseThreeManifest.mutations -isnot [array]) {throw 'Missing Phase 3 mutation registry'}
    . (Join-Path $PSScriptRoot 'FeatureMutation.Manifest.ps1')
    $registeredMutations=@(Get-FeatureMutationEntries $ProjectRoot $PSScriptRoot $null)
    $mutationIds=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($mutation in $registeredMutations) {
        if (!$mutationIds.Add($mutation.id) -or [string]::IsNullOrWhiteSpace($mutation.id) -or $mutation.from -ceq $mutation.to) {throw 'Duplicate or ineffective mutation'}
        $source=[IO.File]::ReadAllText((Join-Path $ProjectRoot $mutation.path))
        if ([regex]::Matches($source,[regex]::Escape($mutation.from)).Count -ne 1) {throw ('Mutation anchor absent/ambiguous: '+$mutation.id)}
        if ($mutation.RequiresSourceHash) {$null=Get-MutationBytes ([IO.File]::ReadAllBytes((Join-Path $ProjectRoot $mutation.path))) $mutation}
        if (@($inventory | Where-Object {$_.Name -ceq $mutation.test}).Count -ne 1 -or [string]::IsNullOrWhiteSpace($mutation.expected)) {throw ('Missing mutation test/expectation: '+$mutation.id)}
    }
    if (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakFeatureMutation.json')) {throw 'Active feature mutation backup exists; restore before normal validation'}
} catch {$errors.Add($_.Exception.Message)}
[pscustomobject]@{Phase1PlannedCases=$phaseOne;Phase2PlannedCases=$phaseTwo;Phase3PlannedCases=$phaseThree;Roadmap2Phase1PlannedCases=$roadmapTwoPhaseOne;Roadmap2Phase2PlannedCases=$roadmapTwoPhaseTwo;Roadmap2Phase3PlannedCases=$roadmapTwoPhaseThree;TotalPlannedCases=($phaseOne+$phaseTwo+$phaseThree+$roadmapTwoPhaseOne+$roadmapTwoPhaseTwo+$roadmapTwoPhaseThree);Methods=@($inventory.ToArray());Mutations=@($registeredMutations);Errors=@($errors.ToArray());ActualDiscovered=$null;ActualExecuted=$null;NUnitExecuted=$false;Scope='Roslyn AST inventory; Roadmap 1 historical suites and Roadmap 2 phases 1/2/3 are counted separately. Names/counts are not executed NUnit, behavioral coverage or mutation detection evidence.'} | ConvertTo-Json -Depth 9
if ($errors.Count) {exit 1}
