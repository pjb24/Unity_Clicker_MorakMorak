param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'))

# Binary/metadata/source mapping only. No Scene access, Unity import, audio playback or NUnit.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[string]]::new()
$observations = [Collections.Generic.List[object]]::new()
function Require-Media([bool]$condition, [string]$message) { if (-not $condition) { $errors.Add($message) } }
function Media-Text([string]$relative) { [IO.File]::ReadAllText((Join-Path $ProjectRoot $relative)) }
function Media-Guid([string]$relative) { [regex]::Match((Media-Text ($relative+'.meta')), '(?m)^guid: ([a-f0-9]{32})').Groups[1].Value }
# Unity's metadata reader rejects a final empty mapping scalar ending directly at EOF.
# Keep explicit document line termination even though general YAML readers may accept it.
foreach ($yamlPath in @('warm-click.ogg.meta','cool-click.ogg.meta','warm-catalog.asset','cool-catalog.asset')) {
    Require-Media ((Media-Text ('Assets/MorakMorak/Art/ThemeMedia/'+$yamlPath)).EndsWith("`n")) ('Missing Unity YAML final newline: '+$yamlPath)
}
$manifest = (Media-Text 'Tools/AssetSources/Kenney/manifest.json') | ConvertFrom-Json
Require-Media ($manifest.schemaVersion -eq 1 -and $manifest.license -eq 'CC0-1.0') 'Invalid source manifest'
foreach ($pack in $manifest.packs) {
    $archive = Join-Path $ProjectRoot ('Tools/AssetSources/Kenney/'+$pack.archive)
    Require-Media ((Get-FileHash -LiteralPath $archive).Hash -eq $pack.sha256) ('Archive changed: '+$pack.archive)
    Require-Media ((Media-Text $pack.licenseFile) -match 'CC0') ('Missing CC0 license: '+$pack.archive)
}
foreach ($asset in $manifest.assets) {
    $path = Join-Path $ProjectRoot $asset.path
    $bytes = [IO.File]::ReadAllBytes($path)
    Require-Media ((Get-FileHash -LiteralPath $path).Hash -eq $asset.sha256) ('Asset hash changed: '+$asset.path)
    $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $ProjectRoot ('Tools/AssetSources/Kenney/'+$asset.archive)))
    try {
        $entry = $zip.GetEntry($asset.archiveMember)
        Require-Media ($null -ne $entry) ('Missing archive member: '+$asset.archiveMember)
        $stream = $entry.Open(); $memory = [IO.MemoryStream]::new()
        try {
            $stream.CopyTo($memory)
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $originalHash = [BitConverter]::ToString($sha.ComputeHash($memory.ToArray())).Replace('-','') } finally { $sha.Dispose() }
            Require-Media ($originalHash -eq $asset.sha256 -and -not $asset.modified) ('Original bytes differ: '+$asset.path)
        } finally { $stream.Dispose(); $memory.Dispose() }
    } finally { $zip.Dispose() }
    $meta = Media-Text ($asset.path+'.meta')
    if ($asset.role -eq 'action-icon') {
        Require-Media ($meta -match 'TextureImporter:' -and $meta -match 'spriteMode: 1' -and $meta -match 'textureType: 8' -and $meta -match 'enableMipMap: 0') ('Invalid sprite import: '+$asset.path)
        $bitmap = [Drawing.Bitmap]::FromFile($path)
        try {
            Require-Media ($bitmap.Width -eq 100 -and $bitmap.Height -eq 100) ('Unexpected icon size: '+$asset.path)
            $transparent=0; $visible=0
            for ($y=0; $y -lt $bitmap.Height; $y++) { for ($x=0; $x -lt $bitmap.Width; $x++) { if ($bitmap.GetPixel($x,$y).A -eq 0) { $transparent++ } else { $visible++ } } }
            Require-Media ($transparent -gt 0 -and $visible -gt 0) ('Empty or opaque icon: '+$asset.path)
            $observations.Add([pscustomobject]@{Path=$asset.path;Width=$bitmap.Width;Height=$bitmap.Height;VisiblePixels=$visible;TransparentPixels=$transparent})
        } finally { $bitmap.Dispose() }
    } else {
        Require-Media ($meta -match 'AudioImporter:' -and $meta -match 'preloadAudioData: 1' -and $meta -match 'loadType: 0') ('Invalid audio import: '+$asset.path)
        Require-Media ([Text.Encoding]::ASCII.GetString($bytes,0,4) -eq 'OggS') ('Invalid Ogg header: '+$asset.path)
        $offset=0; $samples=[long]0; $rate=0; $channels=0
        for ($i=0; $i -lt $bytes.Length-16; $i++) {
            if ($bytes[$i] -eq 1 -and [Text.Encoding]::ASCII.GetString($bytes,$i+1,6) -eq 'vorbis') { $channels=$bytes[$i+11]; $rate=[BitConverter]::ToUInt32($bytes,$i+12); break }
        }
        while ($offset -lt $bytes.Length) {
            if ($offset+27 -gt $bytes.Length -or [Text.Encoding]::ASCII.GetString($bytes,$offset,4) -ne 'OggS') { $errors.Add('Truncated Ogg page: '+$asset.path); break }
            $samples=[Math]::Max($samples,[BitConverter]::ToInt64($bytes,$offset+6))
            $segments=$bytes[$offset+26]; $payload=0
            if ($offset+27+$segments -gt $bytes.Length) { $errors.Add('Truncated Ogg lacing: '+$asset.path); break }
            for ($i=0;$i -lt $segments;$i++) { $payload += $bytes[$offset+27+$i] }
            $offset += 27+$segments+$payload
        }
        Require-Media ($offset -eq $bytes.Length -and $rate -gt 0 -and $channels -gt 0 -and $samples -gt 0 -and $samples -lt $rate) ('Invalid or long click: '+$asset.path)
        $observations.Add([pscustomobject]@{Path=$asset.path;Channels=$channels;SampleRate=$rate;Samples=$samples;DurationSeconds=($samples/[double][Math]::Max(1,$rate))})
    }
}
[xml]$playerTree = Media-Text 'Assets/MorakMorak/UI/PlayerGameplay.uxml'
$iconNodes = $playerTree.SelectNodes("//*[local-name()='Image' and @name='player-action-icon']")
Require-Media ($iconNodes.Count -eq 1 -and $iconNodes[0].ParentNode.GetAttribute('name') -eq 'player-decoration' -and $iconNodes[0].GetAttribute('picking-mode') -eq 'Ignore') 'Missing or interactive authored media slot'
foreach ($themeId in @('theme-0001','theme-0002')) {
    $prefix = if ($themeId -eq 'theme-0001') {'warm'} else {'cool'}
    $theme = (Media-Text ('Assets/MorakMorak/Art/ThemeMedia/'+$themeId+'.json')) | ConvertFrom-Json
    Require-Media ($theme.themeSchema -eq 1 -and $theme.themeId -eq $themeId -and $theme.themeRevision -eq 2 -and $theme.roles.Count -eq 7) ('Invalid media theme: '+$themeId)
    $catalog = Media-Text ('Assets/MorakMorak/Art/ThemeMedia/'+$prefix+'-catalog.asset')
    Require-Media ($catalog.Contains('_themeId: '+$themeId)) ('Catalog identity mismatch: '+$themeId)
    Require-Media ($catalog.Contains('guid: '+(Media-Guid 'Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalog.cs'))) ('Catalog script mismatch: '+$themeId)
    foreach ($role in @('action-icon','action-sound')) {
        $mapping = @($manifest.assets | Where-Object { $_.themeId -eq $themeId -and $_.role -eq $role })
        Require-Media ($mapping.Count -eq 1) ('Ambiguous role: '+$themeId+'/'+$role)
        $fileId = if ($role -eq 'action-icon') {21300000} else {8300000}
        $key = if ($role -eq 'action-icon') {'request-icon'} else {'request-sound'}
        $kind = if ($role -eq 'action-icon') {'sprite'} else {'audio'}
        Require-Media ($catalog.Contains('fileID: '+$fileId+', guid: '+(Media-Guid $mapping[0].path))) ('Catalog asset mismatch: '+$themeId+'/'+$role)
        $rows=@($theme.roles | Where-Object key -eq $role)
        Require-Media ($rows.Count -eq 1 -and $rows[0].value -eq $key -and $rows[0].kind -eq $kind) ('Theme role mismatch: '+$themeId+'/'+$role)
    }
}
[pscustomobject]@{Assets=$manifest.assets.Count;Packs=$manifest.packs.Count;Observations=@($observations.ToArray());Errors=@($errors.ToArray());Scope='Non-Scene binary/source/import metadata only; Unity import/playback and NUnit remain user verification.'} | ConvertTo-Json -Depth 6
if ($errors.Count -gt 0) { exit 1 }
