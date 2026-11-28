# Host-only schema checks. No runtime evaluation, Unity objects or file writes.
function Stop-Configuration([string]$Code, [string]$Field, [string]$Target = '') {
    $failure = [InvalidOperationException]::new($Code)
    $failure.Data['Code']=$Code; $failure.Data['Field']=$Field; $failure.Data['TargetId']=$Target
    throw $failure
}
function Read-ConfigurationJson([string]$Text) {
    if ($Text.Length -gt 1048576) { Stop-Configuration 'ConfigurationJsonBudgetExceeded' 'text' }
    # Validate syntax and duplicate object keys before ConvertFrom-Json can collapse them.
    $reader = @{Text=$Text; Position=0}
    function Skip-JsonSpace { while ($reader.Position -lt $reader.Text.Length -and " `t`r`n".Contains([string]$reader.Text[$reader.Position])) { $reader.Position++ } }
    function Read-JsonString {
        $match=[regex]::Match($reader.Text.Substring($reader.Position),'\A"(?:[^"\\\x00-\x1f]|\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4}))*"')
        if (!$match.Success) { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
        $reader.Position += $match.Length
        return (('['+$match.Value+']' | ConvertFrom-Json)[0])
    }
    function Read-JsonValue([int]$Depth) {
        Skip-JsonSpace
        if ($Depth -gt 64) { Stop-Configuration 'ConfigurationJsonDepthExceeded' 'text' }
        if ($reader.Position -ge $reader.Text.Length) { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
        $symbol=$reader.Text[$reader.Position]
        if ($symbol -eq '"') { $null=Read-JsonString; return }
        if ($symbol -eq '{' -or $symbol -eq '[') {
            $object=$symbol -eq '{'; $end=if($object){'}'}else{']'}; $reader.Position++; Skip-JsonSpace
            $keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            if ($reader.Position -lt $reader.Text.Length -and $reader.Text[$reader.Position] -eq $end) { $reader.Position++; return }
            while ($true) {
                if ($object) {
                    $key=Read-JsonString
                    if (!$keys.Add($key)) { Stop-Configuration 'DuplicateJsonProperty' ('text['+$reader.Position+']') $key }
                    Skip-JsonSpace
                    if ($reader.Position -ge $reader.Text.Length -or $reader.Text[$reader.Position] -ne ':') { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
                    $reader.Position++
                }
                Read-JsonValue ($Depth+1); Skip-JsonSpace
                if ($reader.Position -ge $reader.Text.Length) { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
                $next=$reader.Text[$reader.Position]; $reader.Position++
                if ($next -eq $end) { return }
                if ($next -ne ',') { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
                Skip-JsonSpace
            }
        }
        $token=[regex]::Match($reader.Text.Substring($reader.Position),'\A(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)')
        if (!$token.Success) { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
        $reader.Position+=$token.Length
    }
    Read-JsonValue 0; Skip-JsonSpace
    if ($reader.Position -ne $Text.Length) { Stop-Configuration 'InvalidJson' ('text['+$reader.Position+']') }
    try { return ,($Text | ConvertFrom-Json) } catch { Stop-Configuration 'InvalidJson' 'text' }
}
function Read-ConfigurationFile([string]$Path) {
    if (([IO.FileInfo]::new($Path)).Length -gt 4194304) { Stop-Configuration 'ConfigurationJsonBudgetExceeded' 'text' }
    try { $text=([Text.UTF8Encoding]::new($false,$true)).GetString([IO.File]::ReadAllBytes($Path)) }
    catch [Text.DecoderFallbackException] { Stop-Configuration 'InvalidConfigurationEncoding' 'text' }
    if ($text.Length -gt 0 -and $text[0] -eq [char]0xfeff) {$text=$text.Substring(1)}
    $value=Read-ConfigurationJson $text
    # These files require an object root. Check the token before PowerShell can
    # unwrap a one-element JSON array into its sole object during pipeline return.
    if (!$text.TrimStart().StartsWith('{',[StringComparison]::Ordinal)) {Stop-Configuration 'InvalidShape' 'definition'}
    return $value
}
function Assert-ConfigurationFields($Value, [string]$Field, [string[]]$Fields) {
    if ($Value -isnot [pscustomobject]) { Stop-Configuration 'InvalidShape' $Field }
    foreach ($name in $Fields) { if ($Value.PSObject.Properties.Name -cnotcontains $name) { Stop-Configuration 'MissingField' ($Field+'.'+$name) } }
    foreach ($name in $Value.PSObject.Properties.Name) { if ($Fields -cnotcontains $name) { Stop-Configuration 'UnknownConfigurationField' ($Field+'.'+$name) } }
}
function Assert-ConfigurationVersion($Value, [string]$Field) {
    if (($Value -isnot [int] -and $Value -isnot [long]) -or $Value -lt 1 -or $Value -gt [int]::MaxValue) { Stop-Configuration 'InvalidVersion' $Field }
}
function Assert-ConfigurationId($Value, [string]$Kind, [string]$Field, $Profile) {
    if ($Value -isnot [string] -or $Value.Length -gt $Profile.identifierMaxLength -or $Value -cnotmatch $Profile.identifierPattern -or $Matches['number'] -ceq '0000') { Stop-Configuration 'InvalidIdentifier' $Field $Value }
    $category=@($Profile.categories | Where-Object {$_.prefix -ceq $Matches['prefix'] -and $_.identifierKind -ceq $Kind})
    if ($category.Count -ne 1) { Stop-Configuration 'InvalidIdentifier' $Field $Value }
    return $category[0]
}
function Assert-FeatureConfiguration($Definition, $Profile) {
    Assert-ConfigurationFields $Definition 'definition' @('definitionSchema','gameId','contentRevision','themeId','featureFlags','contents')
    Assert-ConfigurationVersion $Definition.definitionSchema 'definition.definitionSchema'
    if ($Definition.definitionSchema -ne $Profile.definitionSchema) { Stop-Configuration 'UnsupportedDefinitionSchema' 'definition.definitionSchema' }
    Assert-ConfigurationVersion $Definition.contentRevision 'definition.contentRevision'
    $null=Assert-ConfigurationId $Definition.gameId 'game' 'definition.gameId' $Profile
    $null=Assert-ConfigurationId $Definition.themeId 'theme' 'definition.themeId' $Profile
    if ($Profile.themeIds -cnotcontains $Definition.themeId) { Stop-Configuration 'UnknownTheme' 'definition.themeId' $Definition.themeId }
    foreach ($field in @('featureFlags','contents')) { if ($Definition.$field -isnot [array]) { Stop-Configuration 'InvalidShape' ('definition.'+$field) } }
    if ($Definition.featureFlags.Count -gt 256) { Stop-Configuration 'FeatureEvaluationBudgetExceeded' 'definition.featureFlags' }
    $flags=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    for ($index=0; $index -lt $Definition.featureFlags.Count; $index++) {
        $flag=$Definition.featureFlags[$index]; $field='definition.featureFlags['+$index+']'
        Assert-ConfigurationFields $flag $field @('id','requested')
        if ($Profile.featureRegistry.id -cnotcontains $flag.id) { Stop-Configuration 'UnknownFeature' ($field+'.id') $flag.id }
        if (!$flags.Add($flag.id)) { Stop-Configuration 'DuplicateFeature' ($field+'.id') $flag.id }
        if ($flag.requested -isnot [bool]) { Stop-Configuration 'InvalidShape' ($field+'.requested') $flag.id }
        $entry=@($Profile.featureRegistry | Where-Object {$_.id -ceq $flag.id})[0]
        if (@('FeatureConfiguration','Conditions') -ccontains $entry.documentName -and !$flag.requested) { Stop-Configuration 'RequiredFoundationDisabled' ($field+'.requested') $flag.id }
    }
    $contents=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    for ($index=0; $index -lt $Definition.contents.Count; $index++) {
        $content=$Definition.contents[$index]; $field='definition.contents['+$index+']'
        Assert-ConfigurationFields $content $field @('id','references')
        $kind=Assert-ConfigurationId $content.id 'content' ($field+'.id') $Profile
        if ($contents.ContainsKey($content.id)) { Stop-Configuration 'DuplicateContent' ($field+'.id') $content.id }
        $contents.Add($content.id,$kind.contentKind)
        if ($content.references -isnot [array]) { Stop-Configuration 'InvalidShape' ($field+'.references') }
    }
    for ($index=0; $index -lt $Definition.contents.Count; $index++) {
        $content=$Definition.contents[$index]; $pairs=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        for ($refIndex=0; $refIndex -lt $content.references.Count; $refIndex++) {
            $reference=$content.references[$refIndex]; $field='definition.contents['+$index+'].references['+$refIndex+']'
            Assert-ConfigurationFields $reference $field @('id','expectedKind')
            if (!$contents.ContainsKey($reference.id)) { Stop-Configuration 'UnknownContentReference' ($field+'.id') $reference.id }
            if ($Profile.contentKinds -cnotcontains $reference.expectedKind) { Stop-Configuration 'InvalidReferenceKind' ($field+'.expectedKind') $reference.id }
            if ($contents[$reference.id] -cne $reference.expectedKind) { Stop-Configuration 'ReferenceKindMismatch' ($field+'.expectedKind') $reference.id }
            if (!$pairs.Add($reference.id+'|'+$reference.expectedKind)) { Stop-Configuration 'DuplicateContentReference' $field $reference.id }
        }
    }
}
