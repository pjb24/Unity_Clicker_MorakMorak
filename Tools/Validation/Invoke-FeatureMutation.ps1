param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),
    [ValidateSet('Inspect','Apply','Restore')][string]$Mode='Inspect',
    [string]$Mutation,
    [string]$Phase2ManifestPath,
    [string]$Phase3ManifestPath,
    [switch]$Utf8Output
)
# User-invoked source mutation only. Never launches Unity, a compiler or tests.
$ErrorActionPreference='Stop'
if ($Utf8Output) {[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)}
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$encoding=[Text.UTF8Encoding]::new($false,$true)
function Equal-Bytes([byte[]]$Left,[byte[]]$Right) {return [Convert]::ToBase64String($Left) -ceq [Convert]::ToBase64String($Right)}
try {
    . (Join-Path $PSScriptRoot 'FeatureMutation.Manifest.ps1')
    $entries=@(Get-FeatureMutationEntries $ProjectRoot $PSScriptRoot $Phase2ManifestPath $Phase3ManifestPath)
    # GUI consumes this validated projection; it never parses manifests independently.
    $choices=@($entries | Select-Object id,path,test,expected,caseSelector)
    $phase2Count=@($entries | Where-Object {$_.ManifestPhase -eq 2}).Count
    $phase3Count=@($entries | Where-Object {$_.ManifestPhase -eq 3}).Count
    $statePath=Get-MutationLocalPath $ProjectRoot 'Library/MorakMorakFeatureMutation.json'
    $policyState=Get-MutationLocalPath $ProjectRoot 'Library/MorakMorakPolicyMutation.json'
    if (Test-Path -LiteralPath $policyState) {throw 'Restore Phase 1 policy mutation first'}
    $state=$null; if (Test-Path -LiteralPath $statePath) {$state=[IO.File]::ReadAllText($statePath) | ConvertFrom-Json}
    if ($Mode -eq 'Inspect' -and !$state) {
        [pscustomobject]@{SchemaVersion=1;Mode='None';BackupExists=$false;AvailableMutations=@($entries.id);Mutations=$choices;Phase2MutationCount=$phase2Count;Phase3MutationCount=$phase3Count;Errors=@();TestsExecuted=$false;Scope='Inspection only; no source edits or tests'} | ConvertTo-Json -Depth 5
        exit 0
    }
    if ($Mode -eq 'Apply') {
        if ($state) {throw 'An active mutation backup exists; restore it before applying another'}
        $selected=@($entries | Where-Object {$_.id -ceq $Mutation})
        if ($selected.Count -ne 1) {throw 'Select exactly one mutation'}
        $entry=$selected[0]; $target=Get-MutationTarget $ProjectRoot $entry
        $original=[IO.File]::ReadAllBytes($target); $mutated=Get-MutationBytes $original $entry
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($statePath)) | Out-Null
        # CreateNew backup before touching the source; never replace a prior recovery record.
        $backup=$encoding.GetBytes(([ordered]@{Schema=1;Id=$entry.id;Path=$entry.path;Original=[Convert]::ToBase64String($original);Mutated=[Convert]::ToBase64String($mutated)} | ConvertTo-Json))
        $stream=[IO.File]::Open($statePath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try {$stream.Write($backup,0,$backup.Length); $stream.Flush($true)} finally {$stream.Dispose()}
        if (!(Equal-Bytes ([IO.File]::ReadAllBytes($target)) $original)) {throw 'Source changed while preparing backup; recovery record retained'}
        [IO.File]::WriteAllBytes($target,$mutated)
        [pscustomobject]@{Mode=$entry.id;Path=$entry.path;ExpectedFailedTest=$entry.test;Expected=$entry.expected;OriginalSha256=(Get-MutationHash $original);MutatedSha256=(Get-MutationHash $mutated);Diff=@{From=$entry.from;To=$entry.to};Errors=@();TestsExecuted=$false} | ConvertTo-Json -Depth 5
        exit 0
    }
    if (!$state) {throw 'No feature mutation backup exists'}
    $selected=@($entries | Where-Object {$_.id -ceq $state.Id})
    if ($state.Schema -ne 1 -or $selected.Count -ne 1 -or $state.Path -cne $selected[0].path) {throw 'Invalid mutation backup; preserve it for manual recovery'}
    $entry=$selected[0]; $target=Get-MutationTarget $ProjectRoot $entry
    $original=[Convert]::FromBase64String($state.Original); $mutated=[Convert]::FromBase64String($state.Mutated)
    if (!(Equal-Bytes (Get-MutationBytes $original $entry) $mutated)) {throw 'Backup contents do not match the mutation manifest'}
    $current=[IO.File]::ReadAllBytes($target)
    if ($Mode -eq 'Inspect') {
        $sourceState=if(Equal-Bytes $current $mutated){'Mutated'}elseif(Equal-Bytes $current $original){'Original'}else{'Edited'}
        [pscustomobject]@{SchemaVersion=1;Mode=$entry.id;Path=$entry.path;BackupExists=$true;SourceState=$sourceState;RestoreBlocked=($sourceState -eq 'Edited');OriginalSha256=(Get-MutationHash $original);CurrentSha256=(Get-MutationHash $current);AvailableMutations=@($entries.id);Mutations=$choices;Phase2MutationCount=$phase2Count;Phase3MutationCount=$phase3Count;Errors=@();TestsExecuted=$false} | ConvertTo-Json -Depth 5
        exit 0
    }
    if (!(Equal-Bytes $current $mutated) -and !(Equal-Bytes $current $original)) {throw 'Source edited after mutation; no overwrite. Preserve/merge edits using the retained backup'}
    if (!(Equal-Bytes $current $original)) {[IO.File]::WriteAllBytes($target,$original)}
    if (!(Equal-Bytes ([IO.File]::ReadAllBytes($target)) $original)) {throw 'Restored byte comparison failed; backup retained'}
    [IO.File]::Delete($statePath)
    [pscustomobject]@{Mode='None';RestoredExactBytes=$true;OriginalSha256=(Get-MutationHash $original);RestoredSha256=(Get-MutationHash ([IO.File]::ReadAllBytes($target)));Diff=@{From=$entry.to;To=$entry.from};Errors=@();TestsExecuted=$false} | ConvertTo-Json -Depth 5
} catch {
    [pscustomobject]@{Errors=@($_.Exception.Message);Mode=$Mode;TestsExecuted=$false} | ConvertTo-Json
    exit 1
}
