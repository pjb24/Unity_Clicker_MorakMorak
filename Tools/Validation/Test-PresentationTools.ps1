param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
# Host fixtures and metadata analysis only. Never mutates product sources or executes C#/Unity/tests.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'PresentationPackage.Validation.ps1')
$temporary=Get-PresentationPath $ProjectRoot ('.utmp/PresentationToolsFixtures-'+[Guid]::NewGuid().ToString('N'))
$results=[Collections.Generic.List[object]]::new();$errors=[Collections.Generic.List[string]]::new()
$utf8=[Text.UTF8Encoding]::new($false)
function Write-Copy([string]$Root,[string]$Path,[byte[]]$Bytes){$target=Get-PresentationPath $Root $Path;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null;[IO.File]::WriteAllBytes($target,$Bytes)}
function Check([string]$Name,[bool]$Passed,$Details=$null){$results.Add([pscustomobject]@{Name=$Name;Passed=$Passed;Details=$Details});if(!$Passed){$errors.Add('Presentation fixture failed: '+$Name)}}
function Digest([string]$Root){return (@(Get-ChildItem -LiteralPath $Root -Recurse -File | Sort-Object FullName | ForEach-Object {$_.FullName+':'+(Get-FileHash -LiteralPath $_.FullName).Hash}) -join '|')}
function Mutation([string]$Mode,[string]$Id=''){
    $arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'Invoke-FeatureMutation.ps1'),'-ProjectRoot',$mutationRoot,'-Mode',$Mode)
    if($Id){$arguments+=@('-Mutation',$Id)}
    $raw=& powershell @arguments;$script:mutationExit=$LASTEXITCODE;return (($raw -join [Environment]::NewLine)|ConvertFrom-Json)
}
try {
    $inputs=@(Get-PresentationInputs $ProjectRoot)
    $name=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
    if($name -cnotmatch '\Apackage-[a-f0-9]{16}\z'){throw 'Invalid actual package pointer'}
    $relative='Assets/MorakMorak/Generated/Presentation/'+$name
    $manifestBytes=Read-PresentationBytes $ProjectRoot ($relative+'/manifest.json')
    $cases=@('normal','missing-role','wrong-kind','unsupported-schema','unregistered-theme','forbidden-behavior','missing-asset',
        'duplicate-role','duplicate-entry','duplicate-theme-id','stale-source','changed-payload','missing-source','missing-payload',
        'manifest-schema','unclassified-source','unlisted-payload','asset-kind')
    foreach($caseName in $cases){
        $root=Join-Path $temporary $caseName;[IO.Directory]::CreateDirectory($root)|Out-Null
        foreach($inputRow in $inputs){Write-Copy $root $inputRow.sourcePath (Read-PresentationBytes $ProjectRoot $inputRow.sourcePath)}
        foreach($file in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot $relative) -Recurse -File | Where-Object Extension -cne '.meta'){
            $local=$file.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');Write-Copy $root $local ([IO.File]::ReadAllBytes($file.FullName))
        }
        Write-Copy $root 'Assets/MorakMorak/Generated/Presentation/current-package.txt' ($utf8.GetBytes($name))
        $manifest=Read-PresentationJson $manifestBytes
        $entry=@($manifest.entries | Where-Object {$_.kind -ceq 'theme' -and $_.key -ceq 'theme-0001'})[0]
        $theme=Read-PresentationJson (Read-PresentationBytes $root $entry.sourcePath)
        $expected='';$replacement=$null
        switch($caseName){
            'normal'{}
            'missing-role'{$expected='MissingThemeRole'}
            'wrong-kind'{$expected='InvalidThemeRole'}
            'unsupported-schema'{$expected='InvalidThemeDefinition'}
            'unregistered-theme'{$expected='InvalidThemeDefinition'}
            'forbidden-behavior'{$expected='UnknownConfigurationField'}
            'missing-asset'{$expected='MissingThemeAssetProvenance'}
            'duplicate-role'{$theme.roles=@($theme.roles)+@($theme.roles[0]);$replacement=$utf8.GetBytes(($theme|ConvertTo-Json -Depth 12));$expected='InvalidThemeRole'}
            'duplicate-entry'{$manifest.entries=@($manifest.entries)+@($manifest.entries[0]);$expected='DuplicatePresentationEntry'}
            'duplicate-theme-id'{$theme.themeId='theme-0002';$replacement=$utf8.GetBytes(($theme|ConvertTo-Json -Depth 12));$expected='PresentationEntryIdentityMismatch'}
            'stale-source'{Write-Copy $root $entry.sourcePath ($utf8.GetBytes('{}'));$expected='PresentationStaleSource'}
            'changed-payload'{Write-Copy $root ($relative+'/'+$entry.payloadPath) ($utf8.GetBytes('{}'));$expected='PresentationPayloadHashMismatch'}
            'missing-source'{Remove-Item -LiteralPath (Get-PresentationPath $root $entry.sourcePath);$expected='PresentationSourceClassificationMismatch'}
            'missing-payload'{Remove-Item -LiteralPath (Get-PresentationPath $root ($relative+'/'+$entry.payloadPath));$expected='PresentationFileMissing'}
            'manifest-schema'{$manifest.packageSchema=2;$expected='InvalidPresentationManifest'}
            'unclassified-source'{Write-Copy $root 'Assets/MorakMorak/Authoring/Unknown.json' ($utf8.GetBytes('{}'));$expected='UnclassifiedPresentationInput'}
            'unlisted-payload'{Write-Copy $root ($relative+'/unlisted.json') ($utf8.GetBytes('{}'));$expected='UnlistedPresentationPayload'}
            'asset-kind'{
                $theme.roles=@($theme.roles)+@([pscustomobject]@{key='action-icon';kind='sprite';value='icon'})
                $replacement=$utf8.GetBytes(($theme|ConvertTo-Json -Depth 12));$expected='ThemeAssetProvenanceTypeMismatch'
                foreach($asset in @(@{key='theme-0001';source='Assets/MorakMorak/Authoring/ThemeAssets/theme-0001.asset';payload='assets/theme-0001.asset.bytes'},@{key='theme-0001/icon';source='Assets/MorakMorak/Authoring/ThemeAssets/theme-0001/icon.wav';payload='assets/theme-0001/icon.wav.bytes'})){
                    $bytes=[byte[]]@(1,2,3);$hash=Get-PresentationHash $bytes;Write-Copy $root $asset.source $bytes;Write-Copy $root ($relative+'/'+$asset.payload) $bytes
                    $manifest.entries=@($manifest.entries)+@([pscustomobject]@{kind='theme-assets';key=$asset.key;sourcePath=$asset.source;sourceSha256=$hash;payloadPath=$asset.payload;payloadSha256=$hash})
                }
            }
        }
        if($caseName -in @('missing-role','wrong-kind','unsupported-schema','unregistered-theme','forbidden-behavior','missing-asset')){
            $replacement=Read-PresentationBytes $ProjectRoot ('Tools/Validation/Fixtures/PresentationDemo/'+$caseName+'.json')
        }
        if($null -ne $replacement){Write-Copy $root $entry.sourcePath $replacement;Write-Copy $root ($relative+'/'+$entry.payloadPath) $replacement;$entry.sourceSha256=Get-PresentationHash $replacement;$entry.payloadSha256=$entry.sourceSha256}
        Write-Copy $root ($relative+'/manifest.json') ($utf8.GetBytes(($manifest|ConvertTo-Json -Depth 16)))
        $before=Digest $root
        $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-PresentationPackage.ps1') -ProjectRoot $root
        $code=$LASTEXITCODE;$report=($raw -join [Environment]::NewLine)|ConvertFrom-Json
        $matched=if($expected){$code -eq 1 -and ($report.Errors -join '|').Contains($expected)}else{$code -eq 0 -and $report.Errors.Count -eq 0}
        Check ('Package.'+$caseName) ($matched -and $before -ceq (Digest $root)) ([pscustomobject]@{ExitCode=$code;Errors=$report.Errors;Diagnostics=$report.Diagnostics})
        if($caseName -eq 'missing-role'){Check 'Package.DiagnosticContainsPayloadPath' ($report.Diagnostics.Count -eq 1 -and $report.Diagnostics[0].Path -ceq ($relative+'/'+$entry.payloadPath))}
    }
    $manifest=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Phase03Verification.json'))|ConvertFrom-Json
    $mutationRoot=Join-Path $temporary 'mutations';[IO.Directory]::CreateDirectory($mutationRoot)|Out-Null
    $productBefore=@{}
    $baselineRaw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot
    $baselineCode=$LASTEXITCODE;$baseline=($baselineRaw -join "`n")|ConvertFrom-Json
    $baselineWarnings=@($baseline.Warnings|Sort-Object)
    Check 'NormalStaticTypeBaseline' ($baselineCode -eq 0 -and $baseline.Errors.Count -eq 0) @{Errors=$baseline.Errors;Warnings=$baseline.Warnings}
    if($baselineCode -ne 0 -or $baseline.Errors.Count){throw 'Normal static type baseline failed'}
    foreach($entry in $manifest.mutations){
        $bytes=[IO.File]::ReadAllBytes((Join-Path $ProjectRoot $entry.path));$productBefore[$entry.path]=Get-PresentationHash $bytes;Write-Copy $mutationRoot $entry.path $bytes
        $target=Get-PresentationPath $mutationRoot $entry.path;$original=Get-PresentationHash $bytes
        $result=Mutation 'Apply' $entry.id
        Check ($entry.id+'.ApplyTemporaryCopy') ($mutationExit -eq 0 -and $result.Mode -ceq $entry.id -and (Get-FileHash -LiteralPath $target).Hash -cne $original)
        $mutated=[IO.File]::ReadAllBytes($target)
        $result=Mutation 'Apply' $entry.id;Check ($entry.id+'.RejectSecondApply') ($mutationExit -eq 1 -and (Get-FileHash -LiteralPath $target).Hash -ceq (Get-PresentationHash $mutated))
        $result=Mutation 'Restore';Check ($entry.id+'.ExactByteRestore') ($mutationExit -eq 0 -and $result.RestoredExactBytes -eq $true -and (Get-FileHash -LiteralPath $target).Hash -ceq $original)
        $null=Mutation 'Apply' $entry.id;[IO.File]::AppendAllText($target,"`n// user edit",$utf8);$edited=(Get-FileHash -LiteralPath $target).Hash
        $result=Mutation 'Restore';Check ($entry.id+'.PreserveInterveningEditAndBackup') ($mutationExit -eq 1 -and (Get-FileHash -LiteralPath $target).Hash -ceq $edited -and (Test-Path -LiteralPath (Join-Path $mutationRoot 'Library/MorakMorakFeatureMutation.json')))
        Write-Copy $mutationRoot $entry.path $mutated;$result=Mutation 'Restore';Check ($entry.id+'.RecoverAfterManualMerge') ($mutationExit -eq 0 -and (Get-FileHash -LiteralPath $target).Hash -ceq $original)
        $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot -Mutation $entry.id
        $code=$LASTEXITCODE;$analysis=($raw -join [Environment]::NewLine)|ConvertFrom-Json
        Check ($entry.id+'.StaticMutantTypeChecksOnly') ($code -eq 0 -and $analysis.Errors.Count -eq 0 -and (@($analysis.Warnings|Sort-Object) -join '|') -ceq ($baselineWarnings -join '|') -and $analysis.MutationAppliedInMemory -eq $true -and $analysis.NUnitExecuted -eq $false) @{Errors=$analysis.Errors;Warnings=$analysis.Warnings;BaselineWarnings=$baselineWarnings}
    }
    $entry=$manifest.mutations[0];$target=Get-PresentationPath $mutationRoot $entry.path
    $original=[IO.File]::ReadAllBytes($target)
    Write-Copy $mutationRoot $entry.path ($utf8.GetBytes('no anchor'));$result=Mutation 'Apply' $entry.id
    Check 'Mutation.MissingAnchorNeverOverwritesOrCreatesBackup' ($mutationExit -eq 1 -and [IO.File]::ReadAllText($target) -ceq 'no anchor' -and !(Test-Path -LiteralPath (Join-Path $mutationRoot 'Library/MorakMorakFeatureMutation.json')))
    Write-Copy $mutationRoot $entry.path ($utf8.GetBytes(($utf8.GetString($original))+"`n"+$entry.from));$result=Mutation 'Apply' $entry.id
    Check 'Mutation.DuplicateAnchorRejected' ($mutationExit -eq 1 -and !(Test-Path -LiteralPath (Join-Path $mutationRoot 'Library/MorakMorakFeatureMutation.json')))
    Write-Copy $mutationRoot $entry.path $original
    Write-Copy $mutationRoot 'Library/MorakMorakPolicyMutation.json' ($utf8.GetBytes('{}'));$result=Mutation 'Apply' $entry.id
    Check 'Mutation.PolicyOverlapRejected' ($mutationExit -eq 1 -and (Get-FileHash -LiteralPath $target).Hash -ceq (Get-PresentationHash $original))
    Remove-Item -LiteralPath (Get-PresentationPath $mutationRoot 'Library/MorakMorakPolicyMutation.json')
    $result=Mutation 'Inspect';Check 'Mutation.FinalStateNone' ($mutationExit -eq 0 -and $result.Mode -ceq 'None' -and !$result.BackupExists)
    foreach($path in $productBefore.Keys){Check ('ProductSourcePreserved.'+[IO.Path]::GetFileName($path)) ((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $path)).Hash -ceq $productBefore[$path])}
} catch {$errors.Add('ToolFailure: '+$_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($temporary);$allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'PresentationToolsFixtures-*'){throw 'Unsafe presentation fixture cleanup'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
[pscustomobject]@{Cases=$results.Count;Passed=@($results|Where-Object Passed).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());NUnitExecuted=$false;Scope='Non-Scene temporary package/source fixtures and in-memory metadata type checks only. No product mutations, C# execution, Unity/compiler/Test Runner/build.'}|ConvertTo-Json -Depth 9
if($errors.Count){exit 1}
