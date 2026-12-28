param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),
    [string]$Phase3ManifestPath='Tools/Validation/Phase03Verification.json',
    [string]$Roadmap2ManifestPath='Tools/Validation/Roadmap02Verification.json',
    [string]$Roadmap3ManifestPath='Tools/Validation/Roadmap03Verification.json'
)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$errors=[Collections.Generic.List[string]]::new(); $inventory=[Collections.Generic.List[object]]::new()
$planned = @{ '1/1'=0; '1/2'=0; '1/3'=0; '2/1'=0; '2/2'=0; '2/3'=0; '3/1'=0; '3/2'=0; '3/3'=0 }
$roadmapThreeManifestSuiteCount = $null

function Read-Roadmap03VerificationManifest([string]$Root, [string]$Path) {
    $field = 'roadmap03Manifest.path'
    if ([string]::IsNullOrWhiteSpace($Path)) { Stop-Configuration 'InvalidManifestPath' $field }
    try {
        $candidate = if ([IO.Path]::IsPathRooted($Path)) { $Path } else { Join-Path $Root $Path }
        $absolute = [IO.Path]::GetFullPath($candidate)
    } catch { Stop-Configuration 'InvalidManifestPath' $field }
    $prefix = $Root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if (!$absolute.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetExtension($absolute) -cne '.json') {
        Stop-Configuration 'InvalidManifestPath' $field
    }
    for ($itemPath = $absolute; $itemPath -and $itemPath.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase);
            $itemPath = [IO.Path]::GetDirectoryName($itemPath)) {
        $item = Get-Item -Force -LiteralPath $itemPath -ErrorAction SilentlyContinue
        if ($null -ne $item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Stop-Configuration 'InvalidManifestPath' $field
        }
    }
    if (!(Test-Path -LiteralPath $absolute -PathType Leaf)) { Stop-Configuration 'ManifestFileMissing' $field }
    $document = Read-ConfigurationFile $absolute
    Assert-ConfigurationFields $document 'roadmap03Manifest' @('schemaVersion','suites')
    Assert-ConfigurationVersion $document.schemaVersion 'roadmap03Manifest.schemaVersion'
    if ($document.schemaVersion -ne 1) {
        Stop-Configuration 'UnsupportedManifestSchema' 'roadmap03Manifest.schemaVersion'
    }
    if ($document.suites -isnot [array]) { Stop-Configuration 'InvalidShape' 'roadmap03Manifest.suites' }
    for ($index = 0; $index -lt $document.suites.Length; $index++) {
        $field = "roadmap03Manifest.suites[$index]"
        $suite = $document.suites[$index]
        if ($suite -is [array]) { Stop-Configuration 'InvalidShape' $field }
        Assert-ConfigurationFields $suite $field @('roadmap','phase','step','file','contract')
        foreach ($name in @('roadmap','phase','step')) {
            Assert-ConfigurationVersion $suite.$name "$field.$name"
        }
        if ($suite.roadmap -ne 3) { Stop-Configuration 'InvalidRoadmap' "$field.roadmap" }
        if ($suite.phase -notin @(1,2,3)) { Stop-Configuration 'InvalidPhase' "$field.phase" }
        if ($suite.file -isnot [string] -or $suite.file -cnotmatch '\A[^\\/]+\.cs\z' -or
            $suite.file.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0 -or
            [string]::IsNullOrWhiteSpace([IO.Path]::GetFileNameWithoutExtension($suite.file))) {
            Stop-Configuration 'InvalidSuiteFile' "$field.file"
        }
        if ($suite.contract -isnot [string] -or [string]::IsNullOrWhiteSpace($suite.contract)) {
            Stop-Configuration 'InvalidSuiteContract' "$field.contract"
        }
    }
    return $document
}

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
    . (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
    try { $roadmapThreeManifest = Read-Roadmap03VerificationManifest $ProjectRoot $Roadmap3ManifestPath }
    catch {
        $failure = $_.Exception
        if ($failure.Data.Contains('Code')) {
            throw "Roadmap 3 manifest $($failure.Data['Code']): $($failure.Data['Field'])"
        }
        throw
    }
    $roadmapThreeManifestSuiteCount = $roadmapThreeManifest.suites.Length
    $registrations = @(
        @{ Roadmap=1; Suites=@($manifest.suites)+@($phaseThreeManifest.suites) }
        @{ Roadmap=2; Suites=$roadmapTwoManifest.suites }
        @{ Roadmap=3; Suites=$roadmapThreeManifest.suites }
    )
    $suites = [Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    foreach ($registration in $registrations) {
        foreach ($suite in $registration.Suites) {
            if ([string]::IsNullOrWhiteSpace($suite.file) -or $suites.Contains($suite.file) -or
                [string]::IsNullOrWhiteSpace($suite.contract)) { throw 'Duplicate or undocumented suite' }
            if ($suite.phase -notin @(1,2,3) -or ($suite.phase -eq 3 -and $suite.step -lt 1)) {
                throw 'Unsupported suite phase or step'
            }
            $suites.Add($suite.file, @{ Roadmap=$registration.Roadmap; Suite=$suite })
        }
    }
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
    if ($LASTEXITCODE -ne 0) {throw 'CSharpAnalysis failed; cannot inventory unbound sources'}
    $analysis=($raw -join "`n") | ConvertFrom-Json
    if (!$analysis.TestMethods.Count) {throw 'No NUnit methods found'}
    $matchedSuites = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($method in $analysis.TestMethods) {
        $registered = $suites[$method.File]
        if ($null -eq $registered) { throw ('Unmapped NUnit suite: '+$method.File) }
        $suite = $registered.Suite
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
        $roadmap = $registered.Roadmap
        $inventory.Add([pscustomobject]@{Name=$fullName;File=$method.File;Roadmap=$roadmap;Phase=$suite.phase;Step=$suite.step;Contract=$suite.contract;PlannedCases=$count})
        $planned["$roadmap/$([int]$suite.phase)"] += $count
        $null = $matchedSuites.Add($method.File)
    }
    foreach ($file in $suites.Keys) { if (!$matchedSuites.Contains($file)) { throw ('Missing suite '+$file) } }
    if ($planned['1/1'] -ne 389) { throw ('Phase 1 baseline changed: '+$planned['1/1']) }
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
[pscustomobject]@{
    Phase1PlannedCases=$planned['1/1']; Phase2PlannedCases=$planned['1/2']; Phase3PlannedCases=$planned['1/3']
    Roadmap2Phase1PlannedCases=$planned['2/1']; Roadmap2Phase2PlannedCases=$planned['2/2']; Roadmap2Phase3PlannedCases=$planned['2/3']
    Roadmap3ManifestSuiteCount=$roadmapThreeManifestSuiteCount; Roadmap3Phase1PlannedCases=$planned['3/1']
    Roadmap3Phase2PlannedCases=$planned['3/2']; Roadmap3Phase3PlannedCases=$planned['3/3']
    TotalPlannedCases=($planned.Values | Measure-Object -Sum).Sum
    Methods=@($inventory.ToArray()); Mutations=@($registeredMutations); Errors=@($errors.ToArray())
    ActualDiscovered=$null; ActualExecuted=$null; NUnitExecuted=$false
    Scope='Roslyn AST planned-case inventory by roadmap and phase. Actual discovery and execution require NUnit.'
} | ConvertTo-Json -Depth 9
if ($errors.Count) {exit 1}
