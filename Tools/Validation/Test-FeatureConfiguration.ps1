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
    if ([regex]::Matches($support,'\breturn\b').Count -ne 1 -or $support -notmatch 'return\s+new FeatureSupportInput\(1,\s*false,\s*new FeatureSupportInput\.Registration\[0\]\);') { Stop-Configuration 'ProductSupportStaticReviewRequired' 'CreateProductSupport' }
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
        $checked.Add([pscustomobject]@{Path=$file.Substring($ProjectRoot.Length+1).Replace('\','/');GameId=$value.gameId;Revision=$value.contentRevision;ExplicitFlags=$value.featureFlags.Count;ImplementedFeatures=0})
    }
} catch {
    $code=$_.Exception.Data['Code']; if (!$code) {$code='ConfigurationInputOrToolFailure'}
    $errors.Add([pscustomobject]@{Code=$code;File=$currentFile;Field=$_.Exception.Data['Field'];TargetId=$_.Exception.Data['TargetId'];Message=$_.Exception.Message})
}
[pscustomobject]@{DefinitionFiles=$checked.Count;Definitions=@($checked.ToArray());ProductSupport='Current explicit empty product registration verified statically; registrations are not feature catalog entries.';Status=$(if($errors.Count){'Failed'}elseif(!$checked.Count){'NoProductDefinitions'}else{'ValidatedDefinitions'});Errors=@($errors.ToArray());Scope='Host schema/reference/duplicate checks only; graph/document checks are separate. Runtime codec/evaluation/item requirements and IO behavior require NUnit. No product configuration files are invented.'} | ConvertTo-Json -Depth 7
if ($errors.Count) {exit 1}
