param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$folder='AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/'
$errors=[Collections.Generic.List[string]]::new();$checks=[Collections.Generic.List[object]]::new()
$baseline=[IO.File]::ReadAllText((Join-Path $ProjectRoot ($folder+'20261130_03_Step08Audit.json')))|ConvertFrom-Json
$fullPath=Join-Path $ProjectRoot ($folder+'20261130_03_Step08StaticValidationSummary.json')
$full=[IO.File]::ReadAllText($fullPath)|ConvertFrom-Json
$sourceChanges=@();$toolChanges=@();$inputChanges=@();$added=@();$known=0;$inspect=$null;$analysis=$null;$inventory=$null
try {
    $sourceChanges=@($baseline.SourceHashes|Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256}|ForEach-Object Path)
    $toolChanges=@($baseline.ToolHashes|Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256}|ForEach-Object Path)
    $inputChanges=@($baseline.Inputs|Where-Object {(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $_.Path)).Hash -cne $_.SHA256}|ForEach-Object Path)
    $old=@($baseline.SourceHashes|ForEach-Object Path)
    $sources=@(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets/MorakMorak') -Recurse -File -Filter '*.cs')
    $added=@($sources|ForEach-Object {$_.FullName.Substring($ProjectRoot.Length+1).Replace('\','/')}|Where-Object {$_ -notin $old})
    if($sourceChanges.Count -or $toolChanges.Count -or $inputChanges.Count -or $added.Count -or $sources.Count -ne $old.Count){$errors.Add('Step 8 source/tool/input baseline changed; refresh evidence before accepting old verification')}
    $name=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'))
    $package='Assets/MorakMorak/Generated/Presentation/'+$name
    if($name -cnotmatch '\Apackage-[a-f0-9]{16}\z' -or $package -cne $baseline.Package){throw 'Presentation package pointer changed'}
    $manifestPath=Join-Path $ProjectRoot ($package+'/manifest.json')
    if((Get-FileHash -LiteralPath $manifestPath).Hash -cne $baseline.ManifestSHA256){throw 'Presentation manifest changed'}
    $manifest=[IO.File]::ReadAllText($manifestPath)|ConvertFrom-Json
    foreach($entry in $manifest.entries){if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot ($package+'/'+$entry.payloadPath))).Hash -cne $entry.payloadSha256){$errors.Add('Generated payload changed: '+$entry.payloadPath)}}
    if($full.Status -cne 'KnownFindingsOnly' -or $full.NewFindingCount -ne 0 -or $full.KnownFindingCount -ne 6 -or $full.Checks.Count -ne 16){$errors.Add('Unexpected Step 8 aggregate evidence')}
    foreach($check in @('StaticProject','ProjectBaseline','RuleDocuments','Architecture','CSharpAnalysis','Phase02Contracts','PresentationPackage')){
        $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot
        $code=$LASTEXITCODE;$report=($raw -join [Environment]::NewLine)|ConvertFrom-Json
        $accepted=$code -eq 0 -and $report.Errors -is [array] -and $report.Errors.Count -eq 0
        if($check -ceq 'ProjectBaseline' -and $code -eq 1){
            $prior=@($full.Checks|Where-Object Check -ceq 'ProjectBaseline')[0].Report.Errors
            $accepted=$report.Errors.Count -eq 6 -and @($report.Errors|Where-Object {$prior -cnotcontains $_}).Count -eq 0
            if($accepted){$known=$report.Errors.Count}
        }
        if(!$accepted){$errors.Add('Current readiness check failed: '+$check)}
        if($check -ceq 'CSharpAnalysis'){$analysis=$report;if($report.Warnings.Count -ne 0){$errors.Add('Current static CSharp warnings require review')}}
        if($check -ceq 'Phase02Contracts'){$inventory=$report}
        $checks.Add([pscustomobject]@{Check=$check;ExitCode=$code;Accepted=$accepted;Errors=$report.Errors;Scope=$report.Scope})
    }
    $raw=& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectRoot 'Tools/Validation/Invoke-FeatureMutation.ps1') -ProjectRoot $ProjectRoot -Mode Inspect
    $code=$LASTEXITCODE;$inspect=($raw -join [Environment]::NewLine)|ConvertFrom-Json
    if($code -ne 0 -or $inspect.Mode -cne 'None' -or $inspect.BackupExists -or (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Library/MorakMorakPolicyMutation.json'))){$errors.Add('Expected mutation state None without backups')}
    if($inventory.TotalPlannedCases -ne 1085 -or $inventory.Methods.Count -ne 302 -or $analysis.Sources -ne 135){$errors.Add('Current planned NUnit/source inventory changed')}
} catch {$errors.Add($_.Exception.Message)}
[pscustomobject]@{
    Date='2026-11-30';Task='Roadmap01.Phase03.Step09';Status=$(if($errors.Count){'PreflightFailed'}else{'AwaitingUserEvidence'})
    StaticReadiness=$(if($errors.Count){'Failed'}elseif($known){'KnownFindingsOnly'}else{'Passed'})
    SourceChangesFromStep08=$sourceChanges;AddedCSharpSources=$added;ToolChangesFromStep08=$toolChanges;InputChangesFromStep08=$inputChanges
    Sources=$analysis.Sources;CSharpErrors=$analysis.Errors;CSharpWarnings=$analysis.Warnings
    PlannedNUnitCases=$inventory.TotalPlannedCases;PlannedTestMethods=$inventory.Methods.Count
    ProjectDeclaredVersion=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'ProjectSettings/ProjectVersion.txt')).Trim()
    ActualUserUnityVersion=$null;ActualDiscovered=$null;ActualExecuted=$null
    Checks=@($checks.ToArray());KnownFindingsObserved=$known;MutationState=$inspect.Mode
    ReusedFullStaticReport='20261130_03_Step08StaticValidationSummary.json';ReusedFullStaticReportSHA256=(Get-FileHash -LiteralPath $fullPath).Hash
    ReusedFullStaticStatus=$full.Status;ReusedFullStaticChecks=$full.Checks.Count;ReusedFullStaticNewFindings=$full.NewFindingCount;ReusedFullStaticKnownFindings=$full.KnownFindingCount
    SourceHashes=$baseline.SourceHashes;ToolHashes=$baseline.ToolHashes;Inputs=$baseline.Inputs;Package=$baseline.Package;ManifestSHA256=$baseline.ManifestSHA256
    FullHostFixturesRepeated=$false;UnityExecutedByAI=$false;BuildExecutedByAI=$false;NUnitExecutedByAI=$false;ProductMutationAppliedByAI=$false;SceneOperationsByAI=$false
    Step09Complete=$false;Scope='Current static preflight and unchanged Step 8 evidence comparison only. Unity/NUnit/GUI/mutation assertion evidence must come from the user.'
    Errors=@($errors.ToArray())
}|ConvertTo-Json -Depth 12
if($errors.Count){exit 1}
