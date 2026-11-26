param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..')
)

# Read-only project audit. Never launches Unity, Test Runner, adb, or a build.
# Scene files, scene templates, their metadata, and build scene lists are excluded.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errorsFound = [Collections.Generic.List[string]]::new()
$notes = [Collections.Generic.List[string]]::new()

function Read-JsonFile([string]$Path) {
    [IO.File]::ReadAllText($Path) | ConvertFrom-Json
}

function Get-MetaGuid([string]$Path) {
    $match = [regex]::Match([IO.File]::ReadAllText($Path), '(?m)^guid: ([a-fA-F0-9]{32})\s*$')
    if ($match.Success) { return $match.Groups[1].Value.ToLowerInvariant() }
    return $null
}

$manifest = Read-JsonFile (Join-Path $ProjectRoot 'Packages/manifest.json')
$packageLock = Read-JsonFile (Join-Path $ProjectRoot 'Packages/packages-lock.json')
$lockedPackages = @{}
foreach ($package in $packageLock.dependencies.PSObject.Properties) {
    $lockedPackages[$package.Name] = $package.Value
}
$directPackages = @($manifest.dependencies.PSObject.Properties)
foreach ($package in $directPackages) {
    if (-not $lockedPackages.ContainsKey($package.Name)) {
        $errorsFound.Add("Manifest package missing in lock: $($package.Name)")
    } elseif ($lockedPackages[$package.Name].version -ne $package.Value) {
        $errorsFound.Add("Manifest/lock version mismatch: $($package.Name)")
    }
}
foreach ($packageName in $lockedPackages.Keys) {
    foreach ($dependency in $lockedPackages[$packageName].dependencies.PSObject.Properties) {
        if (-not $lockedPackages.ContainsKey($dependency.Name)) {
            $errorsFound.Add("Lock dependency missing: $packageName -> $($dependency.Name)")
        }
    }
}
# Transitive dependency versions are resolver requirements, not exact locks.

$assetRoot = Join-Path $ProjectRoot 'Assets'
$assetFiles = @(Get-ChildItem -LiteralPath $assetRoot -Recurse -File)
$scenePattern = '\.(unity|scenetemplate)(\.meta)?$|^(EditorBuildSettings|BuildProfiles|SceneTemplateSettings|EditorSceneManagerSettings)\.'
$metas = @($assetFiles | Where-Object { $_.Extension -eq '.meta' -and $_.Name -notmatch $scenePattern })
$localGuids = @{}
foreach ($meta in $metas) {
    $guid = Get-MetaGuid $meta.FullName
    if (-not $guid) { $errorsFound.Add("Missing/invalid GUID: $($meta.FullName)"); continue }
    if ($localGuids.ContainsKey($guid)) { $errorsFound.Add("Duplicate local GUID: $guid in $($meta.FullName), first seen in $($localGuids[$guid])") }
    $localGuids[$guid] = $meta.FullName
    $assetPath = $meta.FullName.Substring(0, $meta.FullName.Length - 5)
    if (-not (Test-Path -LiteralPath $assetPath)) { $errorsFound.Add("Orphan meta: $($meta.FullName)") }
}
$nonSceneAssets = @($assetFiles | Where-Object { $_.Extension -ne '.meta' -and $_.Name -notmatch $scenePattern })
foreach ($asset in $nonSceneAssets) {
    if (-not (Test-Path -LiteralPath ($asset.FullName + '.meta'))) { $errorsFound.Add("Missing meta: $($asset.FullName)") }
}

$packageGuids = @{}
$matchedCachePackages = @{}
$cacheRoot = Join-Path $ProjectRoot 'Library/PackageCache'
if (Test-Path -LiteralPath $cacheRoot) {
    foreach ($directory in Get-ChildItem -LiteralPath $cacheRoot -Directory) {
        $packageJson = Join-Path $directory.FullName 'package.json'
        if (-not (Test-Path -LiteralPath $packageJson)) { continue }
        $cachedPackage = Read-JsonFile $packageJson
        if (-not $lockedPackages.ContainsKey($cachedPackage.name)) { continue }
        if ($cachedPackage.version -ne $lockedPackages[$cachedPackage.name].version) { continue }
        $matchedCachePackages[$cachedPackage.name] = $cachedPackage.version
        foreach ($meta in Get-ChildItem -LiteralPath $directory.FullName -Recurse -File -Filter '*.meta') {
            if ($meta.Name -match $scenePattern) { continue }
            $guid = Get-MetaGuid $meta.FullName
            if ($guid) { $packageGuids[$guid] = $meta.FullName }
        }
    }
} else {
    $notes.Add('Package cache unavailable; package GUID references cannot be fully resolved.')
}

