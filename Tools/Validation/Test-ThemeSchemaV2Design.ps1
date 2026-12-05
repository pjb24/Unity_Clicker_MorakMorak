param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor'
)

# Design reference model, not the future production parser/asset inspector/exporter.
# Synthetic descriptor summaries are checked; no Unity, Scene, writes or NUnit execution.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$profile = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/THEME_SCHEMA_V2.json')) | ConvertFrom-Json
$fixtures = [IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Fixtures/ThemeSchemaV2Cases.json')) | ConvertFrom-Json
$errors = [Collections.Generic.List[string]]::new()
$results = [Collections.Generic.List[object]]::new()
function Require-Design([bool]$condition,[string]$code) { if (-not $condition) { throw $code } }
function Fields-Design($value,$fields,[string]$code) {
    Require-Design ($null -ne $value) $code
    $actual=@($value.PSObject.Properties.Name)
    Require-Design ($actual.Count -eq $fields.Count -and @($actual | Where-Object {$_ -cnotin $fields}).Count -eq 0) $code
}
function Set-DesignPatch($bundle,$patch) {
    $segments=$patch.path.Split('.'); $current=$bundle; $holder=$null; $holderKey=$null
    for ($index=0;$index -lt $segments.Length-1;$index++) {
        $holder=$current; $holderKey=$segments[$index]
        if ($current -is [array]) { $current=$current[[int]$segments[$index]] } else { $current=$current.($segments[$index]) }
    }
    $last=$segments[-1]
    if ($patch.remove -eq $true) {
        Require-Design ($current -is [array]) 'InvalidDesignPatch'
        $replacement=@(for ($index=0;$index -lt $current.Count;$index++) { if ($index -ne [int]$last) { $current[$index] } })
        if ($holder -is [array]) { $holder[[int]$holderKey]=$replacement } else { $holder.$holderKey=$replacement }
    } elseif ($current -is [array]) { $current[[int]$last]=$patch.value }
    elseif ($current.PSObject.Properties.Name -contains $last) { $current.$last=$patch.value }
    else { $current | Add-Member -NotePropertyName $last -NotePropertyValue $patch.value }
}
function Check-DesignReference($reference) {
    Fields-Design $reference $profile.referenceFields 'InvalidThemeAssetReference'
    $number=[long]0
    Require-Design ($reference.guid -cmatch '^[a-f0-9]{32}$' -and $reference.fileId -is [string] -and $reference.fileId -cmatch '^-?[1-9][0-9]*$' -and [long]::TryParse($reference.fileId,[ref]$number) -and $number -ne 0 -and $reference.sha256 -cmatch '^[A-F0-9]{64}$') 'InvalidThemeAssetReference'
}
function Check-DesignBundle($bundle) {
    $theme=$bundle.theme; $catalog=$bundle.catalog; $manifest=$bundle.manifest; $operation=$bundle.operation
    Require-Design (($theme.themeSchema -is [int] -or $theme.themeSchema -is [long]) -and $theme.themeSchema -ge 1 -and $theme.themeSchema -le [int]::MaxValue) 'InvalidVersion'
    Require-Design (($manifest.packageSchema -is [int] -or $manifest.packageSchema -is [long]) -and $manifest.packageSchema -ge 1 -and $manifest.packageSchema -le [int]::MaxValue) 'InvalidVersion'
    Require-Design ($theme.themeSchema -in @(1,2)) 'UnsupportedThemeSchema'
    Require-Design ($manifest.packageSchema -in @(1,2)) 'UnsupportedPresentationPackageSchema'
    if ($null -ne $catalog) { Require-Design ($catalog.catalogSchema -eq 2) 'UnsupportedThemeCatalogSchema' }
    Require-Design (-not ($manifest.packageSchema -eq 1 -and $theme.themeSchema -eq 2)) 'PresentationPackageVersionMismatch'
    Fields-Design $theme $profile.themeFields 'UnknownThemeField'
    Require-Design ($theme.themeId -cmatch '^theme-[0-9]{4}$' -and $theme.themeId -ne 'theme-0000') 'InvalidThemeIdentifier'
    Require-Design (($theme.themeRevision -is [int] -or $theme.themeRevision -is [long]) -and $theme.themeRevision -ge 1 -and $theme.themeRevision -le [int]::MaxValue) 'InvalidVersion'
    $maxRoles=if ($theme.themeSchema -eq 1) {$profile.limits.v1Roles} else {$profile.limits.v2Roles}
    Require-Design ($theme.roles.Count -le $maxRoles) 'ThemeRoleBudgetExceeded'
    $keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $assetKinds=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($role in $theme.roles) {
        Fields-Design $role $profile.roleFields 'InvalidThemeRole'
        $definition=@($profile.roles | Where-Object { $_.key -ceq $role.key -and $_.since -le $theme.themeSchema })
        Require-Design ($definition.Count -eq 1) 'UnknownThemeRole'
        Require-Design ($keys.Add($role.key)) 'DuplicateThemeRole'
        Require-Design ($definition[0].kind -ceq $role.kind) 'ThemeRoleKindMismatch'
        Require-Design ($role.value -is [string]) 'InvalidThemeRole'
        if ($role.kind -eq 'text') {
            Require-Design ($role.value.Length -le $profile.limits.textCharacters -and $role.value -notmatch '[\x00\x0D\x0B\x0C\u0085\u2028\u2029]') 'InvalidThemeText'
        } elseif ($role.kind -eq 'color') { Require-Design ($role.value -cmatch '^#[0-9A-F]{6}FF$') 'InvalidThemeColor' }
        else {
            Require-Design ($role.value.Length -le $profile.limits.keyCharacters -and $role.value -cmatch '^[a-z]+(-[a-z]+)*$') 'InvalidThemeAssetKey'
            if ($assetKinds.ContainsKey($role.value)) { Require-Design ($assetKinds[$role.value] -ceq $role.kind) 'ConflictingThemeAssetReference' }
            $assetKinds[$role.value]=$role.kind
        }
    }
    foreach ($required in $profile.roles | Where-Object required) { Require-Design ($keys.Contains($required.key)) 'MissingThemeRole' }
    if ($theme.themeSchema -eq 2 -and $null -ne $catalog) {
        Fields-Design $catalog $profile.catalogFields 'InvalidThemeCatalog'
        Require-Design ($catalog.themeId -ceq $theme.themeId) 'ThemeAssetOwnerMismatch'
        Require-Design ($catalog.themeRevision -eq $theme.themeRevision) 'ThemeAssetRevisionMismatch'
        Require-Design ($catalog.entries.Count -le $profile.limits.catalogEntries) 'ThemeCatalogBudgetExceeded'
        $entries=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
        $dependencies=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($entry in $catalog.entries) {
            Fields-Design $entry $profile.entryFields 'InvalidThemeCatalog'
            Require-Design (-not $entries.ContainsKey($entry.key)) 'DuplicateThemeAssetKey'
            Require-Design ($entry.key.Length -le $profile.limits.keyCharacters -and $entry.key -cmatch '^[a-z]+(-[a-z]+)*$') 'InvalidThemeAssetKey'
            Require-Design ($profile.types.PSObject.Properties.Name -ccontains $entry.kind) 'ThemeAssetTypeMismatch'
            Check-DesignReference $entry.reference
            Require-Design ($entry.reference.typeName -ceq $profile.types.($entry.kind)) 'ThemeAssetTypeMismatch'
            Require-Design ($entry.dependencies.Count -le $profile.limits.entryDependencies) 'ThemeDependencyBudgetExceeded'
            $styles=0
            foreach ($dependency in $entry.dependencies) {
                Check-DesignReference $dependency
                Require-Design ($dependency.typeName -cin $profile.dependencyTypes.($entry.kind)) 'UnsupportedThemeDependencyType'
                if ($dependency.typeName -eq 'UnityEngine.UIElements.StyleSheet') { $styles++ }
                $null=$dependencies.Add($dependency.guid+':'+$dependency.fileId)
            }
            Require-Design ($styles -le $profile.limits.styleSheetsPerTemplate -and $dependencies.Count -le $profile.limits.totalDependencies) 'ThemeDependencyBudgetExceeded'
            $entries.Add($entry.key,$entry)
        }
        foreach ($key in $assetKinds.Keys) {
            Require-Design ($entries.ContainsKey($key)) 'MissingThemeAsset'
            Require-Design ($entries[$key].kind -ceq $assetKinds[$key]) 'ThemeAssetTypeMismatch'
        }
        $effectKeys=@($catalog.entries | Where-Object kind -eq 'effect-prefab' | ForEach-Object key)
        Require-Design ($catalog.effectSettings.Count -eq $effectKeys.Count) 'MissingThemeEffectSettings'
        $effects=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal); $concurrent=0
        foreach ($effect in $catalog.effectSettings) {
            Fields-Design $effect $profile.effectFields 'InvalidThemeEffectSettings'
            Require-Design ($effect.key -cin $effectKeys -and $effects.Add($effect.key) -and $effect.space -cin $profile.spaces) 'InvalidThemeEffectSettings'
            Require-Design ($effect.durationMs -is [int] -and $effect.maxConcurrent -is [int] -and $effect.durationMs -ge $profile.limits.effectDurationMinMs -and $effect.durationMs -le $profile.limits.effectDurationMaxMs -and $effect.maxConcurrent -ge 1 -and $effect.maxConcurrent -le $profile.limits.effectConcurrentPerRole) 'ThemeEffectBudgetExceeded'
            $concurrent+=$effect.maxConcurrent
        }
        Require-Design ($concurrent -le $profile.limits.effectConcurrentPerView) 'ThemeEffectBudgetExceeded'
    } else { Require-Design ($assetKinds.Count -eq 0) 'MissingThemeAsset' }
    foreach ($element in $bundle.structure.uiElements) { Require-Design ($element -cin $profile.uiElements) 'UnsupportedThemeUiElement' }
    foreach ($component in $bundle.structure.components) { Require-Design ($component -cin $profile.prefabComponents) 'UnsupportedThemeComponent' }
    Require-Design (-not $bundle.structure.runtimeUiCreation) 'RuntimeThemeUiCreationForbidden'
    Require-Design (-not $bundle.structure.particleLoop -and -not $bundle.structure.particlePlayOnAwake -and -not $bundle.structure.particleSubEmitters -and $bundle.structure.particleStopAction -ceq 'None') 'UnsafeThemeParticleSettings'
    if ($manifest.packageSchema -eq 2) {
        foreach ($entry in $manifest.entries) {
            Fields-Design $entry $profile.manifestV2EntryFields 'InvalidPresentationPackageEntry'
            if ($entry.kind -eq 'theme') { Require-Design ($entry.documentSchema -eq $theme.themeSchema) 'PresentationDocumentVersionMismatch' }
            if ($entry.kind -eq 'theme-assets') { Require-Design ($null -ne $catalog -and $entry.documentSchema -eq $catalog.catalogSchema) 'PresentationDocumentVersionMismatch' }
        }
    }
    Require-Design (-not $operation.liveApply) 'LiveThemeApplyNotSupported'
    if ($operation.kind -eq 'Export') {
        Require-Design ($operation.explicit) 'ExplicitThemeExportRequired'
        Require-Design (-not $operation.cancelled) 'ThemeExportCancelled'
        Require-Design ($operation.targetSchema -eq 2) 'UnsupportedThemeSchema'
        Require-Design (-not $operation.targetExists) 'ThemeExportTargetExists'
        Require-Design ($theme.themeRevision -lt [int]::MaxValue) 'ThemeRevisionExhausted'
        return 2
    }
    return [int]$theme.themeSchema
}

