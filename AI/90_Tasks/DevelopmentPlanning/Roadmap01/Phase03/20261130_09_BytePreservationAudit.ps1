param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
# Extract only explicit non-Scene paths from the real index; never update the index here.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new()
function Read-Json([string]$Root,[string]$Path){[IO.File]::ReadAllText((Join-Path $Root $Path))|ConvertFrom-Json}
function Hash([string]$Root,[string]$Path){(Get-FileHash -LiteralPath (Join-Path $Root $Path)).Hash}
$temporary=Join-Path $ProjectRoot ('.utmp/BytePreservation-'+[Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($temporary)
$cases=@()
Push-Location $ProjectRoot
try {
    $all=@(& git ls-files)
    if($LASTEXITCODE -ne 0){throw 'Index inventory failed'}
    $files=@($all|Where-Object {$_ -notmatch '\.(unity|scenetemplate)(\.meta)?$|(^|/)(EditorBuildSettings|BuildProfiles|SceneTemplateSettings|EditorSceneManagerSettings)\.'})
    if('.gitattributes' -notin $files){throw 'Byte preservation attributes must be staged first'}
    $map=Read-Json $ProjectRoot ($folder+'20261130_08_ArtifactRetention.json')
    $excluded=@($map.DetailedReports|ForEach-Object {$_.Original.Path})+@($map.RetiredPackage.Files|ForEach-Object Path)
    if(@($excluded|Where-Object {$_ -in $all}).Count){throw 'Excluded artifact reappeared in index'}
    foreach($mode in @('true','false')){
        $copyRoot=Join-Path $temporary ('autocrlf-'+$mode)
        [void][IO.Directory]::CreateDirectory($copyRoot)
        $prefix=$copyRoot.Replace('\','/')+'/'
        for($i=0;$i -lt $files.Count;$i+=30){
            $batch=@($files[$i..([Math]::Min($i+29,$files.Count-1))])
            $raw=@(& git -c "core.autocrlf=$mode" checkout-index "--prefix=$prefix" -- $batch 2>&1)
            if($LASTEXITCODE -ne 0){throw (($raw|Select-Object -First 5)-join [Environment]::NewLine)}
        }
        $copyMap=Read-Json $copyRoot ($folder+'20261130_08_ArtifactRetention.json')
        $summaryChanges=@($copyMap.DetailedReports|Where-Object {(Hash $copyRoot $_.SummaryPath) -cne $_.SummarySHA256}|ForEach-Object SummaryPath)
        $historyChanges=@($copyMap.PreservedHistoricalRecords|Where-Object {(Hash $copyRoot $_.Path) -cne $_.SHA256}|ForEach-Object Path)
        $baseline=Read-Json $copyRoot ($folder+'20261130_05_Step09AuthoringFixAudit.json')
        $changes=[ordered]@{}
        foreach($group in @('SourceHashes','ToolHashes','Inputs')){
            $changes[$group]=@($baseline.$group|Where-Object {(Hash $copyRoot $_.Path) -cne $_.SHA256}|ForEach-Object Path)
        }
        $e=Read-Json $copyRoot ($folder+'20261130_04_Step09Evidence.json')
        $reportChanges=@($e.UserReports|Where-Object {(Hash $copyRoot ($folder+$_.File)) -cne $_.SHA256}|ForEach-Object File)
        $pointer=[IO.File]::ReadAllText((Join-Path $copyRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
        $package='Assets/MorakMorak/Generated/Presentation/'+$pointer
        if($package -cne $copyMap.ActivePackage.Path -or (Hash $copyRoot ($package+'/manifest.json')) -cne $copyMap.ActivePackage.ManifestSHA256){$errors.Add('Active package changed: '+$mode)}
        $manifest=Read-Json $copyRoot ($package+'/manifest.json')
        $payloadChanges=@($manifest.entries|Where-Object {(Hash $copyRoot ($package+'/'+$_.payloadPath)) -cne $_.payloadSha256}|ForEach-Object payloadPath)
        if($summaryChanges.Count -or $historyChanges.Count -or $reportChanges.Count -or $payloadChanges.Count -or $changes.SourceHashes.Count -or $changes.ToolHashes.Count -or $changes.Inputs.Count){$errors.Add('Checkout fingerprints differ: '+$mode)}
        $checks=@()
        foreach($name in @('StaticProject','RuleDocuments','Architecture','PresentationPackage')){
            $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $copyRoot ('Tools/Validation/Test-'+$name+'.ps1')) -ProjectRoot $copyRoot
            $code=$LASTEXITCODE;$r=($raw -join [Environment]::NewLine)|ConvertFrom-Json
            $checks += [pscustomobject]@{Check=$name;ExitCode=$code;Errors=$r.Errors}
            if($code -ne 0 -or @($r.Errors).Count){$errors.Add('Checkout static check failed: '+$mode+'/'+$name)}
        }
        $cases += [pscustomobject]@{CoreAutocrlf=$mode;ExtractedFiles=$files.Count;SceneRelatedFilesNotReadOrCreated=$all.Count-$files.Count;SummaryFilesChecked=@($copyMap.DetailedReports).Count;SummaryMismatches=$summaryChanges;HistoricalFilesChecked=@($copyMap.PreservedHistoricalRecords).Count;HistoricalMismatches=$historyChanges;SourcesChecked=@($baseline.SourceHashes).Count;ToolsChecked=@($baseline.ToolHashes).Count;InputsChecked=@($baseline.Inputs).Count;BaselineMismatches=$changes;UserReportsChecked=@($e.UserReports).Count;UserReportMismatches=$reportChanges;PayloadsChecked=@($manifest.entries).Count;PayloadMismatches=$payloadChanges;StaticChecks=$checks}
    }
} finally {Pop-Location}
$result=[ordered]@{Date='2026-11-30';Task='Roadmap01.Phase03.BytePreservation';Status=$(if($errors.Count){'Failed'}else{'Passed'});CheckoutCases=$cases;ExcludedArtifactsNotIndexed=$excluded.Count;PreservationPolicy='.gitattributes pins original LF/CRLF checkout endings for hashed source/data/tools and disables conversion for Phase03 evidence. Original byte hashes are preserved; no historical digest rewrites.';UnityExecutedByAI=$false;BuildExecutedByAI=$false;NUnitExecutedByAI=$false;SceneOperationsByAI=$false;Errors=@($errors.ToArray())}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_09_BytePreservationAudit.json'),($result|ConvertTo-Json -Depth 12)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;CheckoutCases=$cases.Count;ExcludedArtifactsNotIndexed=$excluded.Count;Errors=$result.Errors}|ConvertTo-Json -Depth 5
if($errors.Count){exit 1}