$serializedExtensions = @('.asset','.prefab','.mat','.controller','.overridecontroller','.anim','.playable','.rendertexture')
$referenceSources = @($nonSceneAssets | Where-Object { $_.Extension.ToLowerInvariant() -in $serializedExtensions })
$referenceSources += @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'ProjectSettings') -File -Filter '*.asset' |
    Where-Object { $_.Name -notmatch $scenePattern })
$referenceCounts = @{ Local = 0; Package = 0; Builtin = 0; Unresolved = 0 }
foreach ($source in $referenceSources) {
    $sourceText = [IO.File]::ReadAllText($source.FullName)
    foreach ($reference in [regex]::Matches($sourceText, 'guid:\s*([a-fA-F0-9]{32})')) {
        $guid = $reference.Groups[1].Value.ToLowerInvariant()
        if ($guid -match '^0{32}$|^0{16}[def]0{15}$') { $referenceCounts.Builtin++ }
        elseif ($localGuids.ContainsKey($guid)) { $referenceCounts.Local++ }
        elseif ($packageGuids.ContainsKey($guid)) { $referenceCounts.Package++ }
        else {
            $referenceCounts.Unresolved++
            $errorsFound.Add("Unresolved GUID in $($source.FullName): $guid")
        }
    }
}

$inputPath = Join-Path $assetRoot 'InputSystem_Actions.inputactions'
$inputSummary = @()
if (Test-Path -LiteralPath $inputPath) {
    $inputAsset = Read-JsonFile $inputPath
    $allIds = @{}
    foreach ($map in $inputAsset.maps) {
        $actionNames = @($map.actions | ForEach-Object name)
        $actionIds = @($map.actions | ForEach-Object id)
        foreach ($binding in $map.bindings) {
            if ($binding.action -notin $actionNames -and $binding.action.Trim('{}') -notin $actionIds) {
                $errorsFound.Add("Unknown input action: $($map.name)/$($binding.action)")
            }
        }
        foreach ($item in @($map) + @($map.actions) + @($map.bindings)) {
            $parsedId = [Guid]::Empty
            if (-not [Guid]::TryParse($item.id, [ref]$parsedId)) { $errorsFound.Add("Invalid input ID in map $($map.name)") }
            elseif ($allIds.ContainsKey($parsedId)) { $errorsFound.Add("Duplicate input ID: $parsedId") }
            else { $allIds[$parsedId] = $true }
        }
        if (@($actionNames | Group-Object | Where-Object Count -gt 1).Count -gt 0) {
            $errorsFound.Add("Duplicate action name in map $($map.name)")
        }
        $inputSummary += [PSCustomObject]@{ Map = $map.name; Actions = $actionNames; Bindings = $map.bindings.Count }
    }
} else { $notes.Add('Default input action asset not found.') }

$notes.Add('No scene content, scene metadata, scene template, or build scene list was inspected.')
$notes.Add('GUID resolution proves identifier existence, not fileID/type compatibility or runtime rendering.')
$notes.Add('Build, compilation, Test Runner, SDK executables, and device discovery were not executed.')
[PSCustomObject]@{
    DirectPackages = $directPackages.Count
    LockedPackages = $lockedPackages.Count
    MatchedCachePackages = $matchedCachePackages.Count
    AssetInventory = @($assetFiles | Where-Object Extension -ne '.meta' | Group-Object Extension | ForEach-Object {
        [PSCustomObject]@{ Extension = $_.Name; Count = $_.Count }
    })
    ProjectScripts = @($assetFiles | Where-Object Extension -eq '.cs').Count
    ProjectAssemblies = @($assetFiles | Where-Object Extension -eq '.asmdef').Count
    ProjectPrefabs = @($assetFiles | Where-Object Extension -eq '.prefab').Count
    NonSceneMetaCount = $metas.Count
    ReferenceSourceCount = $referenceSources.Count
    References = $referenceCounts
    InputMaps = $inputSummary
    Errors = @($errorsFound.ToArray())
    Limitations = @($notes.ToArray())
} | ConvertTo-Json -Depth 8
if ($errorsFound.Count -gt 0) { exit 1 }