Require-Design ($profile.status -eq 'design-only' -and -not $profile.runtimeUiCreationAllowed -and -not $profile.implicitV1UpgradeAllowed) 'InvalidDesignScope'
foreach ($case in $fixtures.cases) {
    $bundle=($fixtures.bases.($case.base) | ConvertTo-Json -Depth 40) | ConvertFrom-Json
    foreach ($patch in $case.patches) { Set-DesignPatch $bundle $patch }
    $before=$bundle | ConvertTo-Json -Depth 40 -Compress
    $diagnostic='None'; $outputSchema=0
    try { $outputSchema=Check-DesignBundle $bundle } catch { $diagnostic=$_.Exception.Message }
    $preserved=($before -ceq ($bundle | ConvertTo-Json -Depth 40 -Compress))
    $passed=$diagnostic -ceq $case.expected.diagnostic -and $outputSchema -eq $case.expected.outputSchema -and $preserved -and $case.expected.sourcePreserved -and $case.expected.currentPreserved
    if (-not $passed) { $errors.Add($case.name+': expected '+$case.expected.diagnostic+'/'+$case.expected.outputSchema+', actual '+$diagnostic+'/'+$outputSchema) }
    $results.Add([pscustomobject]@{Case=$case.name;Passed=$passed;Diagnostic=$diagnostic;OutputSchema=$outputSchema;DescriptorInputPreserved=$preserved})
}
foreach ($probe in $fixtures.budgetProbes) {
    $allowed=$probe.measured -le $profile.limits.($probe.limit)
    if ($allowed -ne $probe.expectedAllowed) { $errors.Add('Budget expectation mismatch: '+$probe.limit+'/'+$probe.measured) }
}
foreach ($matrix in $fixtures.compatibilityMatrix) {
    $diagnostic='None'
    if ($matrix.package -notin @(1,2)) { $diagnostic='UnsupportedPresentationPackageSchema' }
    elseif (@($matrix.themes | Where-Object {$_ -notin @(1,2)}).Count -gt 0) { $diagnostic='UnsupportedThemeSchema' }
    elseif (@($matrix.catalogs | Where-Object {$_ -notin @(1,2)}).Count -gt 0) { $diagnostic='UnsupportedThemeCatalogSchema' }
    elseif ($matrix.package -eq 1 -and 2 -in $matrix.themes) { $diagnostic='PresentationPackageVersionMismatch' }
    else {
        for ($index=0;$index -lt $matrix.themes.Count;$index++) {
            if ($matrix.themes[$index] -eq 2 -and $matrix.catalogs[$index] -ne 2) { $diagnostic='ThemeCatalogVersionMismatch' }
        }
    }
    if ($diagnostic -cne $matrix.expected) { $errors.Add('Version matrix mismatch: '+$matrix.name) }
}
# Metadata only: do not load Unity engine APIs or instantiate engine objects.
$cecilPath=Join-Path $UnityEditorPath 'Data/Tools/BuildPipeline/Compilation/ApiUpdater/Mono.Cecil.dll'
Add-Type -Path $cecilPath
$types=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($module in @('CoreModule','UIElementsModule','AudioModule','ParticleSystemModule')) {
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $UnityEditorPath ('Data/Managed/UnityEngine/UnityEngine.'+$module+'.dll')))
    try { foreach ($type in $assembly.MainModule.Types) { $null=$types.Add($type.FullName) } } finally { $assembly.Dispose() }
}
$requiredTypes=@($profile.types.PSObject.Properties.Value)+@($profile.uiElements)+@($profile.prefabComponents)+@('UnityEngine.UIElements.StyleSheet','UnityEngine.Texture2D','UnityEngine.Material','UnityEngine.Mesh')
foreach ($type in $requiredTypes | Select-Object -Unique) { if (-not $types.Contains($type)) { $errors.Add('Missing installed Unity metadata type: '+$type) } }
[pscustomobject]@{
    Status=$(if ($errors.Count -eq 0) {'DesignValidated'} else {'Failed'});DesignCases=$fixtures.cases.Count;BudgetProbes=$fixtures.budgetProbes.Count
    CompatibilityCases=$fixtures.compatibilityMatrix.Count;RawCodecFixturesDeferred=$fixtures.rawCodecFixtures.Count
    RawRoundTripFixturesDeferred=$fixtures.rawRoundTripFixtures.Count;UnityMetadataTypes=@($requiredTypes | Select-Object -Unique).Count
    Results=@($results.ToArray());Errors=@($errors.ToArray());NUnitExecuted=$false;RuntimeV2Implemented=$false
    Scope='Synthetic design-reference model and installed metadata only; no production parser/exporter, file save, Unity/Scene/build or NUnit execution.'
} | ConvertTo-Json -Depth 6
if ($errors.Count -gt 0) { exit 1 }
