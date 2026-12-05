param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),
    [string]$ConfigurationPath='Assets/MorakMorak/Configuration/PrototypeGame.json',
    [string]$PolicyPath='Assets/MorakMorak/Policies/PrototypePolicy.json',
    [string]$RegistryPath='Assets/MorakMorak/Policies/ProductGameRegistry.json',
    [switch]$SkipFixtures
)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'PrototypePolicy.Validation.ps1')
$issues=[Collections.Generic.List[object]]::new()
$cases=[Collections.Generic.List[object]]::new()
function Read-Local([string]$Relative) {
    $absolute=[IO.Path]::GetFullPath((Join-Path $ProjectRoot $Relative))
    if (!$absolute.StartsWith($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetExtension($absolute) -cne '.json') {Stop-Configuration 'InvalidPrototypePolicyPath' 'path'}
    return Read-ConfigurationFile $absolute
}
try {
    $prototypeProfile=Read-Local 'AI/00_Project/IDENTIFIER_POLICY.json'
    if ($prototypeProfile.gameRegistryStatus -cne 'prototype-product-registry-v1' -or $prototypeProfile.productGameRegistry -cne 'Assets/MorakMorak/Policies/ProductGameRegistry.json') {Stop-Configuration 'MissingProductRegistryMetadata' 'profile.productGameRegistry'}
    $runtimeProfile=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/IdentifierProfile.json'))
    $canonicalProfile=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'AI/00_Project/IDENTIFIER_POLICY.json')).Replace("`r`n","`n")
    if ($runtimeProfile -cne $canonicalProfile) {Stop-Configuration 'RuntimeIdentifierProfileMismatch' 'profile.runtimeSnapshot'}
    $registry=Read-Local $RegistryPath
    Assert-ConfigurationFields $registry 'gameRegistry' @('registrySchema','revision','reuseDeletedNumbers','entries')
    Assert-ConfigurationVersion $registry.registrySchema 'gameRegistry.registrySchema'
    Assert-ConfigurationVersion $registry.revision 'gameRegistry.revision'
    if ($registry.registrySchema -ne 1) {Stop-Configuration 'UnsupportedProductRegistrySchema' 'gameRegistry.registrySchema'}
    if ($registry.reuseDeletedNumbers -isnot [bool] -or $registry.reuseDeletedNumbers) {Stop-Configuration 'InvalidProductRegistry' 'gameRegistry.reuseDeletedNumbers'}
    if ($registry.entries -isnot [array] -or $registry.entries.Count -gt 4096) {Stop-Configuration 'InvalidProductRegistry' 'gameRegistry.entries'}
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $active=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $registry.entries) {
        Assert-ConfigurationFields $entry 'gameRegistry.entry' @('id','scope','status')
        $null=Assert-ConfigurationId $entry.id 'game' 'gameRegistry.entry.id' $prototypeProfile
        if (!$seen.Add($entry.id)) {Stop-Configuration 'DuplicateProductGame' 'gameRegistry.entry.id' $entry.id}
        if ($entry.scope -cnotin @('product','editor-demo') -or $entry.status -cnotin @('active','reserved','deleted') -or ($entry.scope -ceq 'editor-demo' -and $entry.status -ceq 'active')) {Stop-Configuration 'InvalidProductRegistry' 'gameRegistry.entry' $entry.id}
        if ($entry.scope -ceq 'product' -and $entry.status -ceq 'active') {$null=$active.Add($entry.id)}
    }
    $prototypeDefinition=Read-Local $PolicyPath
    Assert-PrototypePolicy $prototypeDefinition $prototypeProfile
    $configuration=Read-Local $ConfigurationPath
    Assert-FeatureConfiguration $configuration $prototypeProfile
    if (!$active.Contains($configuration.gameId)) {Stop-Configuration 'UnregisteredProductGame' 'configuration.gameId' $configuration.gameId}
    $expected=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $null=$expected.Add($prototypeDefinition.resource.id)
    foreach ($row in $prototypeDefinition.automations) {$null=$expected.Add($row.id)}
    if ($configuration.contents.Count -ne $expected.Count) {Stop-Configuration 'PrototypeContentMismatch' 'configuration.contents'}
    foreach ($content in $configuration.contents) {
        if (!$expected.Contains($content.id)) {Stop-Configuration 'PrototypeContentMismatch' 'configuration.contents.id' $content.id}
        if ($content.id -ceq $prototypeDefinition.resource.id) {
            if ($content.references.Count -ne 0) {Stop-Configuration 'PrototypeContentMismatch' 'configuration.contents.references' $content.id}
        } elseif ($content.references.Count -ne 1 -or $content.references[0].id -cne $prototypeDefinition.resource.id -or $content.references[0].expectedKind -cne 'resource') {Stop-Configuration 'PrototypeContentMismatch' 'configuration.contents.references' $content.id}
    }
} catch {
    $code=$_.Exception.Data['Code'];if (!$code) {$code='PrototypeGameToolFailure'}
    $issues.Add([pscustomobject]@{Code=$code;Field=$_.Exception.Data['Field'];Message=$_.Exception.Message})
}
if (!$SkipFixtures -and $issues.Count -eq 0) {
    $fixtureRoot=Join-Path $ProjectRoot ('.utmp/prototype-game-'+[Guid]::NewGuid().ToString('N'))
    $inputs=@('AI/00_Project/IDENTIFIER_POLICY.json','AI/00_Project/NUMERIC_POLICY.json','Tools/Validation/Fixtures/NumericPolicyCases.json',$ConfigurationPath,$PolicyPath,$RegistryPath,'Assets/MorakMorak/Policies/IdentifierProfile.json')
    try {
        foreach ($name in @('normal','missing-content','wrong-reference','duplicate-game','example-owner','future-policy','invalid-encoding','unknown-field','invalid-price','stale-runtime-profile')) {
            $caseRoot=Join-Path $fixtureRoot $name
            foreach ($relative in $inputs) {
                $target=Join-Path $caseRoot $relative
                [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null
                [IO.File]::Copy((Join-Path $ProjectRoot $relative),$target)
            }
            $c=Read-ConfigurationFile (Join-Path $caseRoot $ConfigurationPath)
            $p=Read-ConfigurationFile (Join-Path $caseRoot $PolicyPath)
            $r=Read-ConfigurationFile (Join-Path $caseRoot $RegistryPath)
            $expectedCode=''
            switch ($name) {
                'stale-runtime-profile' {[IO.File]::AppendAllText((Join-Path $caseRoot 'Assets/MorakMorak/Policies/IdentifierProfile.json'),' ');$expectedCode='RuntimeIdentifierProfileMismatch'}
                'missing-content' {$c.contents=@($c.contents|Select-Object -SkipLast 1);$expectedCode='PrototypeContentMismatch'}
                'wrong-reference' {$c.contents[1].references[0].id='resource-0099';$expectedCode='UnknownContentReference'}
                'duplicate-game' {$r.entries[2].id=$r.entries[0].id;$expectedCode='DuplicateProductGame'}
                'example-owner' {$c.gameId='game-0001';$expectedCode='UnregisteredProductGame'}
                'future-policy' {$p.prototypePolicySchema=99;$expectedCode='UnsupportedPrototypePolicySchema'}
                'invalid-encoding' {$expectedCode='InvalidConfigurationEncoding'}
                'unknown-field' {$c|Add-Member -NotePropertyName balance -NotePropertyValue 10;$expectedCode='UnknownConfigurationField'}
                'invalid-price' {$p.automations[0].growthRatio='1';$expectedCode='InvalidPricePolicy'}
            }
            foreach ($pair in @(@($ConfigurationPath,$c),@($PolicyPath,$p),@($RegistryPath,$r))) {
                [IO.File]::WriteAllText((Join-Path $caseRoot $pair[0]),($pair[1]|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
            }
            if ($name -ceq 'invalid-encoding') {[IO.File]::WriteAllBytes((Join-Path $caseRoot $PolicyPath),[byte[]]@(255,255))}
            $before=@($inputs|ForEach-Object {(Get-FileHash -LiteralPath (Join-Path $caseRoot $_) -Algorithm SHA256).Hash}) -join ':'
            $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -ProjectRoot $caseRoot -SkipFixtures
            $exitCode=$LASTEXITCODE
            $report=($raw -join "`n")|ConvertFrom-Json
            $after=@($inputs|ForEach-Object {(Get-FileHash -LiteralPath (Join-Path $caseRoot $_) -Algorithm SHA256).Hash}) -join ':'
            $passed=if ($expectedCode -ceq '') {$exitCode -eq 0 -and $report.Errors.Count -eq 0} else {$exitCode -eq 1 -and $report.Errors.Code -ccontains $expectedCode}
            $cases.Add([pscustomobject]@{Name=$name;Passed=($passed -and $before -ceq $after);ExitCode=$exitCode;InputsPreserved=($before -ceq $after)})
        }
    } finally {
        $resolved=[IO.Path]::GetFullPath($fixtureRoot)
        $allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp'))+[IO.Path]::DirectorySeparatorChar
        if (!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) {throw 'Unsafe prototype fixture cleanup'}
        if (Test-Path -LiteralPath $resolved) {Remove-Item -LiteralPath $resolved -Recurse -Force}
    }
    foreach ($failed in @($cases|Where-Object {!$_.Passed})) {$issues.Add([pscustomobject]@{Code='PrototypeGameFixtureFailure';Field=$failed.Name;Message='Expected CLI error/exit code or preservation mismatch'})}
}
[pscustomobject]@{Status=$(if ($issues.Count) {'Failed'} else {'ValidatedPrototypeBinding'});ProductGame=$(if ($configuration) {$configuration.gameId} else {$null});
    DerivedItemCount=$(if ($prototypeDefinition) {2+2*$prototypeDefinition.automations.Count} else {0});ThemeSelection='Off';FixtureCases=@($cases.ToArray());Errors=@($issues.ToArray());
    Scope='Actual product registry/configuration/policy host cross-check and isolated CLI fixtures; no CSharp execution, Apply, support activation, Unity, Test Runner or Scene work.'}|ConvertTo-Json -Depth 8
if ($issues.Count) {exit 1}
