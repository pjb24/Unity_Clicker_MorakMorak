param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))

$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
$checks = [Collections.Generic.List[object]]::new()
$utf8 = [Text.UTF8Encoding]::new($false)
$outputDirectory = Join-Path $ProjectRoot '.utmp/roadmap02-step01'
[IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
function Read-Json([string]$relative) {
    return ([IO.File]::ReadAllText((Join-Path $ProjectRoot $relative)) | ConvertFrom-Json)
}
function Require([bool]$condition, [string]$message) {
    if (-not $condition) { $errors.Add($message) }
}

$baselinePath = 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFixAudit.json'
$baseline = Read-Json $baselinePath
$preservation = [ordered]@{}
foreach ($group in @('SourceHashes','ToolHashes','Inputs')) {
    $changed = @($baseline.$group | Where-Object {
        $path = Join-Path $ProjectRoot $_.Path
        -not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $_.SHA256
    } | ForEach-Object { $_.Path })
    $preservation[$group] = [ordered]@{ Checked=@($baseline.$group).Count; Changed=$changed }
    Require ($changed.Count -eq 0) "Baseline mismatch: $group"
}
$scripts = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$assemblies = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef')
$sourcePaths = @($baseline.SourceHashes | ForEach-Object { $_.Path })
$added = @($scripts | ForEach-Object { $_.FullName.Substring($ProjectRoot.Length + 1).Replace('\','/') } | Where-Object { $_ -notin $sourcePaths })
Require ($scripts.Count -eq 136 -and $added.Count -eq 0) 'Unexpected C# inventory change'
Require ($assemblies.Count -eq 7) 'Unexpected asmdef inventory change'

$profile = Read-Json 'AI/00_Project/IDENTIFIER_POLICY.json'
$graph = Read-Json 'Assets/MorakMorak/Configuration/FeatureDependencies.json'
$expected = [ordered]@{Resource='feature-0005'; TapResource='feature-0006'; AutomaticProduction='feature-0007'; AutomationPurchase='feature-0008'}
foreach ($name in $expected.Keys) {
    $found = @($profile.featureRegistry | Where-Object { $_.documentName -eq $name -and $_.id -eq $expected[$name] })
    Require ($found.Count -eq 1) "Feature registry mismatch: $name"
}
foreach ($edge in @(@('feature-0006','feature-0005'),@('feature-0007','feature-0005'),@('feature-0008','feature-0007'))) {
    $found = @($graph.dependencies | Where-Object { $_.featureId -eq $edge[0] -and $_.requiredFeatureId -eq $edge[1] -and $_.kind -eq 'Parent' })
    Require ($found.Count -eq 1) "Missing prototype Parent edge: $($edge -join ' -> ')"
}
$demoContents = @()
foreach ($id in @('game-0001','game-0002')) {
    $demo = Read-Json "Assets/MorakMorak/Authoring/DemoConfigurations/$id.json"
    $demoContents += [pscustomobject]@{GameId=$id; Contents=@($demo.contents).Count}
    Require (@($demo.contents).Count -eq 0) "Demo content scope changed: $id"
}
$support = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs'))
Require ($support.Contains('new FeatureSupportInput(1, false, new FeatureSupportInput.Registration[0])')) 'Product support requires review'

$task = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_10_Step01Scope.md'))
$sections = @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')
foreach ($section in $sections) { Require ($task -match "(?m)^# $([regex]::Escape($section))\r?$") "Missing Task section: $section" }
$plan = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261130_07_Roadmap02Phase01Plan.md'))
Require ($plan -match '(?m)^\| 1 \| .*\| 완료 \|\r?$') 'Step 1 status is not complete'
foreach ($number in 2..9) { Require ($plan -match "(?m)^\| $number \| .*\| 대기 \|\r?$") "Step $number must remain pending" }
$roadmap = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md'))
Require ($roadmap.Contains('Step 1 완료')) 'Roadmap must reflect Step 1 completion'
Require (-not ($roadmap -match '(?m)^- \[x\]')) 'Roadmap Phase completion was advanced'

$known = Read-Json 'Tools/Validation/KnownFindings.json'
$knownMessages = @($known.findings | ForEach-Object { $_.message })
$knownObserved = 0
foreach ($check in @('StaticProject','RuleDocuments','Architecture','NumericPolicy','TimePolicy','IdentifierPolicy','FeatureGraph','FeatureConfiguration','PresentationPackage','Phase02Contracts','ProjectBaseline')) {
    $tool = Join-Path $ProjectRoot "Tools/Validation/Test-$check.ps1"
    $raw = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $tool -ProjectRoot $ProjectRoot)
    $code = $LASTEXITCODE
    $rawText = $raw -join [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $outputDirectory "$check.json"),$rawText + [Environment]::NewLine,$utf8)
    $report = $null
    try { $report = $rawText | ConvertFrom-Json } catch { $errors.Add("Invalid report: $check") }
    $valid = $null -ne $report -and $report.PSObject.Properties.Name -contains 'Errors' -and $report.Errors -is [array]
    Require $valid "Missing Errors array: $check"
    $findings = @()
    if ($valid) {
        $findings = @($report.Errors | Where-Object { $null -ne $_ } | ForEach-Object {
            $_.ToString().Replace(($ProjectRoot.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar),'').Replace('\','/')
        })
    }
    $new = @($findings | Where-Object { $check -ne 'ProjectBaseline' -or $_ -notin $knownMessages })
    if ($check -eq 'ProjectBaseline') {
        $knownObserved = @($findings | Where-Object { $_ -in $knownMessages }).Count
        Require ($code -eq 1 -and $knownObserved -eq 6 -and $new.Count -eq 0) 'ProjectBaseline differs from six known findings'
    } else { Require ($code -eq 0 -and $findings.Count -eq 0) "Static check failed: $check" }
    $scalars = [ordered]@{}
    if ($null -ne $report) {
        foreach ($property in $report.PSObject.Properties) {
            if ($null -ne $property.Value -and ($property.Value -is [string] -or $property.Value -is [ValueType])) { $scalars[$property.Name] = $property.Value }
        }
    }
    $checks.Add([pscustomobject]@{Check=$check; ExitCode=$code; KnownFindings=($findings.Count-$new.Count); Errors=$new; Summary=$scalars})
}
$result = [ordered]@{
    Date='2026-11-30'; Task='Roadmap02.Phase01.Step01'
    Status=$(if ($errors.Count -eq 0) {'KnownFindingsOnly'} else {'Failed'})
    ExitCode=1; Step01Complete=($errors.Count -eq 0); Phase01Complete=$false
    Baseline=$baselinePath; Preservation=$preservation
    Scripts=$scripts.Count; Assemblies=$assemblies.Count; NewSources=$added
    FeatureIds=$expected; DemoContents=$demoContents
    ProductSupportRegistrations=0; ProductSupportRevision=1
    Package=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt')).Trim()
    TaskSections=$sections.Count; CompletedSubsteps=@('1-1','1-2','1-3'); PendingSteps=@(2..9)
    StaticChecks=@($checks.ToArray()); NewFindingCount=$errors.Count; KnownFindingCount=$knownObserved
    PriorUserEvidence='Roadmap01 report04: 1089 passed; report06: all passed after restoration, exact final count unreported. No new NUnit execution.'
    UnityExecutedByAI=$false; NUnitExecutedByAI=$false; BuildExecutedByAI=$false; SceneOperationsByAI=$false
    UnitTestsAdded=$false; ManualWorkRequired=$false
    Scope='Read-only source/data audit and host checks. Summary only; detailed output in ignored .utmp/roadmap02-step01. Six known GUID findings retain exit code 1.'
    Errors=@($errors.ToArray())
}
$json = $result | ConvertTo-Json -Depth 15
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_10_Step01Audit.json'),$json + [Environment]::NewLine,$utf8)
[pscustomobject]@{Status=$result.Status; Checks=$checks.Count; NewFindings=$errors.Count; KnownFindings=$knownObserved; Errors=@($errors.ToArray())} | ConvertTo-Json -Depth 5
exit 1
