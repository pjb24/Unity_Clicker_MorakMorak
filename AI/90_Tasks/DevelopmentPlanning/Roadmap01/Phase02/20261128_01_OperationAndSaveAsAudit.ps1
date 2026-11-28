param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$baseline=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261127_12_Step09FollowupAudit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$allowed=@('Assets/MorakMorak/Editor/FeatureConfigurationWindow.cs','Assets/MorakMorak/Runtime/Contracts/FeatureDiagnostic.cs','Assets/MorakMorak/Runtime/Application/FeatureConfigurationEditorModel.cs','Assets/MorakMorak/Runtime/Infrastructure/ConfigurationFileStore.cs','Assets/MorakMorak/Tests/EditMode/ConfigurationStorageTests.cs')
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
foreach($path in $changed){if($path -cnotin $allowed){$errors.Add('Unexpected source change: '+$path)}}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
if($hashes.Count -ne $baseline.CSharpSources){$errors.Add('Unexpected source count change')}
# Check Windows filesystem sharing/replacement independently, never executing product C#.
$temporary=Join-Path $ProjectRoot ('.utmp/ConfigurationLeaseProbe-'+[Guid]::NewGuid().ToString('N'))
$sharingBlocked=$false; $replaceWithLockPresent=$false; $releasedLockReopened=$false
try {
    [IO.Directory]::CreateDirectory($temporary) | Out-Null
    $target=Join-Path $temporary 'target.json'; $replacement=Join-Path $temporary 'replacement.json'; $lockPath=$target+'.lock'
    [IO.File]::WriteAllText($target,'{"before":true}'); [IO.File]::WriteAllText($replacement,'{"after":true}')
    $lease=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    try {
        try {$other=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None); $other.Dispose()}
        catch [IO.IOException] {$sharingBlocked=$true}
        [IO.File]::Replace($replacement,$target,[NullString]::Value)
        $replaceWithLockPresent=[IO.File]::ReadAllText($target) -ceq '{"after":true}'
    } finally {$lease.Dispose()}
    $lease=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    $lease.Dispose(); $releasedLockReopened=[IO.File]::Exists($lockPath)
    if(!$sharingBlocked -or !$replaceWithLockPresent -or !$releasedLockReopened){$errors.Add('Host filesystem lease probe failed')}
} finally {
    $prefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    $resolved=[IO.Path]::GetFullPath($temporary)
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'ConfigurationLeaseProbe-*'){throw 'Unsafe lease probe cleanup target'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$code=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if($code -ne 0 -or $inventory.TotalPlannedCases -ne ($baseline.PlannedCombinedNUnitCases+3)){$errors.Add('Unexpected test inventory')}
[pscustomobject]@{
    Date='2026-11-28';Task='Roadmap01.Phase02.Step09.OperationAndSaveAs';Status='CodeAndStaticOnlyAwaitingUserExecution'
    PriorSourcesPreserved=($baseline.SourceHashes.Count-$changed.Count);ChangedSources=$changed;CSharpSources=$hashes.Count;SourceHashes=$hashes
    Phase1PlannedCases=$inventory.Phase1PlannedCases;Phase2PlannedCases=$inventory.Phase2PlannedCases;PlannedCombinedNUnitCases=$inventory.TotalPlannedCases;NewPlannedCases=3
    HostFilesystemProbe=@{ConcurrentLeaseRejected=$sharingBlocked;JsonReplacedWhileSeparateLockExists=$replaceWithLockPresent;ReleasedPersistentLockReopened=$releasedLockReopened;ProductCodeExecuted=$false}
    NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;UserFilesOverwrittenByAI=$false
    LatestUserCompilation=$null;LatestUserNUnit=$null;LatestUserUI=$null;Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 10
if($errors.Count){exit 1}
