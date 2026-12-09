# Shared read-only manifest/path/byte rules for CLI and metadata-only analysis.
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
function Get-MutationLocalPath([string]$Root, [string]$Relative) {
    if ([string]::IsNullOrWhiteSpace($Relative) -or $Relative.Contains('\') -or
        [IO.Path]::IsPathRooted($Relative) -or $Relative.Contains(':') -or
        @($Relative.Split('/') | Where-Object { $_ -in @('', '.', '..') }).Count) { throw 'Invalid mutation path' }
    $rootPath=[IO.Path]::GetFullPath($Root).TrimEnd('\','/')
    $target=[IO.Path]::GetFullPath((Join-Path $rootPath $Relative))
    if (!$target.StartsWith($rootPath+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Mutation path escapes root' }
    $cursor=$rootPath
    foreach ($part in @('')+@($Relative.Split('/'))) {
        if ($part) {$cursor=Join-Path $cursor $part}
        if ((Test-Path -LiteralPath $cursor) -and ((Get-Item -Force -LiteralPath $cursor).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Mutation paths must not traverse reparse points'
        }
    }
    return $target
}
function Get-MutationTarget([string]$Root, $Entry) {
    $legacy='\AAssets/MorakMorak/Runtime/(Core/(FeatureAvailabilityEvaluator|ThemeSelectionResolver|ThemeValueReader|ThemeDefinitionValidator)|Application/(FeatureConfigurationEditorModel|PresentationCompositionWorkspace)|Presentation/UnityThemeAssetResolver)\.cs\z'
    $phase2='\AAssets/MorakMorak/Runtime/(Core/(AutomationPurchaseTransition|PrototypePolicyMath)|Application/(GameSession|FeatureConfigurationWorkspace|ThemeDecorationCoordinator))\.cs\z'
    $phase3='\AAssets/MorakMorak/Runtime/(Bootstrap/PlayerGameplayHost|Presentation/PlayerObservationSession)\.cs\z'
    $pattern=if ($Entry.RequiresSourceHash) {if ($Entry.ManifestPhase -eq 3) {$phase3} else {$phase2}} else {$legacy}
    if ($Entry.path -isnot [string] -or $Entry.path -cnotmatch $pattern) { throw 'Invalid mutation target' }
    return Get-MutationLocalPath $Root $Entry.path
}
function Get-MutationHash([byte[]]$Bytes) {
    $sha=[Security.Cryptography.SHA256]::Create()
    try {return ([BitConverter]::ToString($sha.ComputeHash($Bytes))).Replace('-','').ToLowerInvariant()} finally {$sha.Dispose()}
}
function Get-MutationBytes([byte[]]$Original, $Entry) {
    if ($Entry.RequiresSourceHash -and (Get-MutationHash $Original) -cne $Entry.sourceSha256.ToLowerInvariant()) {throw 'Mutation source hash changed; no source overwritten'}
    $encoding=[Text.UTF8Encoding]::new($false,$true)
    $text=$encoding.GetString($Original)
    if ([regex]::Matches($text,[regex]::Escape($Entry.from)).Count -ne 1) {throw 'Mutation anchor changed or ambiguous; no source overwritten'}
    return ,$encoding.GetBytes($text.Replace($Entry.from,$Entry.to))
}
function Get-FeatureMutationEntries([string]$ProjectRoot, [string]$ToolDirectory, [string]$Phase2ManifestPath, [string]$Phase3ManifestPath) {
    $rows=[Collections.Generic.List[object]]::new()
    $ids=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $documents=@(
        @{Path=(Join-Path $ToolDirectory 'Phase02Verification.json');Pinned=$false},
        @{Path=(Join-Path $ToolDirectory 'Phase03Verification.json');Pinned=$false},
        @{Path=$(if ($Phase2ManifestPath) {Get-MutationLocalPath $ProjectRoot $Phase2ManifestPath} else {Join-Path $ToolDirectory 'Roadmap02Phase02Mutations.json'});Pinned=$true;Phase=2},
        @{Path=$(if ($Phase3ManifestPath) {Get-MutationLocalPath $ProjectRoot $Phase3ManifestPath} else {Join-Path $ToolDirectory 'Roadmap02Phase03Mutations.json'});Pinned=$true;Phase=3}
    )
    foreach ($document in $documents) {
        $model=Read-ConfigurationJson ([IO.File]::ReadAllText($document.Path,[Text.UTF8Encoding]::new($false,$true)))
        if ($model.schemaVersion -isnot [int] -or $model.schemaVersion -ne 1 -or $model.mutations -isnot [array]) {throw 'Unsupported mutation manifest'}
        if ($document.Pinned -and ($model.roadmap -isnot [int] -or $model.roadmap -ne 2 -or $model.phase -isnot [int] -or $model.phase -ne $document.Phase -or
            @($model.PSObject.Properties.Name | Where-Object {$_ -notin @('schemaVersion','roadmap','phase','mutations')}).Count)) {throw ('Invalid Roadmap 2 Phase '+$document.Phase+' mutation manifest')}
        foreach ($entry in $model.mutations) {
            if ($entry -isnot [pscustomobject]) {throw 'Invalid mutation entry'}
            foreach ($field in @('id','path','from','to','test','expected')) {
                if ($entry.$field -isnot [string] -or [string]::IsNullOrWhiteSpace($entry.$field)) {throw 'Missing mutation entry field'}
            }
            if ($entry.id -cnotmatch '\A[A-Za-z][A-Za-z0-9]*\z' -or $entry.id -ceq 'None' -or !$ids.Add($entry.id) -or $entry.from -ceq $entry.to) {throw 'Duplicate or ineffective mutation'}
            if ($entry.test -cnotmatch '\AMorakMorak\.Tests\.EditMode\.[A-Za-z0-9_]+\.[A-Za-z0-9_]+\z') {throw 'Invalid mutation test name'}
            if ($document.Pinned) {
                if ($entry.id -cnotmatch ('\AP'+$document.Phase+'[A-Za-z0-9]+\z') -or $entry.sourceSha256 -isnot [string] -or $entry.sourceSha256 -cnotmatch '\A[0-9a-fA-F]{64}\z' -or
                    @($entry.PSObject.Properties.Name | Where-Object {$_ -notin @('id','path','sourceSha256','from','to','test','expected','caseSelector')}).Count) {throw 'Invalid pinned mutation entry'}
                if ($entry.PSObject.Properties.Name -contains 'caseSelector' -and $entry.caseSelector -isnot [string]) {throw 'Invalid mutation case selector'}
            }
            $entry | Add-Member -NotePropertyName RequiresSourceHash -NotePropertyValue ([bool]$document.Pinned)
            $entry | Add-Member -NotePropertyName ManifestPhase -NotePropertyValue ([int]$document.Phase)
            $null=Get-MutationTarget $ProjectRoot $entry
            $rows.Add($entry)
        }
    }
    return $rows.ToArray()
}
