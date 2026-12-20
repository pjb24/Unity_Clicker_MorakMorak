param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'), [string]$DefinitionPath)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
$errors=[Collections.Generic.List[object]]::new(); $checked=[Collections.Generic.List[object]]::new()
$currentFile='AI/00_Project/IDENTIFIER_POLICY.json'
try {
    $profile=Read-ConfigurationFile (Join-Path $ProjectRoot $currentFile)
    $currentFile='Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs'
    $support=[IO.File]::ReadAllText((Join-Path $ProjectRoot $currentFile))
    $support=[regex]::Replace($support,'(?s)/\*.*?\*/|//[^\r\n]*','')
    $reviewedSupportRevision=3
    $method=[regex]::Match($support,'(?s)CreateProductSupport\(\)\s*\{\s*return\s+new FeatureSupportInput\((?<revision>[0-9]+),\s*false,\s*new FeatureSupportInput\.Registration\[\]\s*\{(?<entries>.*?)\}\s*\);\s*\}')
    $expected=@{
        'feature-0001'='MorakMorak.Application.FeatureConfigurationWorkspace'
        'feature-0003'='MorakMorak.Application.SessionProgressSave.PrepareOfflineSettlement'
        'feature-0005'='MorakMorak.Application.GameSession.ReadGameplay'
        'feature-0006'='MorakMorak.Application.GameSession.Tap'
        'feature-0007'='MorakMorak.Application.GameSession.Tick'
        'feature-0008'='MorakMorak.Application.GameSession.Purchase'
        'feature-0030'='MorakMorak.Application.SessionSaveRequests'
    }
    $pattern='new FeatureSupportInput\.Registration\("(?<id>feature-[0-9]{4})",\s*"(?<key>[A-Za-z0-9_.]+)"\)'
    $rows=[regex]::Matches($method.Groups['entries'].Value,$pattern)
    $remaining=[regex]::Replace($method.Groups['entries'].Value,$pattern,'').Replace(',','').Trim()
    if (!$method.Success -or $method.Groups['revision'].Value -cne "$reviewedSupportRevision" -or $rows.Count -ne $expected.Count -or $remaining.Length -ne 0) {Stop-Configuration 'ProductSupportStaticReviewRequired' 'CreateProductSupport'}
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach($row in $rows) {
        $id=$row.Groups['id'].Value
        if (!$seen.Add($id) -or !$expected.ContainsKey($id) -or $expected[$id] -cne $row.Groups['key'].Value -or $profile.featureRegistry.id -cnotcontains $id) {Stop-Configuration 'ProductSupportStaticReviewRequired' 'CreateProductSupport'}
    }
    if ($support -notmatch 'CreatePreviewSupport\(\)\s*\{\s*return new FeatureSupportInput\(1,\s*false,\s*new FeatureSupportInput\.Registration\[0\]\);') {Stop-Configuration 'ProductSupportStaticReviewRequired' 'CreatePreviewSupport'}
    $currentFile='Assets/MorakMorak/Configuration'
    if ($DefinitionPath) {
        $files=@([IO.Path]::GetFullPath((Join-Path $ProjectRoot $DefinitionPath)))
    } else {
        $files=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot $currentFile) -Recurse -File -Filter '*.json' | Where-Object {$_.FullName -cne (Join-Path $ProjectRoot 'Assets/MorakMorak/Configuration/FeatureDependencies.json')} | ForEach-Object FullName)
    }
    foreach ($file in $files) {
        $currentFile=$file
        if (![IO.Path]::GetFullPath($file).StartsWith($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetExtension($file) -cne '.json') { Stop-Configuration 'InvalidConfigurationPath' 'definitionPath' }
        $value=Read-ConfigurationFile $file
        Assert-FeatureConfiguration $value $profile
        $checked.Add([pscustomobject]@{Path=$file.Substring($ProjectRoot.Length+1).Replace('\','/');GameId=$value.gameId;Revision=$value.contentRevision;ExplicitFlags=$value.featureFlags.Count;ImplementedFeatures=$rows.Count;SupportRevision=$reviewedSupportRevision})
    }
} catch {
    $code=$_.Exception.Data['Code']; if (!$code) {$code='ConfigurationInputOrToolFailure'}
    $errors.Add([pscustomobject]@{Code=$code;File=$currentFile;Field=$_.Exception.Data['Field'];TargetId=$_.Exception.Data['TargetId'];Message=$_.Exception.Message})
}
[pscustomobject]@{DefinitionFiles=$checked.Count;Definitions=@($checked.ToArray());ProductSupport="Reviewed revision $reviewedSupportRevision registrations ($($expected.Count)) and revision 1 empty preview support";Status=$(if($errors.Count){'Failed'}elseif(!$checked.Count){'NoProductDefinitions'}else{'ValidatedDefinitions'});Errors=@($errors.ToArray());Scope='Host schema/reference/duplicate checks only; graph/document checks are separate. Runtime codec/evaluation/item requirements and IO behavior require NUnit. No product configuration files are invented.'} | ConvertTo-Json -Depth 7
if ($errors.Count) {exit 1}
