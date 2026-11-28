param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$baseline=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261127_10_Step08Audit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
foreach($path in $changed) {if($path -cne 'Assets/MorakMorak/Editor/FeatureConfigurationWindow.cs') {$errors.Add('Unexpected prior source change: '+$path)}}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$new=@($hashes | Where-Object {$_.Path -cnotin @($baseline.SourceHashes.Path)} | ForEach-Object Path)
if($new.Count -ne 1 -or $new[0] -cne 'Assets/MorakMorak/Editor/FeatureMutationWindow.cs') {$errors.Add('Unexpected added source set')}
$toolHashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Tools/Validation') -Recurse -File | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
$source=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Editor/FeatureConfigurationWindow.cs'))
$literal=[regex]::Match($source,'(?s)private const string StarterTemplate\s*=\s*@"(.*?)";')
if(!$literal.Success) {throw 'Starter template literal not found'}
$temporary=Join-Path $ProjectRoot ('.utmp/Step09StarterTemplate-'+[Guid]::NewGuid().ToString('N')+'.json')
try {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($temporary)) | Out-Null
    [IO.File]::WriteAllText($temporary,$literal.Groups[1].Value.Replace('""','"'),[Text.UTF8Encoding]::new($false))
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-FeatureConfiguration.ps1') -ProjectRoot $ProjectRoot -DefinitionPath $temporary.Substring($ProjectRoot.Length+1)
    $templateExit=$LASTEXITCODE; $templateReport=($raw -join "`n") | ConvertFrom-Json
    if($templateExit -ne 0 -or $templateReport.Status -cne 'ValidatedDefinitions') {$errors.Add('Starter template schema/reference check failed')}
} finally {
    $allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(![IO.Path]::GetFullPath($temporary).StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) {throw 'Invalid template cleanup path'}
    if(Test-Path -LiteralPath $temporary) {[IO.File]::Delete($temporary)}
}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if($inventoryExit -ne 0 -or $inventory.TotalPlannedCases -ne 776) {$errors.Add('Contract inventory failed or changed')}
[pscustomobject]@{
    Date='2026-11-27';Task='Roadmap01.Phase02.Step09.Followup';Status='CodeAndStaticOnlyAwaitingUserRecheck'
    BaselineSourcesPreserved=($baseline.SourceHashes.Count-$changed.Count);ChangedPriorSources=$changed;NewSources=$new
    CSharpSources=$hashes.Count;SourceHashes=$hashes;ToolHashes=$toolHashes
    TemplateCheck=@{ExitCode=$templateExit;Status=$templateReport.Status;ExplicitFlags=$templateReport.Definitions[0].ExplicitFlags;ExampleIdentifiersNotIssued=$true}
    PlannedCombinedNUnitCases=$inventory.TotalPlannedCases;NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ProductMutationAppliedByAI=$false
    PriorUserSuccess=@{EditorVersion='6000.3.5f2';Passed=776;SourceCount=71;AppliesBeforeTheseEditorChanges=$true}
    LatestUserCompilation=$null;LatestUserNUnit=$null;LatestWindowVisualCheck=$null;LatestMutationGUICheck=$null
    Errors=@($errors.ToArray());ExitCode=$(if($errors.Count){1}else{0})
} | ConvertTo-Json -Depth 10
if($errors.Count){exit 1}
