param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $ProjectRoot 'Tools/Validation/PresentationPackage.Validation.ps1')
$taskFolder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new();$cases=[Collections.Generic.List[object]]::new()
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($taskFolder+'20261129_06_Step03SupplyAudit.json'))) | ConvertFrom-Json
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256} | ForEach-Object Path)
$allowed=@('Assets/MorakMorak/Tests/EditMode/PresentationPackageLoaderTests.cs','Assets/MorakMorak/Tests/EditMode/PresentationPackageTestData.cs')
foreach($path in $changed){if($path -notin $allowed){$errors.Add('Unexpected existing source change: '+$path)}}
$hashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
$inputs=@(Get-PresentationInputs $ProjectRoot)
$expectedCounts=@{configuration=2;theme=2;selection=4;'identifier-profile'=1;'feature-graph'=1}
foreach($kind in $expectedCounts.Keys){if(@($inputs | Where-Object kind -ceq $kind).Count -ne $expectedCounts[$kind]){$errors.Add('Unexpected input count: '+$kind)}}
$data=@($inputs | ForEach-Object {[pscustomobject]@{Kind=$_.kind;Key=$_.key;Path=$_.sourcePath;SHA256=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.sourcePath)).Hash}})
$expectedThemes=@{
    'theme-0001'=@('Warm','#FFF4E6FF','#3B2414FF','#E6A15CFF')
    'theme-0002'=@('Cool','#EAF4FFFF','#142C46FF','#8CBCE6FF')
}
foreach($inputRow in $inputs){
    $bytes=Read-PresentationBytes $ProjectRoot $inputRow.sourcePath
    $value=Assert-PresentationDocument $ProjectRoot $inputRow.kind $bytes
    if($inputRow.kind -ceq 'theme'){
        $expected=$expectedThemes[$inputRow.key]
        $actual=@(@($value.roles | Where-Object key -ceq 'title')[0].value,@($value.roles | Where-Object key -ceq 'background')[0].value,@($value.roles | Where-Object key -ceq 'foreground')[0].value,@($value.roles | Where-Object key -ceq 'accent')[0].value)
        if(($actual -join '|') -cne ($expected -join '|') -or $value.roles.Count -ne 5 -or $value.themeRevision -ne 1){$errors.Add('Independent theme expectation mismatch: '+$inputRow.key)}
    }
    if($inputRow.kind -ceq 'configuration'){
        $resource=@($value.featureFlags | Where-Object id -ceq 'feature-0005');$tap=@($value.featureFlags | Where-Object id -ceq 'feature-0006')
        if($value.featureFlags.Count -ne 2 -or $resource.Count -ne 1 -or $tap.Count -ne 1 -or $resource[0].requested -ne ($inputRow.key -ceq 'game-0001') -or !$tap[0].requested -or $value.contentRevision -ne 1 -or $value.contents.Count -ne 0 -or $value.themeId -cne 'theme-0001'){$errors.Add('Independent configuration expectation mismatch: '+$inputRow.key)}
    }
    if($inputRow.sourcePath.StartsWith('Assets/')){
        $meta=Join-Path $ProjectRoot ($inputRow.sourcePath+'.meta')
        if(!(Test-Path -LiteralPath $meta) -or [IO.File]::ReadAllText($meta) -cnotmatch '(?m)^guid: [a-f0-9]{32}\r?$'){$errors.Add('Missing/invalid non-Scene metadata: '+$inputRow.sourcePath)}
    }
}
$pointer='Assets/MorakMorak/Generated/Presentation/current-package.txt'
$name=[IO.File]::ReadAllText((Join-Path $ProjectRoot $pointer));if($name -cnotmatch '\Apackage-[a-f0-9]{16}\z'){throw 'Invalid pointer'}
$relative='Assets/MorakMorak/Generated/Presentation/'+$name
$manifestBytes=Read-PresentationBytes $ProjectRoot ($relative+'/manifest.json')
$manifest=Read-PresentationJson $manifestBytes
$priorManifest=Read-PresentationJson (Read-PresentationBytes $ProjectRoot ($baseline.ActualPackage+'/manifest.json'))
foreach($entry in $priorManifest.entries){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $entry.sourcePath)).Hash -cne $entry.sourceSha256){$errors.Add('Prior source unexpectedly changed: '+$entry.sourcePath)}}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Export-PresentationPackage.ps1') -ProjectRoot $ProjectRoot
$exportExit=$LASTEXITCODE;$export=($raw -join "`n") | ConvertFrom-Json
if($exportExit -ne 0 -or $export.Package -cne $relative -or (Get-PresentationHash (Read-PresentationBytes $ProjectRoot ($relative+'/manifest.json'))) -cne (Get-PresentationHash $manifestBytes)){$errors.Add('Non-deterministic demo re-export')}
$fixtureParent=Get-PresentationPath $ProjectRoot ('.utmp/Step04DemoFixtures-'+[Guid]::NewGuid().ToString('N'))
try {
    foreach($caseName in @('normal','missing-role','wrong-kind','unsupported-schema','unregistered-theme','forbidden-behavior','missing-asset','missing-explicit','unassigned')){
        $caseRoot=Join-Path $fixtureParent $caseName;[IO.Directory]::CreateDirectory($caseRoot)|Out-Null
        foreach($inputRow in $inputs){$target=Get-PresentationPath $caseRoot $inputRow.sourcePath;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null;[IO.File]::WriteAllBytes($target,(Read-PresentationBytes $ProjectRoot $inputRow.sourcePath))}
        foreach($file in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot $relative) -Recurse -File | Where-Object Extension -cne '.meta'){
            $local=$file.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');$target=Get-PresentationPath $caseRoot $local
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null;[IO.File]::WriteAllBytes($target,[IO.File]::ReadAllBytes($file.FullName))
        }
        [IO.File]::WriteAllText((Get-PresentationPath $caseRoot $pointer),$name,[Text.UTF8Encoding]::new($false))
        $copy=Read-PresentationJson $manifestBytes
        if($caseName -in @('missing-explicit','unassigned')){
            $removed=@($copy.entries | Where-Object {if($caseName -ceq 'missing-explicit'){$_.kind -ceq 'theme' -and $_.key -ceq 'theme-0002'}else{$_.kind -ceq 'theme' -or $_.kind -ceq 'selection' -and $_.key -cin @('warm','cool')}})
            foreach($entry in $removed){[IO.File]::Delete((Get-PresentationPath $caseRoot $entry.sourcePath));[IO.File]::Delete((Get-PresentationPath $caseRoot ($relative+'/'+$entry.payloadPath)))}
            $copy.entries=@($copy.entries | Where-Object {$removed -notcontains $_})
        } elseif($caseName -cne 'normal'){
            $bytes=Read-PresentationBytes $ProjectRoot ('Tools/Validation/Fixtures/PresentationDemo/'+$caseName+'.json')
            $entry=@($copy.entries | Where-Object {$_.kind -ceq 'theme' -and $_.key -ceq 'theme-0001'})[0]
            [IO.File]::WriteAllBytes((Get-PresentationPath $caseRoot $entry.sourcePath),$bytes)
            [IO.File]::WriteAllBytes((Get-PresentationPath $caseRoot ($relative+'/'+$entry.payloadPath)),$bytes)
            $entry.sourceSha256=Get-PresentationHash $bytes;$entry.payloadSha256=$entry.sourceSha256
        }
        [IO.File]::WriteAllText((Get-PresentationPath $caseRoot ($relative+'/manifest.json')),($copy | ConvertTo-Json -Depth 16),[Text.UTF8Encoding]::new($false))
        $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-PresentationPackage.ps1') -ProjectRoot $caseRoot
        $code=$LASTEXITCODE;$report=($raw -join "`n") | ConvertFrom-Json
        $expected=switch($caseName){'missing-role'{'MissingThemeRole'}'wrong-kind'{'InvalidThemeRole'}'unsupported-schema'{'InvalidThemeDefinition'}'unregistered-theme'{'InvalidThemeDefinition'}'forbidden-behavior'{'UnknownConfigurationField'}'missing-asset'{'MissingThemeAssetProvenance'}'missing-explicit'{'MissingExplicitTheme'}default{''}}
        $passed=if($caseName -in @('normal','unassigned')){$code -eq 0 -and $report.Errors.Count -eq 0}else{$code -eq 1 -and (@($report.Errors)-join '|').Contains($expected)}
        $cases.Add([pscustomobject]@{Case=$caseName;ExitCode=$code;Passed=$passed;Errors=$report.Errors})
        if(!$passed){$errors.Add('Unexpected fixture result: '+$caseName)}
    }
} finally {
    $resolved=[IO.Path]::GetFullPath($fixtureParent);$prefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'Step04DemoFixtures-*'){throw 'Unsafe demo fixture cleanup'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit=$LASTEXITCODE;$inventory=($raw -join "`n") | ConvertFrom-Json
if($inventoryExit -ne 0){$errors.Add('Static NUnit inventory failed')}
[pscustomobject]@{
    Date='2026-11-29';Task='Roadmap01.Phase03.Step04';Status=$(if($errors.Count){'Failed'}else{'CompletePrepared'})
    SourceHashes=$hashes;CurrentCSharpSources=$hashes.Count;ChangedExistingSources=$changed;RuntimeSourcesChanged=@($changed | Where-Object {$_ -notmatch '/Tests/'})
    Inputs=$data;Package=$relative;ManifestSHA256=(Get-PresentationHash $manifestBytes);ReExportExit=$exportExit;HostCases=@($cases.ToArray())
    Phase1PlannedCases=$inventory.Phase1PlannedCases;Phase2PlannedCases=$inventory.Phase2PlannedCases;Phase3PlannedCases=$inventory.Phase3PlannedCases;TotalPlannedCases=$inventory.TotalPlannedCases;TestMethods=$inventory.Methods.Count
    NewPermanentIdsIssued=$false;ExternalAssetsRequired=$false;NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequiredNow=$false
    Scope='Actual authored input and supply/static preparation only. Actual rendering and NUnit execution remain Step 9.';Errors=@($errors.ToArray())
}|ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
