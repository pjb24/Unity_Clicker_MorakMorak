param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Generates non-Scene host fixtures only. No Unity or actual product edits.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$toolDirectory = Join-Path $ProjectRoot 'Tools/Validation'
$fixtureRoot = Join-Path $ProjectRoot ('.utmp/StaticValidationFixtures-' + [Guid]::NewGuid().ToString('N'))
$baseRoot = Join-Path $fixtureRoot 'base'
$utf8 = [Text.UTF8Encoding]::new($false)
$sourcePolicy = [IO.File]::ReadAllText((Join-Path $toolDirectory 'ValidationPolicy.json')) | ConvertFrom-Json
$script:fixtureGuid = 0
$runnerChecks = @(
    'StaticProject','ProjectBaseline','RuleDocuments','Architecture','NumericPolicy','TimePolicy','IdentifierPolicy',
    'SavePolicy','OfflinePolicy','SaveOfflinePolicyTools',
    'FeatureGraph','FeatureGraphTools','FeatureConfiguration','PrototypePolicy','PrototypePolicyTools','PrototypeGame',
    'PresentationPackage','PresentationTools','PlayerThemeMedia','ThemeSchemaV2Design','Phase02Contracts',
    'Roadmap02InventoryTools','AndroidPreparation','AndroidPreparationTools','FeaturePreparationTools','CSharpAnalysis','ValidationTools'
)
function Write-FixtureText([string]$Root, [string]$Relative, [string]$Text) {
    $path = Join-Path $Root $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
    [IO.File]::WriteAllText($path,$Text + "`n",$utf8)
    if ($Relative.StartsWith('Assets/') -and -not $Relative.EndsWith('.meta') -and -not (Test-Path -LiteralPath ($path + '.meta'))) {
        $script:fixtureGuid++
        [IO.File]::WriteAllText($path + '.meta',("guid: " + $script:fixtureGuid.ToString('x32') + "`n"),$utf8)
    }
}
function Write-FixtureJson([string]$Root, [string]$Relative, $Value) {
    Write-FixtureText $Root $Relative ($Value | ConvertTo-Json -Depth 20)
}
function Change-FixtureJson([string]$Root, [string]$Relative, [scriptblock]$Edit) {
    $value = [IO.File]::ReadAllText((Join-Path $Root $Relative)) | ConvertFrom-Json
    & $Edit $value
    Write-FixtureJson $Root $Relative $value
}
function Get-FixtureDigest([string]$Root) {
    (@(Get-ChildItem -LiteralPath $Root -Recurse -File | Sort-Object FullName | ForEach-Object {
        $_.FullName + ':' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }) -join '|')
}
function Write-RunnerFixture([string]$Root, [string]$CaseName) {
    $runnerFolder = Join-Path $Root 'Tools/Validation'
    Copy-Item -LiteralPath (Join-Path $toolDirectory 'Invoke-Validation.ps1') -Destination $runnerFolder
    $registeredFindings = @()
    if ($CaseName -in @('RunnerKnown','RunnerPolicyFailures')) {
        $registeredFindings = @(@{id='fixture-known';message='Fixture tracked problem';status='open';followup='Fixture review';sourceTask='AI/Guide.md'})
    }
    Write-FixtureJson $Root 'Tools/Validation/KnownFindings.json' @{schemaVersion=1;findings=$registeredFindings}
    foreach ($check in $runnerChecks) {
        $payload = '{"Errors":[]}'
        $stubExit = 0
        if ($check -eq 'ProjectBaseline') {
            switch ($CaseName) {
                { $_ -in @('RunnerKnown','RunnerPolicyFailures') } { $payload='{"Errors":["Fixture tracked problem"]}'; $stubExit=1 }
                'RunnerNew' { $payload='{"Errors":["Unexpected fixture problem"]}'; $stubExit=1 }
                'RunnerMalformed' { $payload='not-json'; $stubExit=1 }
                'RunnerEmptySuccess' { $payload=''; $stubExit=0 }
                'RunnerNullSuccess' { $payload='null'; $stubExit=0 }
                'RunnerNoErrors' { $payload='{}'; $stubExit=0 }
                'RunnerExitWithoutErrors' { $stubExit=1 }
            }
        }
        if ($CaseName -eq 'RunnerPolicyFailures') {
            switch ($check) {
                'SavePolicy' { $payload='{"Errors":[{"Code":"UnsupportedSavePolicySchema","Field":"#/profileSchema"}]}'; $stubExit=1 }
                'OfflinePolicy' { $payload='{"Errors":["Fixture tracked problem"]}'; $stubExit=1 }
                'SaveOfflinePolicyTools' { $payload='[{"Errors":[]}]' }
            }
        }
        Write-FixtureText $Root "Tools/Validation/Test-$check.ps1" ("param([string]`$ProjectRoot)`n'" + $payload + "'`nexit " + $stubExit)
    }
}
$cases = @(
    @('StaticValid','Static',''), @('MissingDocument','Static','MissingDocument'),
    @('BrokenLink','Static','BrokenDocumentLink'), @('MissingSection','Static','MissingOrDuplicateSection'),
    @('MalformedJson','Static','MalformedJson'), @('PackageShape','Static','InvalidPackageShape'),
    @('DuplicateAssembly','Static','DuplicateAssemblyName'), @('UnknownAssembly','Static','UnknownAssemblyReference'),
    @('GuidAssemblyReference','Static',''), @('UnknownGuidAssembly','Static','UnknownAssemblyReference'),
    @('AssemblyCycle','Static','AssemblyCycle'), @('RuntimeEditor','Static','RuntimeToEditorOrTest'),
    @('PurePlatform','Static','PureToPlatformAssembly'), @('EngineReference','Static','PureAssemblyHasEngineReferences'),
    @('EditorIsolation','Static','EditorOrTestNotIsolated'), @('TestMarker','Static','MissingTestAssemblyMarker'),
    @('AsmrefValid','Static',''), @('AsmrefUnknown','Static','UnknownAsmrefTarget'),
    @('UnassignedSource','Static','UnassignedProjectScript'), @('NullConditional','Static','NullConditionalAccess'),
    @('DirectClock','Static','DirectClockAccess'), @('NumericCast','Static','ApproximateNumericConversion'),
    @('FloatType','Static','ApproximateNumericType'), @('DecimalType','Static','ApproximateNumericType'), @('ThemeName','Static','ThemeLiteralInPureCode'),
    @('ThemeLiteral','Static','ThemeLiteralInPureCode'), @('PlatformNamespace','Static','PurePlatformDependency'),
    @('CommentsAndStrings','Static',''), @('ClockException','Static',''),
    @('StaleException','Static','UnusedOrInvalidSourceException'),
    @('BaselineValid','Baseline',''), @('DuplicateGuid','Baseline','Duplicate local GUID'),
    @('OrphanMeta','Baseline','Orphan meta'), @('MissingMeta','Baseline','Missing meta'),
    @('UnknownAssetGuid','Baseline','Unresolved GUID'), @('UnknownPrefabGuid','Baseline','Unresolved GUID'),
    @('ManifestLockMismatch','Baseline','version mismatch'), @('ManifestLockMissing','Baseline','missing in lock'),
    @('UnknownInputAction','Baseline','Unknown input action'),
    @('RunnerPass','Runner','Passed'), @('RunnerKnown','Runner','KnownFindingsOnly'),
    @('RunnerNew','Runner','Failed'), @('RunnerMalformed','Runner','Failed'),
    @('RunnerEmptySuccess','Runner','Failed'), @('RunnerNullSuccess','Runner','Failed'),
    @('RunnerNoErrors','Runner','Failed'), @('RunnerExitWithoutErrors','Runner','Failed'),
    @('RunnerMissingScript','Runner','Failed'), @('RunnerPolicyFailures','Runner','Failed')
)
$results = [Collections.Generic.List[object]]::new()
try {
    [IO.Directory]::CreateDirectory((Join-Path $baseRoot 'ProjectSettings')) | Out-Null
    Write-FixtureText $baseRoot 'README.md' "# Fixture`n`n[Guide](AI/Guide.md)"
    Write-FixtureText $baseRoot 'AI/Guide.md' "# Guide`n`nFixture documentation."
    Write-FixtureJson $baseRoot 'Packages/manifest.json' @{dependencies=@{}}
    Write-FixtureJson $baseRoot 'Packages/packages-lock.json' @{dependencies=@{}}
    $assemblyModel = @(
        @{id='MorakMorak.Contracts'; kind='Runtime'; pure=$true; references=@()},
        @{id='MorakMorak.Core'; kind='Runtime'; pure=$true; references=@('MorakMorak.Contracts')},
        @{id='MorakMorak.Editor'; kind='Editor'; pure=$false; references=@('MorakMorak.Core')},
        @{id='MorakMorak.Tests.EditMode'; kind='Test'; pure=$false; references=@('MorakMorak.Core')}
    )
    Write-FixtureJson $baseRoot 'AI/Map.json' @{assemblies=$assemblyModel}
    $fixturePolicy = @{
        schemaVersion=1; codeRoot='Assets/MorakMorak'; architectureMap='AI/Map.json'
        requiredDocuments=@('README.md','AI/Guide.md'); requiredSections=@(@{path='AI/Guide.md'; headings=@('# Guide')})
        templateGroups=@(); markdownRoots=@('README.md','AI'); jsonFiles=@('AI/Map.json')
        sourceRules=$sourcePolicy.sourceRules; sourceExceptions=@()
    }
    Write-FixtureJson $baseRoot 'Tools/Validation/ValidationPolicy.json' $fixturePolicy
    foreach ($assembly in $assemblyModel) {
        $shortName = switch ($assembly.id) {
            'MorakMorak.Contracts' { 'Contracts' }; 'MorakMorak.Core' { 'Core' }
            'MorakMorak.Editor' { 'Editor' }; default { 'Tests' }
        }
        Write-FixtureJson $baseRoot "Assets/MorakMorak/$shortName/$shortName.asmdef" @{
            name=$assembly.id; references=$assembly.references; noEngineReferences=$assembly.pure
            includePlatforms=@(if ($assembly.kind -ne 'Runtime') { 'Editor' })
            optionalUnityReferences=@(if ($assembly.kind -eq 'Test') { 'TestAssemblies' })
        }
    }
    Write-FixtureText $baseRoot 'Assets/MorakMorak/Core/Math.cs' 'public static class MathValue { public static int Add(int left, int right) { return left + right; } }'
    $core = 'Assets/MorakMorak/Core/Core.asmdef'
    $math = 'Assets/MorakMorak/Core/Math.cs'
    foreach ($case in $cases) {
        $name = $case[0]; $kind = $case[1]; $expected = $case[2]
        $caseRoot = Join-Path $fixtureRoot $name
        Copy-Item -LiteralPath $baseRoot -Destination $caseRoot -Recurse
        switch ($name) {
            'MissingDocument' { Remove-Item -LiteralPath (Join-Path $caseRoot 'AI/Guide.md') }
            'BrokenLink' { Write-FixtureText $caseRoot 'README.md' '[Bad](AI/Missing.md)' }
            'MissingSection' { Write-FixtureText $caseRoot 'AI/Guide.md' '# Wrong' }
            'MalformedJson' { Write-FixtureText $caseRoot 'Packages/manifest.json' '{ broken' }
            'PackageShape' { Write-FixtureJson $caseRoot 'Packages/manifest.json' @{dependencies=@()} }
            'DuplicateAssembly' { Change-FixtureJson $caseRoot $core {param($v) $v.name='MorakMorak.Contracts'} }
            'UnknownAssembly' { Change-FixtureJson $caseRoot $core {param($v) $v.references=@('Missing.Assembly')} }
            'GuidAssemblyReference' {
                Change-FixtureJson $caseRoot $core {param($v) $v.references=@('GUID:00000000000000000000000000000001')}
            }
            'UnknownGuidAssembly' { Change-FixtureJson $caseRoot $core {param($v) $v.references=@('GUID:ffffffffffffffffffffffffffffffff')} }
            'AssemblyCycle' { Change-FixtureJson $caseRoot 'Assets/MorakMorak/Contracts/Contracts.asmdef' {param($v) $v.references=@('MorakMorak.Core')} }
            {$_ -in @('RuntimeEditor','PurePlatform')} { Change-FixtureJson $caseRoot $core {param($v) $v.references=@('MorakMorak.Editor')} }
            'EngineReference' { Change-FixtureJson $caseRoot $core {param($v) $v.noEngineReferences=$false} }
            'EditorIsolation' { Change-FixtureJson $caseRoot 'Assets/MorakMorak/Editor/Editor.asmdef' {param($v) $v.includePlatforms=@()} }
            'TestMarker' { Change-FixtureJson $caseRoot 'Assets/MorakMorak/Tests/Tests.asmdef' {param($v) $v.optionalUnityReferences=@()} }
            'AsmrefValid' { Write-FixtureJson $caseRoot 'Assets/MorakMorak/Shared/Shared.asmref' @{reference='MorakMorak.Core'} }
            'AsmrefUnknown' { Write-FixtureJson $caseRoot 'Assets/MorakMorak/Shared/Shared.asmref' @{reference='Missing.Assembly'} }
            'UnassignedSource' { Write-FixtureText $caseRoot 'Assets/MorakMorak/Loose.cs' 'class Loose {}' }
            'NullConditional' { Write-FixtureText $caseRoot $math 'class Example { string Read(string value) { return value?.Trim(); } }' }
            {$_ -in @('DirectClock','ClockException')} { Write-FixtureText $caseRoot $math 'class Example { object Read() { return DateTime.UtcNow; } }' }
            'NumericCast' { Write-FixtureText $caseRoot $math 'class Example { double Read(int value) { return (double)value; } }' }
            'FloatType' { Write-FixtureText $caseRoot $math 'class Example { float value = 0.5f; }' }
            'DecimalType' { Write-FixtureText $caseRoot $math 'class Example { decimal value = 1m; }' }
            'ThemeName' { Write-FixtureText $caseRoot $math 'class Example { string Theme = "Warm"; }' }
            'ThemeLiteral' { Write-FixtureText $caseRoot $math 'class Example { string Theme = "theme-0001"; }' }
            'PlatformNamespace' { Write-FixtureText $caseRoot $math 'using UnityEngine; class Example {}' }
            'CommentsAndStrings' { Write-FixtureText $caseRoot $math "// value?.Trim(); DateTime.UtcNow`nclass Example { string Text = `"DateTime.UtcNow`"; }" }
            'DuplicateGuid' {
                [IO.File]::WriteAllText((Join-Path $caseRoot ($core+'.meta')),'guid: 00000000000000000000000000000001'+"`n",$utf8)
            }
            'OrphanMeta' { Write-FixtureText $caseRoot 'Assets/Orphan.asset.meta' 'guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa' }
            'MissingMeta' { Remove-Item -LiteralPath (Join-Path $caseRoot ($math+'.meta')) }
            'UnknownAssetGuid' { Write-FixtureText $caseRoot 'Assets/Test.asset' 'm_Target: {fileID: 1, guid: ffffffffffffffffffffffffffffffff, type: 3}' }
            'UnknownPrefabGuid' { Write-FixtureText $caseRoot 'Assets/Test.prefab' 'm_Target: {fileID: 1, guid: ffffffffffffffffffffffffffffffff, type: 3}' }
            'ManifestLockMismatch' {
                Write-FixtureJson $caseRoot 'Packages/manifest.json' @{dependencies=@{demo='1.0.0'}}
                Write-FixtureJson $caseRoot 'Packages/packages-lock.json' @{dependencies=@{demo=@{version='2.0.0';dependencies=@{}}}}
            }
            'ManifestLockMissing' { Write-FixtureJson $caseRoot 'Packages/manifest.json' @{dependencies=@{demo='1.0.0'}} }
            'UnknownInputAction' {
                Write-FixtureJson $caseRoot 'Assets/InputSystem_Actions.inputactions' @{maps=@(@{
                    name='Player';id='11111111-1111-1111-1111-111111111111';actions=@();bindings=@(@{id='22222222-2222-2222-2222-222222222222';action='Missing'})
                })}
            }
        }
        if ($name -in @('ClockException','StaleException')) {
            Change-FixtureJson $caseRoot 'Tools/Validation/ValidationPolicy.json' {param($v)
                $v.sourceExceptions=@(@{path=$math;code='DirectClockAccess';line=1;token='DateTime.UtcNow';reason='Host fixture demonstrating reviewed clock adapter exception.'})
            }
        }
        if ($kind -eq 'Runner') {
            Write-RunnerFixture $caseRoot $name
            if ($name -eq 'RunnerMissingScript') {Remove-Item -LiteralPath (Join-Path $caseRoot 'Tools/Validation/Test-ProjectBaseline.ps1')}
        }
        $digest = Get-FixtureDigest $caseRoot
        $scriptPath = if ($kind -eq 'Runner') { Join-Path $caseRoot 'Tools/Validation/Invoke-Validation.ps1' }
            elseif ($kind -eq 'Static') { Join-Path $toolDirectory 'Test-StaticProject.ps1' }
            else { Join-Path $toolDirectory 'Test-ProjectBaseline.ps1' }
        $raw = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -ProjectRoot $caseRoot
        $exitCode = $LASTEXITCODE
        $report = ($raw -join [Environment]::NewLine) | ConvertFrom-Json
        $errors = if ($kind -eq 'Static') { @($report.Errors.Code) }
            elseif ($kind -eq 'Runner') { @($report.NewFindings.Code) }
            else { @($report.Errors) }
        $matched = if ($expected -eq '') { $exitCode -eq 0 -and @($report.Errors).Count -eq 0 }
            else { $exitCode -eq 1 -and @($errors | Where-Object { $_ -match [regex]::Escape($expected) }).Count -gt 0 }
        if ($kind -eq 'Runner') {
            $expectedExit = if ($name -eq 'RunnerPass') {0} else {1}
            $matched = $exitCode -eq $expectedExit -and $report.ExitCode -eq $expectedExit -and $report.Status -ceq $expected -and
                ($report.Checks.Check -join ',') -ceq ($runnerChecks -join ',')
            if ($name -eq 'RunnerKnown') { $matched = $matched -and $report.KnownFindingCount -eq 1 -and $report.NewFindingCount -eq 0 }
            if ($name -eq 'RunnerNew') { $matched = $matched -and $report.NewFindingCount -eq 1 }
            if ($name -eq 'RunnerMalformed') { $matched = $matched -and $errors -contains 'ToolFailure' }
            if ($name -eq 'RunnerPolicyFailures') {
                $expectedFindings = @('SavePolicy/ValidationFinding','OfflinePolicy/ValidationFinding','SaveOfflinePolicyTools/ToolFailure')
                $actualFindings = @($report.NewFindings | ForEach-Object { "$($_.Check)/$($_.Code)" })
                $matched = $matched -and $report.KnownFindingCount -eq 1 -and $report.NewFindingCount -eq 3 -and
                    ($actualFindings -join ',') -ceq ($expectedFindings -join ',')
            }
        }
        $preserved = $digest -ceq (Get-FixtureDigest $caseRoot)
        $results.Add([PSCustomObject]@{Name=$name; Expected=$expected; ExitCode=$exitCode; Passed=($matched -and $preserved); InputsPreserved=$preserved; Diagnostics=$errors})
    }
} finally {
    $resolved = [IO.Path]::GetFullPath($fixtureRoot)
    $allowed = [IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')) + [IO.Path]::DirectorySeparatorChar
    if (-not $resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe fixture cleanup target' }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
$failed = @($results | Where-Object { -not $_.Passed })
[PSCustomObject]@{
    Cases=$results.Count; Passed=($results.Count-$failed.Count); Failed=$failed.Count
    InputPreservationChecks=$results.Count; Results=@($results.ToArray())
    Errors=@($failed | ForEach-Object {'Validation fixture failed: '+$_.Name})
    Scope='Generated non-Scene host fixtures; no Unity, compiler, build or product edits.'
} | ConvertTo-Json -Depth 7
if ($failed.Count -gt 0) { exit 1 }
