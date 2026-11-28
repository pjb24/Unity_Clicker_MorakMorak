param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))

# Source inventory and planned test counts only; no product or NUnit execution.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$baselinePath = Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_03_Step01Baseline.json'
$baseline = [IO.File]::ReadAllText($baselinePath) | ConvertFrom-Json
$errors = [Collections.Generic.List[string]]::new()
$preserved = 0
foreach ($file in $baseline.assetHashes) {
    if ($file.Path -match '\.(unity|scenetemplate)(\.meta)?$') { throw 'Scene inspection excluded' }
    $actual = (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $file.Path) -Algorithm SHA256).Hash
    if ($actual -ne $file.SHA256) { $errors.Add('Existing product file changed: '+$file.Path) }
    else { $preserved++ }
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$sourceHashes = @($sources | ForEach-Object {
    [pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
})
$newSources = @($sourceHashes | Where-Object {$_.Path -notin @($baseline.sourceChecks.Path)})
foreach ($file in $newSources) {
    if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot ($file.Path+'.meta')))) { $errors.Add('Missing new source metadata: '+$file.Path) }
}
$testPath = Join-Path $ProjectRoot 'Assets/MorakMorak/Tests/EditMode/FeatureConfigurationTests.cs'
$testText = [IO.File]::ReadAllText($testPath)
$plain = [regex]::Matches($testText,'(?m)^\s*\[Test\]').Count
$parameterized = [regex]::Matches($testText,'(?m)^\s*\[TestCase\(').Count
$report = [ordered]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step02';Status='CodeAndStaticPreparationOnly'
    ExistingProductFilesPreserved=$preserved;Phase01SourcesPreserved=$baseline.sourceChecks.Count
    CSharpSources=$sources.Count;NewCSharpSources=$newSources.Count;SourceHashes=$sourceHashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -Filter '*.asmdef').Count
    PlannedNewTests=($plain+$parameterized);PlainTests=$plain;ParameterizedCases=$parameterized
    PriorUserReportedCases=389;PlannedCombinedCases=(389+$plain+$parameterized)
    ActualDiscovered=$null;ActualExecuted=$null;ActualPassed=$null;ActualFailed=$null;ActualSkipped=$null
    ProductSupport='Explicit empty registry; no gameplay/conditions/configuration completion inferred'
    NUnitExecuted=$false;UnityExecuted=$false;BuildExecuted=$false;SceneOperations=$false
    Errors=@($errors.ToArray());ExitCode=$(if ($errors.Count -eq 0) {0} else {1})
}
$report | ConvertTo-Json -Depth 10
if ($errors.Count -gt 0) { exit 1 }
