param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new()
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($folder+'20261129_08_Step05CompositionAudit.json'))) | ConvertFrom-Json
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256} | ForEach-Object Path)
if($changed.Count -ne 0){$errors.Add('Prior CSharp sources changed: '+($changed -join ', '))}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
$oldPaths=@($baseline.SourceHashes | ForEach-Object Path)
$added=@($hashes | Where-Object {$_.Path -notin $oldPaths} | ForEach-Object Path)
$expectedAdded=@(
    'Assets/MorakMorak/Editor/PresentationPreviewWindow.cs',
    'Assets/MorakMorak/Runtime/Application/PresentationDisplayPlan.cs',
    'Assets/MorakMorak/Runtime/Application/PresentationPreviewController.cs',
    'Assets/MorakMorak/Runtime/Presentation/AudioSourcePresentationFeedback.cs',
    'Assets/MorakMorak/Runtime/Presentation/IUnityPresentationFeedback.cs',
    'Assets/MorakMorak/Runtime/Presentation/IUnityPresentationFeedbackFactory.cs',
    'Assets/MorakMorak/Runtime/Presentation/UnityPresentationViewFactory.cs',
    'Assets/MorakMorak/Tests/EditMode/PresentationPreviewTests.cs')
if($hashes.Count -ne 130 -or $added.Count -ne $expectedAdded.Count){$errors.Add('Unexpected source count')}
foreach($path in $added){
    if($path -notin $expectedAdded){$errors.Add('Unexpected new source: '+$path)}
    $meta=Join-Path $ProjectRoot ($path+'.meta')
    if(!(Test-Path -LiteralPath $meta) -or [IO.File]::ReadAllText($meta) -cnotmatch '(?m)^guid: [a-f0-9]{32}\r?$'){$errors.Add('Invalid non-Scene metadata: '+$path)}
}
foreach($inputRow in $baseline.Inputs){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $inputRow.Path)).Hash -cne $inputRow.SHA256){$errors.Add('Prior demo input changed: '+$inputRow.Path)}}
$pointer='Assets/MorakMorak/Generated/Presentation/current-package.txt'
$package='Assets/MorakMorak/Generated/Presentation/'+[IO.File]::ReadAllText((Join-Path $ProjectRoot $pointer))
if($package -cne $baseline.Package){$errors.Add('Prior package pointer changed')}
$manifestPath=Join-Path $ProjectRoot ($package+'/manifest.json')
if((Get-FileHash -LiteralPath $manifestPath).Hash -cne $baseline.ManifestSHA256){$errors.Add('Prior manifest changed')}
$manifest=[IO.File]::ReadAllText($manifestPath) | ConvertFrom-Json
foreach($entry in $manifest.entries){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot ($package+'/'+$entry.payloadPath))).Hash -cne $entry.payloadSha256){$errors.Add('Prior payload changed: '+$entry.payloadPath)}}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
$analysisExit=$LASTEXITCODE;$analysis=($raw -join [Environment]::NewLine) | ConvertFrom-Json
if($analysisExit -ne 0 -or $analysis.Errors.Count -ne 0 -or $analysis.Warnings.Count -ne 0 -or $analysis.Sources -ne 130 -or $analysis.Assemblies -ne 7){$errors.Add('Static CSharp analysis mismatch')}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit=$LASTEXITCODE;$inventory=($raw -join [Environment]::NewLine) | ConvertFrom-Json
$suite=@($inventory.Methods | Where-Object File -ceq 'PresentationPreviewTests.cs')
if($inventoryExit -ne 0 -or $inventory.TotalPlannedCases -ne 1060 -or $suite.Count -ne 15 -or ($suite | Measure-Object PlannedCases -Sum).Sum -ne 32){$errors.Add('Static suite inventory mismatch')}
$validation=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($folder+'20261130_01_Step06StaticValidationSummary.json'))) | ConvertFrom-Json
if($validation.Status -cne 'KnownFindingsOnly' -or $validation.ExitCode -ne 1 -or $validation.NewFindingCount -ne 0 -or $validation.KnownFindingCount -ne 6 -or $validation.Checks.Count -ne 15){$errors.Add('Unexpected aggregate static result')}
[pscustomobject]@{
    Date='2026-11-30';Task='Roadmap01.Phase03.Step06';Status=$(if($errors.Count){'Failed'}else{'CompletePrepared'})
    SourceHashes=$hashes;CurrentCSharpSources=$hashes.Count;ChangedExistingSources=$changed;NewSources=$added
    Inputs=$baseline.Inputs;Package=$package;ManifestSHA256=(Get-FileHash -LiteralPath $manifestPath).Hash
    CSharpErrors=$analysis.Errors;CSharpWarnings=$analysis.Warnings;Assemblies=$analysis.Assemblies
    Phase1PlannedCases=$inventory.Phase1PlannedCases;Phase2PlannedCases=$inventory.Phase2PlannedCases;Phase3PlannedCases=$inventory.Phase3PlannedCases;TotalPlannedCases=$inventory.TotalPlannedCases;TestMethods=$inventory.Methods.Count
    Step06PlannedCases=($suite | Measure-Object PlannedCases -Sum).Sum;Step06TestMethods=$suite.Count
    AggregateStatus=$validation.Status;AggregateExitCode=$validation.ExitCode;NewFindingCount=$validation.NewFindingCount;KnownFindingCount=$validation.KnownFindingCount
    NativeRenderingVerified=$false;NativePlaybackVerified=$false;ActualClickVerified=$false
    NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequiredNow=$false
    Scope='Static source/supply preservation and metadata type/inventory checks only. Actual Unity rendering/input/NUnit remain Step 9.'
    Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
