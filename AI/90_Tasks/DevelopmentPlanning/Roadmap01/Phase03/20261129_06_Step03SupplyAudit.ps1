param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$taskFolder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new(); $cases=[Collections.Generic.List[object]]::new()
. (Join-Path $ProjectRoot 'Tools/Validation/PresentationPackage.Validation.ps1')
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($taskFolder+'20261129_05_Step02ThemeContractsAudit.json'))) | ConvertFrom-Json
$allowed=@('Assets/MorakMorak/Runtime/Infrastructure/ConfigurationJsonCodec.cs','Assets/MorakMorak/Runtime/Core/ThemeValidationLimits.cs','Assets/MorakMorak/Runtime/Core/ThemeValueReader.cs')
$changed=@($baseline.SourceHashes | Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256} | ForEach-Object Path)
foreach($path in $changed){if($path -notin $allowed){$errors.Add('Unexpected existing C# change: '+$path)}}
$sourceHashes=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object {[pscustomobject]@{Path=$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/');SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}})
$pointer='Assets/MorakMorak/Generated/Presentation/current-package.txt'
$packageName=[IO.File]::ReadAllText((Join-Path $ProjectRoot $pointer))
if($packageName -cnotmatch '\Apackage-[0-9a-f]{16}\z'){throw 'Invalid current package pointer'}
$packageRelative='Assets/MorakMorak/Generated/Presentation/'+$packageName
$packageBefore=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot ($packageRelative+'/manifest.json'))).Hash
$exportRaw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Export-PresentationPackage.ps1') -ProjectRoot $ProjectRoot
$exportExit=$LASTEXITCODE; $export=($exportRaw -join "`n") | ConvertFrom-Json
if($exportExit -ne 0 -or $export.Package -cne $packageRelative -or (Get-FileHash -LiteralPath (Join-Path $ProjectRoot ($packageRelative+'/manifest.json'))).Hash -cne $packageBefore){$errors.Add('Re-export was not deterministic and idempotent')}
$fixtureParent=Get-PresentationPath $ProjectRoot ('.utmp/PresentationPackageTests-'+[Guid]::NewGuid().ToString('N'))
$inputs=@(Get-PresentationInputs $ProjectRoot)
try {
    foreach($caseName in @('Normal','PayloadChanged','SourceChanged','MissingPayload','UnknownSource','UnlistedPayload','FutureSchema','ManifestOversized')) {
        $caseRoot=Join-Path $fixtureParent $caseName
        [IO.Directory]::CreateDirectory($caseRoot) | Out-Null
        foreach($inputRow in $inputs){
            $target=Get-PresentationPath $caseRoot $inputRow.sourcePath
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
            [IO.File]::WriteAllBytes($target,(Read-PresentationBytes $ProjectRoot $inputRow.sourcePath))
        }
        foreach($file in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot $packageRelative) -Recurse -File | Where-Object Extension -cne '.meta'){
            $relative=$file.FullName.Substring($ProjectRoot.Length+1).Replace('\','/')
            $target=Get-PresentationPath $caseRoot $relative
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
            [IO.File]::WriteAllBytes($target,[IO.File]::ReadAllBytes($file.FullName))
        }
        $target=Get-PresentationPath $caseRoot $pointer
        [IO.File]::WriteAllText($target,$packageName,[Text.UTF8Encoding]::new($false))
        $manifestPath=Get-PresentationPath $caseRoot ($packageRelative+'/manifest.json')
        switch($caseName){
            'PayloadChanged' {[IO.File]::AppendAllText((Get-PresentationPath $caseRoot ($packageRelative+'/graph.json')),' ')}
            'SourceChanged' {[IO.File]::AppendAllText((Get-PresentationPath $caseRoot 'Assets/MorakMorak/Authoring/DemoConfigurations/game-0001.json'),' ')}
            'MissingPayload' {[IO.File]::Delete((Get-PresentationPath $caseRoot ($packageRelative+'/graph.json')))}
            'UnknownSource' {[IO.File]::WriteAllText((Get-PresentationPath $caseRoot 'Assets/MorakMorak/Authoring/unclassified.json'),'{}')}
            'UnlistedPayload' {[IO.File]::WriteAllText((Get-PresentationPath $caseRoot ($packageRelative+'/extra.json')),'{}')}
            'FutureSchema' {$document=[IO.File]::ReadAllText($manifestPath) | ConvertFrom-Json; $document.packageSchema=2;[IO.File]::WriteAllText($manifestPath,($document | ConvertTo-Json -Depth 8))}
            'ManifestOversized' {[IO.File]::AppendAllText($manifestPath,(' '*262144))}
        }
        $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-PresentationPackage.ps1') -ProjectRoot $caseRoot
        $code=$LASTEXITCODE; $report=($raw -join "`n") | ConvertFrom-Json
        $expected=switch($caseName){'PayloadChanged'{'PresentationPayloadHashMismatch'}'SourceChanged'{'PresentationStaleSource'}'MissingPayload'{'graph.json'}'UnknownSource'{'UnclassifiedPresentationInput'}'UnlistedPayload'{'UnlistedPresentationPayload'}'FutureSchema'{'InvalidPresentationManifest'}'ManifestOversized'{'PresentationJsonBudgetExceeded'}default{''}}
        $passed=if($caseName -ceq 'Normal'){$code -eq 0 -and $report.Errors.Count -eq 0}else{$code -eq 1 -and (@($report.Errors) -join '|').Contains($expected)}
        $cases.Add([pscustomobject]@{Case=$caseName;ExitCode=$code;Passed=$passed;Errors=$report.Errors})
        if(!$passed){$errors.Add('Unexpected host fixture result: '+$caseName)}
    }
} finally {
    $resolved=[IO.Path]::GetFullPath($fixtureParent)
    $prefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'PresentationPackageTests-*'){throw 'Unsafe package fixture cleanup'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
$raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Test-Phase02Contracts.ps1') -ProjectRoot $ProjectRoot
$inventoryExit=$LASTEXITCODE; $inventory=($raw -join "`n") | ConvertFrom-Json
if($inventoryExit -ne 0){$errors.Add('NUnit static inventory failed')}
$full=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($taskFolder+'20261129_06_Step03StaticValidationSummary.json'))) | ConvertFrom-Json
if($full.Status -notin @('Passed','KnownFindingsOnly') -or $full.NewFindingCount -ne 0 -or $full.Checks.Count -ne 15){$errors.Add('Full static validation has new findings or missing checks')}
[pscustomobject]@{
    Date='2026-11-29';Task='Roadmap01.Phase03.Step03';Status=$(if($errors.Count){'Failed'}else{'CompletePrepared'})
    ChangedExistingCSharpSources=$changed;CurrentCSharpSources=$sourceHashes.Count;SourceHashes=$sourceHashes
    ActualAsmdefs=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.asmdef').Count
    ActualPackage=$packageRelative;SourceEntries=$inputs;ReExportExit=$exportExit;HostCases=@($cases.ToArray())
    Phase1PlannedCases=$inventory.Phase1PlannedCases;Phase2PlannedCases=$inventory.Phase2PlannedCases;Phase3PlannedCases=$inventory.Phase3PlannedCases;TotalPlannedCases=$inventory.TotalPlannedCases;TestMethods=$inventory.Methods.Count
    StaticStatus=$full.Status;StaticChecks=$full.Checks.Count;NewFindingCount=$full.NewFindingCount;KnownFindingCount=$full.KnownFindingCount
    NUnitExecutedByAI=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;SceneOperationsByAI=$false;ManualWorkRequiredNow=$false
    Scope='Supply/codec/asset-boundary written and static preparation. Actual Unity/native asset and NUnit execution is Step 9.';Errors=@($errors.ToArray())
} | ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
