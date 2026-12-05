param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$fixtureRoot=Join-Path $ProjectRoot ('.utmp/FeaturePreparationFixtures-'+[Guid]::NewGuid().ToString('N'))
$results=[Collections.Generic.List[object]]::new(); $errors=[Collections.Generic.List[string]]::new()
$utf8=[Text.UTF8Encoding]::new($false)
function Write-Fixture([string]$Relative,[string]$Text) {
    $file=Join-Path $fixtureRoot $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)) | Out-Null
    [IO.File]::WriteAllText($file,$Text,$utf8)
}
function Check([string]$Name,[bool]$Passed) {
    $results.Add([pscustomobject]@{Name=$Name;Passed=$Passed})
    if (!$Passed) {$errors.Add('Preparation fixture failed: '+$Name)}
}
function Run-Configuration([string]$Name,[string]$Text,[string]$Code='', [string]$Field='') {
    $relative='Assets/MorakMorak/Configuration/Case.json'
    Write-Fixture $relative $Text
    $before=(Get-FileHash -LiteralPath (Join-Path $fixtureRoot $relative)).Hash
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-FeatureConfiguration.ps1') -ProjectRoot $fixtureRoot
    $exit=$LASTEXITCODE; $report=($raw -join "`n") | ConvertFrom-Json
    $actual=if($report.Errors.Count){$report.Errors[0].Code}else{''}
    $actualField=if($report.Errors.Count){$report.Errors[0].Field}else{''}
    Check $Name ($exit -eq $(if($Code){1}else{0}) -and $actual -ceq $Code -and (!$Field -or $actualField -ceq $Field) -and $before -ceq (Get-FileHash -LiteralPath (Join-Path $fixtureRoot $relative)).Hash)
}
function Run-Mutation([string]$Mode,[string]$Id='') {
    $arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'Invoke-FeatureMutation.ps1'),'-ProjectRoot',$fixtureRoot,'-Mode',$Mode)
    if ($Id) {$arguments+=@('-Mutation',$Id)}
    $raw=& powershell @arguments
    $script:mutationExit=$LASTEXITCODE
    return (($raw -join "`n") | ConvertFrom-Json)
}
try {
    foreach ($relative in @('AI/00_Project/IDENTIFIER_POLICY.json','Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs')) {Write-Fixture $relative ([IO.File]::ReadAllText((Join-Path $ProjectRoot $relative)))}
    Write-Fixture 'Assets/MorakMorak/Configuration/FeatureDependencies.json' '{}'
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-FeatureConfiguration.ps1') -ProjectRoot $fixtureRoot
    $report=($raw -join "`n") | ConvertFrom-Json
    Check 'NoDefinitionIsReportedHonestly' ($LASTEXITCODE -eq 0 -and $report.Status -ceq 'NoProductDefinitions' -and $report.DefinitionFiles -eq 0)
    $valid='{"definitionSchema":1,"gameId":"game-0001","contentRevision":1,"themeId":"theme-0001","featureFlags":[{"id":"feature-0005","requested":false},{"id":"feature-0007","requested":true}],"contents":[]}'
    Run-Configuration 'SparseParentOffChildOnAccepted' $valid
    Run-Configuration 'UnknownFeature' ($valid.Replace('feature-0005','feature-9999')) 'UnknownFeature' 'definition.featureFlags[0].id'
    Run-Configuration 'FoundationOff' ($valid.Replace('feature-0005','feature-0001')) 'RequiredFoundationDisabled' 'definition.featureFlags[0].requested'
    Run-Configuration 'DuplicateFeature' ($valid.Replace('feature-0007','feature-0005')) 'DuplicateFeature' 'definition.featureFlags[1].id'
    Run-Configuration 'NonBoolean' ($valid.Replace('false','0')) 'InvalidShape' 'definition.featureFlags[0].requested'
    Run-Configuration 'RevisionZero' ($valid.Replace('contentRevision":1','contentRevision":0')) 'InvalidVersion' 'definition.contentRevision'
    Run-Configuration 'RevisionFraction' ($valid.Replace('contentRevision":1','contentRevision":1.5')) 'InvalidVersion' 'definition.contentRevision'
    Run-Configuration 'UnsupportedSchema' ($valid.Replace('definitionSchema":1','definitionSchema":2')) 'UnsupportedDefinitionSchema' 'definition.definitionSchema'
    Run-Configuration 'UnknownField' ($valid.Replace('"contents":[]','"contents":[],"extra":1')) 'UnknownConfigurationField' 'definition.extra'
    Run-Configuration 'DuplicateJsonProperty' ($valid.Replace('"gameId":','"gameId":"game-0002","gameId":')) 'DuplicateJsonProperty'
    Run-Configuration 'EscapedDuplicateProperty' ($valid.Replace('"gameId":','"game\u0049d":"game-0002","gameId":')) 'DuplicateJsonProperty'
    Run-Configuration 'UnknownTheme' ($valid.Replace('theme-0001','theme-9999')) 'UnknownTheme' 'definition.themeId'
    Run-Configuration 'WrongIdKind' ($valid.Replace('game-0001','item-0001')) 'InvalidIdentifier' 'definition.gameId'
    Run-Configuration 'MalformedJson' '{' 'InvalidJson'
    Run-Configuration 'TrailingJson' ($valid+' false') 'InvalidJson'
    Run-Configuration 'NullShape' 'null' 'InvalidShape' 'definition'
    Run-Configuration 'ArrayRootIsNotDefinition' ('['+$valid+']') 'InvalidShape' 'definition'
    $contents='[{"id":"resource-0001","references":[{"id":"item-0001","expectedKind":"item"}]},{"id":"item-0001","references":[]}]'
    $withContents=$valid.Replace('"contents":[]','"contents":'+$contents)
    Run-Configuration 'TypedContentReferenceAccepted' $withContents
    Run-Configuration 'UnknownContentReference' ($withContents.Replace('"id":"item-0001","expectedKind"','"id":"item-9999","expectedKind"')) 'UnknownContentReference'
    Run-Configuration 'WrongReferenceKind' ($withContents.Replace('"expectedKind":"item"','"expectedKind":"resource"')) 'ReferenceKindMismatch'
    Run-Configuration 'DuplicateContentId' ($withContents.Replace('"id":"item-0001","references":[]','"id":"resource-0001","references":[]')) 'DuplicateContent'
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-FeatureConfiguration.ps1') -ProjectRoot $fixtureRoot -DefinitionPath 'missing.json'
    $report=($raw -join "`n") | ConvertFrom-Json
    Check 'MissingInputCannotPass' ($LASTEXITCODE -eq 1 -and $report.Errors[0].Code -ceq 'ConfigurationInputOrToolFailure')
    Run-Configuration 'MissingField' ($valid.Replace(',"themeId":"theme-0001"','')) 'MissingField' 'definition.themeId'
    Run-Configuration 'FlagsObjectInsteadOfArray' ($valid.Replace('"featureFlags":[{"id":"feature-0005","requested":false},{"id":"feature-0007","requested":true}]','"featureFlags":{}')) 'InvalidShape' 'definition.featureFlags'
    $supportPath='Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs'
    $supportOriginal=[IO.File]::ReadAllText((Join-Path $fixtureRoot $supportPath))
    Write-Fixture $supportPath ($supportOriginal.Replace('FeatureSupportInput(2, false','FeatureSupportInput(3, false'))
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-FeatureConfiguration.ps1') -ProjectRoot $fixtureRoot
    $report=($raw -join "`n") | ConvertFrom-Json
    Check 'ChangedProductSupportRequiresReview' ($LASTEXITCODE -eq 1 -and $report.Errors[0].Code -ceq 'ProductSupportStaticReviewRequired')
    Write-Fixture $supportPath $supportOriginal
    $casePath=Join-Path $fixtureRoot 'Assets/MorakMorak/Configuration/Case.json'
    [IO.File]::WriteAllBytes($casePath,[byte[]]@(255,254,255))
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-FeatureConfiguration.ps1') -ProjectRoot $fixtureRoot
    $report=($raw -join "`n") | ConvertFrom-Json
    Check 'InvalidUtf8IsNotSilentlyReplaced' ($LASTEXITCODE -eq 1 -and $report.Errors[0].Code -ceq 'InvalidConfigurationEncoding')
    $manifest=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Phase02Verification.json')) | ConvertFrom-Json
    foreach ($entry in $manifest.mutations) {
        $source=[IO.File]::ReadAllText((Join-Path $ProjectRoot $entry.path))
        Write-Fixture $entry.path $source
        $target=Join-Path $fixtureRoot $entry.path; $original=(Get-FileHash -LiteralPath $target).Hash
        $result=Run-Mutation 'Apply' $entry.id
        Check ($entry.id+'ApplyInTemporaryCopy') ($mutationExit -eq 0 -and $result.Mode -ceq $entry.id -and (Get-FileHash -LiteralPath $target).Hash -cne $original)
        $result=Run-Mutation 'Apply' $entry.id
        Check ($entry.id+'RejectSecondApply') ($mutationExit -eq 1)
        $result=Run-Mutation 'Restore'
        Check ($entry.id+'ExactByteRestore') ($mutationExit -eq 0 -and (Get-FileHash -LiteralPath $target).Hash -ceq $original)
    }
    $entry=$manifest.mutations[0]; $target=Join-Path $fixtureRoot $entry.path
    $null=Run-Mutation 'Apply' $entry.id
    [IO.File]::AppendAllText($target,"`n// intervening user edit",$utf8); $edited=(Get-FileHash -LiteralPath $target).Hash
    $result=Run-Mutation 'Restore'
    Check 'RestoreRefusesInterveningEditsAndKeepsBackup' ($mutationExit -eq 1 -and (Get-FileHash -LiteralPath $target).Hash -ceq $edited -and (Test-Path -LiteralPath (Join-Path $fixtureRoot 'Library/MorakMorakFeatureMutation.json')))
    $original=[IO.File]::ReadAllText((Join-Path $ProjectRoot $entry.path)); Write-Fixture $entry.path $original
    $null=Run-Mutation 'Restore'
    Write-Fixture $entry.path 'anchor absent'
    $result=Run-Mutation 'Apply' $entry.id
    Check 'ChangedAnchorDoesNotCreateBackupOrOverwrite' ($mutationExit -eq 1 -and [IO.File]::ReadAllText($target) -ceq 'anchor absent' -and !(Test-Path -LiteralPath (Join-Path $fixtureRoot 'Library/MorakMorakFeatureMutation.json')))
    $result=Run-Mutation 'Inspect'
    Check 'FinalTemporaryMutationStateNone' ($mutationExit -eq 0 -and $result.Mode -ceq 'None')
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'FeatureMutation.BackendFixtures.ps1') -ProjectRoot $ProjectRoot)
    $backendExit=$LASTEXITCODE; $backend=($raw -join "`n") | ConvertFrom-Json
    foreach ($case in $backend.Results) {Check ('Phase2Backend.'+$case.Name) ([bool]$case.Passed)}
    Check 'Phase2BackendCompletedWithoutErrors' ($backendExit -eq 0 -and $backend.Cases -gt 0 -and $backend.Errors.Count -eq 0)
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'FeatureMutation.RegisteredFixtures.ps1') -ProjectRoot $ProjectRoot)
    $registeredExit=$LASTEXITCODE; $registered=($raw -join "`n")|ConvertFrom-Json
    foreach ($case in $registered.Results) {Check ('Registered.'+$case.Name) ([bool]$case.Passed)}
    Check 'RegisteredCopiesCompletedWithoutErrors' ($registeredExit -eq 0 -and $registered.Errors.Count -eq 0)
} catch {$errors.Add('ToolFailure: '+$_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($fixtureRoot)
    $allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'FeaturePreparationFixtures-*') {throw 'Unsafe fixture cleanup target'}
    if (Test-Path -LiteralPath $resolved) {Remove-Item -LiteralPath $resolved -Recurse -Force}
}
[pscustomobject]@{Cases=$results.Count;Passed=@($results | Where-Object Passed).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());Scope='Host CLI/data and source-edit/restore fixtures in validated temporary copies only. No product source edits, C# execution, Unity, Test Runner or build.'} | ConvertTo-Json -Depth 6
if ($errors.Count) {exit 1}
