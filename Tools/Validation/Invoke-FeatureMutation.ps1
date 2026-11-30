param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),
    [ValidateSet('Inspect','Apply','Restore')][string]$Mode='Inspect',
    [ValidateSet('ClearChildRequest','IgnoreAdditionalDependency','AllowUnimplementedOn','ThemeOffChangesRequests','AllowThemeBehaviorField','AllowMissingThemeRole','AllowMissingThemeAsset','AcceptStalePresentationRequest')][string]$Mutation,
    [switch]$Utf8Output
)
# User-invoked source mutation only. Never launches Unity, a compiler or tests.
$ErrorActionPreference='Stop'
if ($Utf8Output) {[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)}
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$statePath=Join-Path $ProjectRoot 'Library/MorakMorakFeatureMutation.json'
$encoding=[Text.UTF8Encoding]::new($false,$true)
function Equal-Bytes([byte[]]$Left,[byte[]]$Right) {return [Convert]::ToBase64String($Left) -ceq [Convert]::ToBase64String($Right)}
function Mutation-Target($Entry) {
    if ($Entry.path -cnotmatch '\AAssets/MorakMorak/Runtime/(Core/(FeatureAvailabilityEvaluator|ThemeSelectionResolver|ThemeValueReader|ThemeDefinitionValidator)|Application/(FeatureConfigurationEditorModel|PresentationCompositionWorkspace)|Presentation/UnityThemeAssetResolver)\.cs\z') {throw 'Invalid mutation target'}
    return Join-Path $ProjectRoot $Entry.path
}
function Mutated-Bytes([byte[]]$Original,$Entry) {
    $text=$encoding.GetString($Original)
    if ([regex]::Matches($text,[regex]::Escape($Entry.from)).Count -ne 1) {throw 'Mutation anchor changed or ambiguous; no source overwritten'}
    return ,$encoding.GetBytes($text.Replace($Entry.from,$Entry.to))
}
try {
    $manifest=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Phase02Verification.json')) | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) {throw 'Unsupported mutation manifest'}
    $phase3=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Phase03Verification.json')) | ConvertFrom-Json
    if ($phase3.schemaVersion -ne 1 -or $phase3.mutations -isnot [array]) {throw 'Unsupported Phase 3 mutation manifest'}
    $manifest.mutations=@($manifest.mutations)+@($phase3.mutations)
    if (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakPolicyMutation.json')) {throw 'Restore Phase 1 policy mutation first'}
    $state=$null; if (Test-Path -LiteralPath $statePath) {$state=[IO.File]::ReadAllText($statePath) | ConvertFrom-Json}
    if ($Mode -eq 'Inspect') {
        [pscustomobject]@{Mode=$(if($state){$state.Id}else{'None'});BackupExists=($null -ne $state);Errors=@();Scope='Inspection only; no source edits or tests'} | ConvertTo-Json
        exit 0
    }
    if ($Mode -eq 'Apply') {
        if ($state) {throw 'An active mutation backup exists; restore it before applying another'}
        $entries=@($manifest.mutations | Where-Object {$_.id -ceq $Mutation})
        if ($entries.Count -ne 1) {throw 'Select exactly one mutation'}
        $entry=$entries[0]; $target=Mutation-Target $entry
        $original=[IO.File]::ReadAllBytes($target); $mutated=Mutated-Bytes $original $entry
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($statePath)) | Out-Null
        # CreateNew backup before touching the source; never replace a prior recovery record.
        $backup=$encoding.GetBytes(([ordered]@{Schema=1;Id=$entry.id;Path=$entry.path;Original=[Convert]::ToBase64String($original);Mutated=[Convert]::ToBase64String($mutated)} | ConvertTo-Json))
        $stream=[IO.File]::Open($statePath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try {$stream.Write($backup,0,$backup.Length); $stream.Flush($true)} finally {$stream.Dispose()}
        if (!(Equal-Bytes ([IO.File]::ReadAllBytes($target)) $original)) {throw 'Source changed while preparing backup; recovery record retained'}
        [IO.File]::WriteAllBytes($target,$mutated)
        [pscustomobject]@{Mode=$entry.id;Path=$entry.path;ExpectedFailedTest=$entry.test;Expected=$entry.expected;Errors=@();TestsExecuted=$false} | ConvertTo-Json
        exit 0
    }
    if (!$state) {throw 'No feature mutation backup exists'}
    $entries=@($manifest.mutations | Where-Object {$_.id -ceq $state.Id})
    if ($state.Schema -ne 1 -or $entries.Count -ne 1 -or $state.Path -cne $entries[0].path) {throw 'Invalid mutation backup; preserve it for manual recovery'}
    $entry=$entries[0]; $target=Mutation-Target $entry
    $original=[Convert]::FromBase64String($state.Original); $mutated=[Convert]::FromBase64String($state.Mutated)
    if (!(Equal-Bytes (Mutated-Bytes $original $entry) $mutated)) {throw 'Backup contents do not match the mutation manifest'}
    $current=[IO.File]::ReadAllBytes($target)
    if (!(Equal-Bytes $current $mutated) -and !(Equal-Bytes $current $original)) {throw 'Source edited after mutation; no overwrite. Preserve/merge edits using the retained backup'}
    if (!(Equal-Bytes $current $original)) {[IO.File]::WriteAllBytes($target,$original)}
    if (!(Equal-Bytes ([IO.File]::ReadAllBytes($target)) $original)) {throw 'Restored byte comparison failed; backup retained'}
    [IO.File]::Delete($statePath)
    [pscustomobject]@{Mode='None';RestoredExactBytes=$true;Errors=@();TestsExecuted=$false} | ConvertTo-Json
} catch {
    [pscustomobject]@{Errors=@($_.Exception.Message);Mode=$Mode;TestsExecuted=$false} | ConvertTo-Json
    exit 1
}
