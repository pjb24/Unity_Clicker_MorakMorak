param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
function Read-TaskFile([string]$path) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $path)) }
function Hash-TaskFile([string]$path) { (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $path) -Algorithm SHA256).Hash }
$taskDirectory = 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$taskPath = $taskDirectory + '20261129_04_Step01ThemePolicy.md'
$planPath = $taskDirectory + '20261129_03_Roadmap01Phase03Plan.md'
$reportPath = $taskDirectory + '20261129_04_Step01ThemePolicyAudit.json'
$prior = (Read-TaskFile 'AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02FinalAudit.json') | ConvertFrom-Json
if ((Test-Path -LiteralPath (Join-Path $ProjectRoot $reportPath)) -and (Get-Item -LiteralPath (Join-Path $ProjectRoot $reportPath)).Length -gt 0) {
    $baselineReport = (Read-TaskFile $reportPath) | ConvertFrom-Json
    $baseline = $baselineReport.PreservedFileHashes
    if ($baseline.PSObject.Properties.Name -contains 'value') { $baseline = $baseline.value }
} else {
    $baseline = (Read-TaskFile '.utmp/phase03-step01-before.json') | ConvertFrom-Json
}
if ($baseline.Count -ne 198) { $errors.Add('Missing Step 1 pre-change fingerprint inventory') }
$changed = @($baseline | Where-Object { (Hash-TaskFile $_.Path) -cne $_.SHA256 } | ForEach-Object Path)
if ($changed.Count) { $errors.Add('Product/tool/profile/map files changed during policy-only Step 1') }
$sourceChanged = @($prior.SourceHashes | Where-Object { (Hash-TaskFile $_.Path) -cne $_.SHA256 } | ForEach-Object Path)
$sources = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
$asmdefs = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef')
if ($sourceChanged.Count -or $sources.Count -ne 72 -or $asmdefs.Count -ne 7) { $errors.Add('Phase 2 source baseline mismatch') }
$currentTracked = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak'),(Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File | Where-Object { $_.Extension -in '.cs','.asmdef','.json','.ps1','.md','.meta' } | ForEach-Object { $_.FullName.Substring($ProjectRoot.Length + 1).Replace('\','/') })
$expectedTracked = @($baseline | Where-Object { $_.Path.StartsWith('Assets/') -or $_.Path.StartsWith('Tools/') } | ForEach-Object Path)
$addedOrRemoved = @(Compare-Object $expectedTracked $currentTracked | ForEach-Object InputObject)
if ($addedOrRemoved.Count) { $errors.Add('Product/validation inventory added or removed files') }
$taskText = Read-TaskFile $taskPath
$planText = Read-TaskFile $planPath
$sections = @('작업 정보','작업 목적','작업 대상','작업 전 상태','조사 내용','작업 내용','영향 범위','검증 내용','검증 결과','후속 작업','관련 문서','관련 작업 기록','작성 완료 기준')
foreach ($section in $sections) {
    if ($taskText -notmatch ('(?m)^# ' + [regex]::Escape($section) + '\r?$')) { $errors.Add('Missing task section: ' + $section) }
}
$decisions = @([regex]::Matches($taskText, '(?m)^\| D[1-8] '))
if ($decisions.Count -ne 8) { $errors.Add('Expected eight decision-to-owner/test rows') }
foreach ($number in 1..4) {
    if ($taskText -notmatch ('(?m)^## 1-' + $number + '\..*완료')) { $errors.Add('Substep not completed: 1-' + $number) }
}
$stateRows = @([regex]::Matches($planText, '(?m)^\| ([0-9]+) \|[^\r\n]+'))
if ($stateRows.Count -ne 10 -or $stateRows[0].Value -notmatch '완료') { $errors.Add('Plan Step 1 status mismatch') }
foreach ($row in @($stateRows | Select-Object -Skip 1)) {
    if ($row.Value -notmatch '\| 대기 \|$') { $errors.Add('Later Step was advanced unexpectedly: ' + $row.Value) }
}
$ownerPaths = @('AI/02_Systems/GamePresentation.md','AI/02_Systems/GameConfiguration.md','AI/00_Project/IDENTIFIER_POLICY.md','AI/00_Project/ARCHITECTURE.md','AI/02_Systems/GameSession.md')
$presentation = Read-TaskFile $ownerPaths[0]
$configuration = Read-TaskFile $ownerPaths[1]
foreach ($required in @('themeSchema','themeRevision','NeutralOff','NeutralUnassigned','Configured','Explicit','action-icon','action-sound','65,536','262,144','초기화 전')) {
    if (!$presentation.Contains($required)) { $errors.Add('Presentation decision missing: ' + $required) }
}
foreach ($required in @('selectionSchema','packageSchema','sourceSha256','payloadSha256','editor-demo','product','staging workspace','미지원','4,096')) {
    if (!$configuration.Contains($required)) { $errors.Add('Configuration decision missing: ' + $required) }
}
$profile = (Read-TaskFile 'AI/00_Project/IDENTIFIER_POLICY.json') | ConvertFrom-Json
if ($profile.themeRegistryStatus -cne 'design-examples-only' -or $profile.definitionSchema -ne 1 -or $profile.saveSchema -ne 1 -or $profile.featureRegistry.Count -ne 30) { $errors.Add('Existing schema/example/feature contract changed') }
foreach ($path in @('AI/00_Project/PROJECT_MEMORY.md','AI/04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md','AI/04_Implementation_Roadmap/README.md','AI/90_Tasks/README.md')) {
    if (!(Read-TaskFile $path).Contains('Step 2')) { $errors.Add('Next-step state missing: ' + $path) }
}
$known = (Read-TaskFile 'Tools/Validation/KnownFindings.json') | ConvertFrom-Json
$staticPath = $taskDirectory + '20261129_04_Step01StaticValidationSummary.json'
$static = (Read-TaskFile $staticPath) | ConvertFrom-Json
if ($static.Status -notin 'Passed','KnownFindingsOnly' -or $static.Checks.Count -ne 14 -or $static.NewFindingCount -ne 0 -or $static.NewFindings.Count -ne 0) {
    $errors.Add('Full static validation has missing checks or new findings')
}
if ($static.KnownFindingCount -ne $known.findings.Count) { $errors.Add('Known finding inventory mismatch') }
[pscustomobject]@{
    Date = '2026-11-29'; Task = 'Roadmap01.Phase03.Step01'; Status = $(if ($errors.Count) {'Failed'} else {'Complete'})
    Scope = 'Policy/document consistency and preserved static baseline; no new policy runtime or Unity execution'
    SubstepsCompleted = @('1-1','1-2','1-3','1-4'); Decisions = $decisions.Count; RequiredTaskSections = $sections.Count
    CurrentCSharpSources = $sources.Count; ActualAsmdefs = $asmdefs.Count
    Phase2SourceBaseline = '../Phase02/20261129_02_Phase02FinalAudit.json'; ChangedPhase2Sources = $sourceChanged
    PreservedFileHashes = @($baseline | ForEach-Object { [pscustomobject]@{Path=$_.Path;SHA256=$_.SHA256} }); ChangedPreservedFiles = $changed; AddedOrRemovedProductToolFiles = $addedOrRemoved
    OwnerDocumentHashes = @($ownerPaths | ForEach-Object { [pscustomobject]@{Path=$_;SHA256=(Hash-TaskFile $_)} })
    TaskSHA256 = Hash-TaskFile $taskPath; PlanSHA256 = Hash-TaskFile $planPath
    ArchitectureMapChanged = $false; IdentifierProfileChanged = $false; NewPermanentIdsIssued = $false
    FullStaticValidation = [pscustomobject]@{Path=$staticPath;Status=$static.Status;ExitCode=$static.ExitCode;Checks=$static.Checks.Count;NewFindingCount=$static.NewFindingCount;KnownFindingCount=$static.KnownFindingCount}
    PriorUserNUnitSuccess = 782; PriorSuccessIsNotNewExecutionEvidence = $true
    KnownFindings = @($known.findings | ForEach-Object { [pscustomobject]@{Id=$_.id;Owner=$_.owner;Status=$_.status} })
    NewNUnitWritten = $false; NUnitExecutedByAI = $false; UnityExecutedByAI = $false; BuildExecutedByAI = $false; SceneOperationsByAI = $false
    AdditionalManualWorkRequiredNow = $false; Errors = @($errors.ToArray())
} | ConvertTo-Json -Depth 12
if ($errors.Count) { exit 1 }
