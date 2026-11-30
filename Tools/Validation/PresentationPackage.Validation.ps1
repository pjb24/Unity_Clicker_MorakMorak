# Host provenance/discovery only. Runtime semantic checks live in Core/Application.
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
function Get-PresentationPath([string]$Root, [string]$Relative) {
    if ($Relative -cnotmatch '\A[A-Za-z0-9_./-]{1,240}\z' -or @($Relative.Split('/') | Where-Object {$_ -in @('','..','.') -or $_.EndsWith('.')}).Count) {throw ('InvalidPresentationPath: '+$Relative)}
    $prefix=[IO.Path]::GetFullPath($Root).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    $path=[IO.Path]::GetFullPath((Join-Path $Root $Relative))
    if (!$path.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) {throw 'PresentationRootEscape'}
    $ancestor=$path
    while ($ancestor) {
        if ((Test-Path -LiteralPath $ancestor) -and ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw ('PresentationLinkPathRejected: '+$Relative)}
        $ancestor=[IO.Path]::GetDirectoryName($ancestor)
    }
    return $path
}
function Read-PresentationBytes([string]$Root,[string]$Relative,[int]$Maximum=16777216) {
    $path=Get-PresentationPath $Root $Relative
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {throw ('PresentationFileMissing: '+$Relative)}
    $stream=[IO.FileStream]::new($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
    try {
        if ($stream.Length -gt $Maximum) {throw ('PresentationPayloadBudgetExceeded: '+$Relative)}
        $bytes=[byte[]]::new([int]$stream.Length); $offset=0
        while ($offset -lt $bytes.Length) {
            $count=$stream.Read($bytes,$offset,$bytes.Length-$offset)
            if (!$count) {throw 'PresentationReadFailed'}
            $offset+=$count
        }
        if ($stream.ReadByte() -ne -1) {throw 'PresentationPayloadBudgetExceeded'}
        return ,$bytes
    } finally {$stream.Dispose()}
}
function Get-PresentationHash([byte[]]$Bytes) {
    $algorithm=[Security.Cryptography.SHA256]::Create()
    try {return [BitConverter]::ToString($algorithm.ComputeHash($Bytes)).Replace('-','')} finally {$algorithm.Dispose()}
}
function Read-PresentationJson([byte[]]$Bytes) {
    $text=([Text.UTF8Encoding]::new($false,$true)).GetString($Bytes)
    if ($text.Length -and $text[0] -eq [char]0xfeff) {$text=$text.Substring(1)}
    $value=Read-ConfigurationJson $text
    if ($value -isnot [pscustomobject]) {throw 'InvalidPresentationJsonRoot'}
    return $value
}
function Assert-PresentationDocument([string]$Root,[string]$Kind,[byte[]]$Bytes,$Profile=$null) {
    $value=Read-PresentationJson $Bytes
    if ($Kind -ceq 'configuration') {
        if ($null -eq $Profile) {$Profile=Read-PresentationJson (Read-PresentationBytes $Root 'AI/00_Project/IDENTIFIER_POLICY.json')}
        $null=Assert-FeatureConfiguration $value $Profile
    }
    if ($Kind -in @('theme','selection')) {
        $maximum=if($Kind -ceq 'theme'){65536}else{4096}
        $maxDepth=if($Kind -ceq 'theme'){8}else{4}
        $text=([Text.UTF8Encoding]::new($false,$true)).GetString($Bytes)
        if ($Bytes.Length -gt $maximum*4 -or $text.Length -gt $maximum) {throw 'PresentationJsonBudgetExceeded'}
        function Assert-PresentationDepth($item,[int]$depth) {
            if ($item -is [pscustomobject] -or $item -is [array]) {
                if ($depth -gt $maxDepth) {throw 'PresentationJsonBudgetExceeded'}
                $children=if($item -is [pscustomobject]){@($item.PSObject.Properties | ForEach-Object Value)}else{@($item)}
                foreach ($child in $children) {Assert-PresentationDepth $child ($depth+1)}
            }
        }
        Assert-PresentationDepth $value 1
        if ($null -eq $Profile) {$Profile=Read-PresentationJson (Read-PresentationBytes $Root 'AI/00_Project/IDENTIFIER_POLICY.json')}
        if ($Kind -ceq 'selection') {
            $fields=if($value.mode -ceq 'Explicit'){@('selectionSchema','mode','themeId')}else{@('selectionSchema','mode')}
            Assert-ConfigurationFields $value 'selection' $fields
            Assert-ConfigurationVersion $value.selectionSchema 'selection.selectionSchema'
            if ($value.selectionSchema -ne 1 -or $value.mode -cnotin @('Configured','Off','Explicit')) {throw 'InvalidThemeSelection'}
            if ($value.mode -ceq 'Explicit' -and $profile.themeIds -cnotcontains $value.themeId) {throw 'UnknownTheme'}
        } else {
            Assert-ConfigurationFields $value 'theme' @('themeSchema','themeId','themeRevision','roles')
            Assert-ConfigurationVersion $value.themeSchema 'theme.themeSchema'
            Assert-ConfigurationVersion $value.themeRevision 'theme.themeRevision'
            if ($value.themeSchema -ne 1 -or $profile.themeIds -cnotcontains $value.themeId -or $value.roles -isnot [array] -or $value.roles.Count -gt 7) {throw 'InvalidThemeDefinition'}
            $kinds=@{title='text';'action-label'='text';background='color';foreground='color';accent='color';'action-icon'='sprite';'action-sound'='audio'}
            $keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            $assets=@{}
            foreach ($role in $value.roles) {
                Assert-ConfigurationFields $role 'theme.roles' @('key','kind','value')
                if (!$keys.Add($role.key) -or @($kinds.Keys) -cnotcontains $role.key -or $role.kind -cne $kinds[$role.key] -or $role.value -isnot [string] -or [string]::IsNullOrWhiteSpace($role.value)) {throw 'InvalidThemeRole'}
                if ($role.kind -ceq 'text' -and ($role.value.Length -gt 256 -or $role.value.IndexOfAny([char[]]@(0,13,11,12,133,8232,8233)) -ge 0)) {throw 'InvalidThemeText'}
                if ($role.kind -ceq 'color' -and $role.value -cnotmatch '\A#[0-9A-F]{6}FF\z') {throw 'InvalidThemeColor'}
                if ($role.kind -in @('sprite','audio')) {
                    if ($role.value.Length -gt 64 -or $role.value -cnotmatch '\A[a-z]+(?:-[a-z]+)*\z') {throw 'InvalidThemeAssetKey'}
                    if ($assets.ContainsKey($role.value) -and $assets[$role.value] -cne $role.kind) {throw 'ConflictingThemeAssetReference'}
                    $assets[$role.value]=$role.kind
                }
            }
            foreach ($required in @('title','action-label','background','foreground','accent')) {if (!$keys.Contains($required)) {throw 'MissingThemeRole'}}
        }
    }
    return $value
}
function Get-PresentationInputs([string]$Root) {
    $inputs=[Collections.Generic.List[object]]::new()
    $inputs.Add([pscustomobject]@{kind='identifier-profile';key='identifiers';sourcePath='AI/00_Project/IDENTIFIER_POLICY.json';payloadPath='profile.json'})
    $inputs.Add([pscustomobject]@{kind='feature-graph';key='dependencies';sourcePath='Assets/MorakMorak/Configuration/FeatureDependencies.json';payloadPath='graph.json'})
    $authoring=Join-Path $Root 'Assets/MorakMorak/Authoring'
    if (Test-Path -LiteralPath $authoring) {
        foreach ($file in Get-ChildItem -LiteralPath $authoring -Recurse -File | Sort-Object FullName) {
            if ($file.Extension -ceq '.meta') {continue}
            $relative=$file.FullName.Substring($Root.TrimEnd('\','/').Length+1).Replace('\','/')
            $local=$file.FullName.Substring($authoring.Length+1).Replace('\','/')
            $kind=$null; $key=$null; $payload=$null
            switch -Regex -CaseSensitive ($local) {
                '\ADemoConfigurations/(game-[0-9]{4})\.json\z' {$kind='configuration';$key=$Matches[1];$payload='configurations/'+$key+'.json';break}
                '\AThemes/(theme-[0-9]{4})\.json\z' {$kind='theme';$key=$Matches[1];$payload='themes/'+$key+'.json';break}
                '\ASelections/([a-z]+(?:-[a-z]+)*)\.json\z' {$kind='selection';$key=$Matches[1];$payload='selections/'+$key+'.json';break}
                '\AThemeAssets/(theme-[0-9]{4})\.asset\z' {$kind='theme-assets';$key=$Matches[1];$payload='assets/'+$key+'.asset.bytes';break}
                '\AThemeAssets/(theme-[0-9]{4})/([a-z]+(?:-[a-z]+)*)\.(png|wav)\z' {$kind='theme-assets';$key=$Matches[1]+'/'+$Matches[2];$payload='assets/'+$key+'.'+$Matches[3]+'.bytes';break}
            }
            if (!$kind) {throw ('UnclassifiedPresentationInput: '+$relative)}
            $null=Get-PresentationPath $Root $relative
            $inputs.Add([pscustomobject]@{kind=$kind;key=$key;sourcePath=$relative;payloadPath=$payload})
        }
    }
    $ordered=[Collections.Generic.SortedDictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($inputRow in $inputs) {
        $identity=$inputRow.kind+':'+$inputRow.key
        if ($ordered.ContainsKey($identity)) {throw 'DuplicatePresentationSource'}
        $ordered.Add($identity,$inputRow)
    }
    if (@($inputs | Where-Object kind -ceq 'configuration').Count -lt 1 -or $inputs.Count -gt 4096) {throw 'IncompletePresentationSourceSet'}
    return @($ordered.Values)
}
function Test-PresentationArtifact([string]$Root,[string]$PackageRelative,[bool]$CompareSources=$true) {
    $packageRoot=Get-PresentationPath $Root $PackageRelative
    $manifestBytes=Read-PresentationBytes $packageRoot 'manifest.json' 1048576
    $manifestText=([Text.UTF8Encoding]::new($false,$true)).GetString($manifestBytes)
    if ($manifestText.Length -and $manifestText[0] -eq [char]0xfeff) {$manifestText=$manifestText.Substring(1)}
    if ($manifestText.Length -gt 262144) {throw 'PresentationJsonBudgetExceeded'}
    $manifest=Read-PresentationJson $manifestBytes
    $fields=@($manifest.PSObject.Properties.Name | Sort-Object)
    if (($fields -join ',') -cne 'entries,packageSchema,scope' -or $manifest.packageSchema -isnot [int] -or $manifest.packageSchema -ne 1 -or $manifest.scope -cne 'editor-demo' -or $manifest.entries -isnot [array] -or $manifest.entries.Count -gt 4096) {throw 'InvalidPresentationManifest'}
    $expected=@(Get-PresentationInputs $Root)
    $profileEntry=@($manifest.entries | Where-Object kind -ceq 'identifier-profile')
    if ($profileEntry.Count -ne 1) {throw 'IncompletePresentationPackage'}
    $packageProfile=Read-PresentationJson (Read-PresentationBytes $packageRoot $profileEntry[0].payloadPath)
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $documents=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    $paths=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $null=$paths.Add('manifest.json')
    $total=0
    foreach ($entry in $manifest.entries) {
        if ((@($entry.PSObject.Properties.Name | Sort-Object) -join ',') -cne 'key,kind,payloadPath,payloadSha256,sourcePath,sourceSha256') {throw 'InvalidPresentationEntry'}
        if (!$seen.Add($entry.kind+':'+$entry.key) -or !$paths.Add($entry.payloadPath) -or $entry.payloadPath -ceq 'manifest.json') {throw 'DuplicatePresentationEntry'}
        if ($entry.kind -cnotin @('identifier-profile','feature-graph','configuration','theme','selection','theme-assets')) {throw 'UnknownPresentationEntryKind'}
        if ($entry.sourceSha256 -cnotmatch '\A[0-9A-F]{64}\z' -or $entry.payloadSha256 -cne $entry.sourceSha256) {throw 'PresentationSourceHashMismatch'}
        $bytes=Read-PresentationBytes $packageRoot $entry.payloadPath
        $total+=$bytes.Length
        if ($total -gt 67108864) {throw 'PresentationPayloadBudgetExceeded'}
        if ((Get-PresentationHash $bytes) -cne $entry.payloadSha256) {throw ('PresentationPayloadHashMismatch: '+$entry.payloadPath)}
        if ($entry.kind -cne 'theme-assets') {
            try {$document=Assert-PresentationDocument $Root $entry.kind $bytes $packageProfile}
            catch {
                $diagnostic=[InvalidOperationException]::new($_.Exception.Message)
                $diagnostic.Data['Path']=$PackageRelative+'/'+$entry.payloadPath
                $diagnostic.Data['SourcePath']=$entry.sourcePath
                $diagnostic.Data['Field']=$_.Exception.Data['Field']
                throw $diagnostic
            }
            if (($entry.kind -ceq 'theme' -and $document.themeId -cne $entry.key) -or ($entry.kind -ceq 'configuration' -and $document.gameId -cne $entry.key)) {throw 'PresentationEntryIdentityMismatch'}
            $documents.Add($entry.kind+':'+$entry.key,$document)
        }
        $match=@($expected | Where-Object {$_.kind -ceq $entry.kind -and $_.key -ceq $entry.key})
        if ($CompareSources) {
            if ($match.Count -ne 1 -or $match[0].sourcePath -cne $entry.sourcePath -or $match[0].payloadPath -cne $entry.payloadPath) {throw 'PresentationSourceClassificationMismatch'}
            if ((Get-PresentationHash (Read-PresentationBytes $Root $entry.sourcePath)) -cne $entry.sourceSha256) {throw ('PresentationStaleSource: '+$entry.sourcePath)}
        }
    }
    foreach ($entry in $manifest.entries) {
        if ($entry.kind -ceq 'selection') {
            $selection=$documents[$entry.kind+':'+$entry.key]
            if ($selection.mode -ceq 'Explicit' -and !$seen.Contains('theme:'+$selection.themeId)) {throw 'MissingExplicitTheme'}
        }
        if ($entry.kind -ceq 'theme') {
            $theme=$documents[$entry.kind+':'+$entry.key]
            foreach ($role in $theme.roles | Where-Object {$_.kind -cin @('sprite','audio')}) {
                if (!$seen.Contains('theme-assets:'+$theme.themeId) -or !$seen.Contains('theme-assets:'+$theme.themeId+'/'+$role.value)) {throw 'MissingThemeAssetProvenance'}
                $asset=@($manifest.entries | Where-Object {$_.kind -ceq 'theme-assets' -and $_.key -ceq ($theme.themeId+'/'+$role.value)})[0]
                $extension=[IO.Path]::GetExtension($asset.sourcePath)
                if (($role.kind -ceq 'sprite' -and $extension -cne '.png') -or ($role.kind -ceq 'audio' -and $extension -cne '.wav')) {throw ('ThemeAssetProvenanceTypeMismatch: '+$entry.payloadPath+':'+$role.key)}
            }
        }
        if ($entry.kind -ceq 'theme-assets' -and !$seen.Contains('theme:'+($entry.key.Split('/')[0]))) {throw 'UnknownThemeAssetOwner'}
    }
    if ($CompareSources -and $seen.Count -ne $expected.Count) {throw 'PresentationSourceSetMismatch'}
    if (@($manifest.entries | Where-Object kind -ceq 'identifier-profile').Count -ne 1 -or @($manifest.entries | Where-Object kind -ceq 'feature-graph').Count -ne 1 -or @($manifest.entries | Where-Object kind -ceq 'configuration').Count -lt 1) {throw 'IncompletePresentationPackage'}
    foreach ($file in Get-ChildItem -LiteralPath $packageRoot -Recurse -File) {
        if ($file.Extension -ceq '.meta') {continue}
        $local=$file.FullName.Substring($packageRoot.Length+1).Replace('\','/')
        if (!$paths.Contains($local)) {throw ('UnlistedPresentationPayload: '+$local)}
    }
    return [pscustomobject]@{Package=$PackageRelative;Scope=$manifest.scope;Entries=$manifest.entries.Count;ComparedSources=$CompareSources;Bytes=$total}
}
