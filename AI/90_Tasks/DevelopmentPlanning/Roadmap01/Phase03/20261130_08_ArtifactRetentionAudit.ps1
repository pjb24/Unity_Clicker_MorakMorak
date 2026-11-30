param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
# Read-only retention verification. Output only this maintenance audit; no historical JSON rewrite.
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new()
function Read-Json([string]$Path){[IO.File]::ReadAllText((Join-Path $ProjectRoot $Path))|ConvertFrom-Json}
function Hash([string]$Path){(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $Path)).Hash}
$map=Read-Json ($folder+'20261130_08_ArtifactRetention.json')
if($map.SchemaVersion -ne 1 -or @($map.DetailedReports).Count -ne 9){throw 'Unexpected retention mapping'}
$localRawCompared=0
foreach($entry in $map.DetailedReports){
    $summary=Read-Json $entry.SummaryPath
    if((Hash $entry.SummaryPath) -cne $entry.SummarySHA256 -or $summary.OriginalReport.SHA256 -cne $entry.Original.SHA256 -or $summary.OriginalReport.Bytes -ne $entry.Original.Bytes){$errors.Add('Summary provenance mismatch: '+$entry.SummaryPath)}
    foreach($name in @('Status','ExitCode','NewFindingCount','KnownFindingCount')){if($summary.$name -cne $entry.$name){$errors.Add('Changed summary outcome: '+$entry.SummaryPath+'/'+$name)}}
    if(@($summary.Checks).Count -ne $entry.Checks){$errors.Add('Missing checks: '+$entry.SummaryPath)}
    if(Test-Path -LiteralPath (Join-Path $ProjectRoot $entry.Original.Path)){$errors.Add('Excluded detailed report still at original path')}
    $rawPath=Join-Path $ProjectRoot $entry.Original.LocalArchive
    if(Test-Path -LiteralPath $rawPath){
        if((Get-FileHash -LiteralPath $rawPath).Hash -cne $entry.Original.SHA256){$errors.Add('Local raw report hash changed')}
        $raw=[IO.File]::ReadAllText($rawPath)|ConvertFrom-Json
        if(@($raw.Checks).Count -ne @($summary.Checks).Count){$errors.Add('Raw/summary check count mismatch')}
        foreach($check in $raw.Checks){
            $match=@($summary.Checks|Where-Object Check -ceq $check.Check)
            if($match.Count -ne 1 -or $match[0].ExitCode -ne $check.ExitCode){$errors.Add('Raw/summary check identity mismatch');continue}
            foreach($prop in $match[0].Report.PSObject.Properties){
                if(($prop.Value|ConvertTo-Json -Depth 8 -Compress) -cne ($check.Report.($prop.Name)|ConvertTo-Json -Depth 8 -Compress)){$errors.Add('Raw/summary report value mismatch: '+$check.Check+'/'+$prop.Name)}
            }
        }
        $localRawCompared++
    }
}
foreach($entry in $map.PreservedHistoricalRecords){if((Hash $entry.Path) -cne $entry.SHA256){$errors.Add('Historical JSON changed: '+$entry.Path)}}
$baseline=Read-Json ($folder+'20261130_05_Step09AuthoringFixAudit.json')
foreach($group in @('SourceHashes','ToolHashes','Inputs')){foreach($entry in $baseline.$group){if((Hash $entry.Path) -cne $entry.SHA256){$errors.Add('Baseline changed: '+$entry.Path)}}}
if(Test-Path -LiteralPath (Join-Path $ProjectRoot $map.RetiredPackage.Path)){$errors.Add('Retired package still in Assets')}
if(Test-Path -LiteralPath (Join-Path $ProjectRoot ($map.RetiredPackage.Path+'.meta'))){$errors.Add('Retired package metadata still in Assets')}
$localPackageCompared=0
foreach($entry in $map.RetiredPackage.Files){
    $local=$entry.Path.Replace($map.RetiredPackage.Path,$map.RetiredPackage.LocalArchive)
    if(Test-Path -LiteralPath (Join-Path $ProjectRoot $local)){
        if((Hash $local) -cne $entry.SHA256){$errors.Add('Local retired package changed: '+$local)}
        $localPackageCompared++
    }
}
$pointer=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
if(('Assets/MorakMorak/Generated/Presentation/'+$pointer) -cne $map.ActivePackage.Path){$errors.Add('Current pointer changed')}
if((Hash ($map.ActivePackage.Path+'/manifest.json')) -cne $map.ActivePackage.ManifestSHA256){$errors.Add('Active manifest changed')}
$manifest=Read-Json ($map.ActivePackage.Path+'/manifest.json')
foreach($entry in $manifest.entries){if((Hash ($map.ActivePackage.Path+'/'+$entry.payloadPath)) -cne $entry.payloadSha256){$errors.Add('Active payload mismatch')}}
$checks=@()
$outputPath=Join-Path $PSScriptRoot '20261130_08_ArtifactRetentionAudit.json'
if(-not(Test-Path -LiteralPath $outputPath)){[IO.File]::WriteAllText($outputPath,'{"Status":"PendingChecks"}',[Text.UTF8Encoding]::new($false))}
foreach($name in @('StaticProject','RuleDocuments','Architecture','PresentationPackage','ProjectBaseline')){
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot ('Tools/Validation/Test-'+$name+'.ps1')) -ProjectRoot $ProjectRoot
    $code=$LASTEXITCODE;$r=($raw -join [Environment]::NewLine)|ConvertFrom-Json
    $checks += [pscustomobject]@{Check=$name;ExitCode=$code;Report=$r}
    if($name -ceq 'ProjectBaseline'){
        $registry=Read-Json 'Tools/Validation/KnownFindings.json'
        $known=@($registry.findings|ForEach-Object message)
        $normalized=@($r.Errors|ForEach-Object {$_.Replace(($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar),'').Replace('\','/')})
        if($code -ne 1 -or $normalized.Count -ne 6 -or @($normalized|Where-Object {$_ -cnotin $known}).Count){$errors.Add('Unexpected baseline finding/status')}
    }elseif($code -ne 0 -or @($r.Errors).Count){$errors.Add('Static check failed: '+$name)}
}
$result=[ordered]@{Date='2026-11-30';Task='Roadmap01.Phase03.ArtifactRetention';Status=$(if($errors.Count){'Failed'}else{'Completed_KnownFindingsOnly'});RawReportCount=9;RawBytes=($map.DetailedReports|ForEach-Object {$_.Original.Bytes}|Measure-Object -Sum).Sum;SummaryBytes=($map.DetailedReports|Measure-Object SummaryBytes -Sum).Sum;LocalRawReportsCompared=$localRawCompared;LocalRetiredPackageFilesCompared=$localPackageCompared;HistoricalJsonPreserved=@($map.PreservedHistoricalRecords).Count;RetiredPackageFiles=@($map.RetiredPackage.Files).Count;ActivePackage=$map.ActivePackage.Path;SourceCount=@($baseline.SourceHashes).Count;CurrentStaticChecks=$checks;ExistingGuidFindings=6;UnityExecutedByAI=$false;NUnitExecutedByAI=$false;SceneOperationsByAI=$false;BuildExecutedByAI=$false;Errors=@($errors.ToArray())}
[IO.File]::WriteAllText($outputPath,($result|ConvertTo-Json -Depth 12)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;LocalRawReportsCompared=$localRawCompared;HistoricalJsonPreserved=$result.HistoricalJsonPreserved;StaticChecks=$checks.Count;Errors=$result.Errors}|ConvertTo-Json -Depth 5
if($errors.Count){exit 1}
