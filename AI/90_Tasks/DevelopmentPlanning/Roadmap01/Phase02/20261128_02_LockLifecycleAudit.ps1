param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$baseline=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '20261128_01_OperationAndSaveAsAudit.json')) | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path) -Algorithm SHA256).Hash -cne $_.SHA256} | ForEach-Object Path)
$allowed=@('Assets/MorakMorak/Runtime/Infrastructure/ConfigurationFileStore.cs','Assets/MorakMorak/Tests/EditMode/ConfigurationStorageTests.cs')
foreach($path in $changed){if($path -cnotin $allowed){$errors.Add('Unexpected source change: '+$path)}}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
if($hashes.Count -ne $baseline.CSharpSources){$errors.Add('Unexpected source count')}
$temporary=Join-Path $ProjectRoot ('.utmp/LockLifecycleProbe-'+[Guid]::NewGuid().ToString('N'))
$probe=[ordered]@{}; $child=$null
try {
    [IO.Directory]::CreateDirectory($temporary) | Out-Null
    $lockPath=Join-Path $temporary 'configuration.json.lock'
    foreach($mode in @('normal','exception')) {
        [IO.File]::WriteAllText($lockPath,'')
        $lease=[IO.FileStream]::new($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None,1,[IO.FileOptions]::DeleteOnClose)
        try {
            $blocked=$false
            try {$other=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None); $other.Dispose()}
            catch [IO.IOException] {$blocked=$true}
            catch [UnauthorizedAccessException] {$blocked=$true}
            if(!$blocked){throw 'Exclusive lease failed'}
            if($mode -eq 'exception'){throw [InvalidOperationException]::new('probe failure')}
        } catch [InvalidOperationException] {if($_.Exception.Message -cne 'probe failure'){throw}}
        finally {$lease.Dispose()}
        $probe[$mode+'CloseDeletesLegacyLock']=![IO.File]::Exists($lockPath)
        if(!$probe[$mode+'CloseDeletesLegacyLock']){throw ('DeleteOnClose failed: '+$mode)}
    }
    $helper=Join-Path $temporary 'lease-holder.ps1'; $ready=Join-Path $temporary 'ready.txt'
    $helperText=@'
param([string]$LockPath,[string]$ReadyPath)
$ErrorActionPreference='Stop'
$lease=[IO.FileStream]::new($LockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None,1,[IO.FileOptions]::DeleteOnClose)
[IO.File]::WriteAllText($ReadyPath,'ready')
while($true){[Threading.Thread]::Sleep(50)}
'@
    [IO.File]::WriteAllText($helper,$helperText,[Text.UTF8Encoding]::new($false))
    $start=[Diagnostics.ProcessStartInfo]::new()
    $start.FileName='powershell.exe'; $start.Arguments='-NoProfile -ExecutionPolicy Bypass -File "'+$helper+'" -LockPath "'+$lockPath+'" -ReadyPath "'+$ready+'"'
    $start.UseShellExecute=$false; $start.CreateNoWindow=$true; $start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $child=[Diagnostics.Process]::Start($start)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(![IO.File]::Exists($ready) -and !$child.HasExited -and $timer.ElapsedMilliseconds -lt 5000){[Threading.Thread]::Sleep(20)}
    if(![IO.File]::Exists($ready) -or $child.HasExited){throw 'Isolated lease holder did not become ready'}
    $child.Kill()
    if(!$child.WaitForExit(5000)){throw 'Isolated lease holder did not exit'}
    $probe['ForcedProcessExitDeletesLock']=![IO.File]::Exists($lockPath)
    if(!$probe.ForcedProcessExitDeletesLock){throw 'OS process-exit cleanup failed'}
} catch {$errors.Add('HostLeaseProbeFailure: '+$_.Exception.Message)}
finally {
    if($null -ne $child){if(!$child.HasExited){$child.Kill(); if(!$child.WaitForExit(5000)){throw 'Lease helper still active; temporary files retained'}}; $child.Dispose()}
    $prefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    $resolved=[IO.Path]::GetFullPath($temporary)
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'LockLifecycleProbe-*'){throw 'Unsafe probe cleanup target'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$code=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if($code -ne 0 -or $inventory.TotalPlannedCases -ne ($baseline.PlannedCombinedNUnitCases+3)){$errors.Add('Unexpected test inventory')}
[pscustomobject]@{
    Date='2026-11-28';Task='Roadmap01.Phase02.Step09.LockLifecycle';Status='CodeAndHostProbeOnlyAwaitingUnityResults'
    PriorSourcesPreserved=($baseline.SourceHashes.Count-$changed.Count);ChangedSources=$changed;CSharpSources=$hashes.Count;SourceHashes=$hashes
    HostWindowsDeleteOnCloseProbe=$probe;IsolatedPowerShellHelperOnly=$true;ProductCSharpExecuted=$false
    PlannedCombinedNUnitCases=$inventory.TotalPlannedCases;NewPlannedCases=3
    NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ExistingUserLockFilesDeletedByAI=$false
    Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 10
if($errors.Count){exit 1}
