param(
    [string]$ProjectRoot=(Join-Path $PSScriptRoot '../../../..'),
    [string]$BaselinePath=''
)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
Set-Location -LiteralPath $ProjectRoot
$errors=[Collections.Generic.List[string]]::new()
$phase1=Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase01'
$phase2=Join-Path $ProjectRoot 'AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02'
$step7=[IO.File]::ReadAllText((Join-Path $phase1 '20261130_17_Step07Audit.json'))|ConvertFrom-Json
$step8=[IO.File]::ReadAllText((Join-Path $phase1 '20261130_18_Step08Audit.json'))|ConvertFrom-Json
$completion=[IO.File]::ReadAllText((Join-Path $phase1 '20261130_19_Phase01CompletionAudit.json'))|ConvertFrom-Json
$plan=[IO.File]::ReadAllText((Join-Path $phase2 '20261130_20_Phase02PlanValidation.json'))|ConvertFrom-Json
function Confirm-Hash([string]$path,[string]$expected){
    if(-not(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected){$errors.Add('Original bytes differ: '+$path)}
}
foreach($entry in @($step7.Fingerprints)+@($completion.DefinitionHashes)){Confirm-Hash (Join-Path $ProjectRoot $entry.Path) $entry.SHA256}
Confirm-Hash (Join-Path $phase1 $step8.PreviousAudit) $step8.PreviousAuditSHA256
Confirm-Hash (Join-Path $phase1 $step8.UserReport) $step8.UserReportSHA256
Confirm-Hash (Join-Path $phase1 $completion.Step08Audit) $completion.Step08AuditSHA256
Confirm-Hash (Join-Path $phase1 '20261130_19_Phase01CompletionAudit.json') $plan.Phase01EvidenceSHA256
foreach($entry in $plan.PlanHashes){Confirm-Hash (Join-Path $phase2 $entry.Path) $entry.SHA256}
$staged=@(git diff --cached --name-only)
if($LASTEXITCODE -ne 0){throw 'Cannot read index'}
$allowedEdits=@('.gitattributes','Tools/Validation/README.md','AI/90_Tasks/README.md')
$beforeCount=$null
$intentionalEdits=@()
if($BaselinePath){
    $baseline=[IO.File]::ReadAllText([IO.Path]::GetFullPath($BaselinePath))|ConvertFrom-Json
    $beforeCount=$baseline.StagedCount
    foreach($entry in $baseline.Entries){
        if($entry.Path -notin $staged){$errors.Add('Original staged file removed: '+$entry.Path)}
        if((Get-FileHash -LiteralPath(Join-Path $ProjectRoot $entry.Path) -Algorithm SHA256).Hash -ne $entry.WorkingSHA256){
            $intentionalEdits += $entry.Path
            if($entry.Path -notin $allowedEdits){$errors.Add('Unexpected original working-file edit: '+$entry.Path)}
        }
    }
}
$indexAttributes=([string](git rev-parse ':.gitattributes')).Trim()
$workingAttributes=([string](git hash-object --no-filters .gitattributes)).Trim()
if($indexAttributes -ne $workingAttributes){$errors.Add('Stage .gitattributes before checkout simulation')}
function Get-FilteredHash([string]$path,[string]$setting){
    if($path -match '["\r\n]' -or $setting -notin @('true','false','input')){throw 'Unsupported Git argument'}
    $start=[Diagnostics.ProcessStartInfo]::new()
    $start.FileName='git'
    $start.Arguments='-c core.autocrlf='+$setting+' cat-file --filters ":'+$path+'"'
    $start.WorkingDirectory=$ProjectRoot
    $start.UseShellExecute=$false
    $start.RedirectStandardOutput=$true
    $start.RedirectStandardError=$true
    $process=[Diagnostics.Process]::Start($start)
    $buffer=[IO.MemoryStream]::new()
    $sha=[Security.Cryptography.SHA256]::Create()
    try{
        $process.StandardOutput.BaseStream.CopyTo($buffer)
        $message=$process.StandardError.ReadToEnd()
        $process.WaitForExit()
        if($process.ExitCode -ne 0){throw $message}
        return [BitConverter]::ToString($sha.ComputeHash($buffer.ToArray())).Replace('-','')
    }finally{$sha.Dispose();$buffer.Dispose();$process.Dispose()}
}
$targets=@(@($step7.Fingerprints|ForEach-Object Path)+@($completion.DefinitionHashes|ForEach-Object Path)+@($staged|Where-Object{$_ -like 'AI/90_Tasks/DevelopmentPlanning/Roadmap02/*'})+@('.gitattributes','AI/90_Tasks/Documentation/VersionControl/20261130_25_StagedCleanup.md','AI/90_Tasks/Documentation/VersionControl/20261130_25_StagedCleanupAudit.ps1')|Sort-Object -Unique)
$comparisons=0
foreach($path in $targets){
    if($path -match '(?i)\.unity(?:\.meta)?$'){throw 'Scene paths are outside this audit'}
    $original=(Get-FileHash -LiteralPath(Join-Path $ProjectRoot $path) -Algorithm SHA256).Hash
    foreach($setting in @('true','false','input')){
        if((Get-FilteredHash $path $setting) -ne $original){$errors.Add('Checkout bytes differ: autocrlf='+$setting+' '+$path)}
        $comparisons++
    }
}
$checks=@()
foreach($check in @('StaticProject','RuleDocuments','Architecture')){
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $ProjectRoot ('Tools/Validation/Test-'+$check+'.ps1')) -ProjectRoot $ProjectRoot)
    $code=$LASTEXITCODE
    $report=($raw -join "`n")|ConvertFrom-Json
    if($code -ne 0 -or @($report.Errors).Count -ne 0){$errors.Add('Document check failed: '+$check)}
    $checks += [pscustomobject]@{Check=$check;ExitCode=$code;Errors=@($report.Errors)}
}
$diffOutput=@(git diff --cached --check 2>&1)
$diffCode=$LASTEXITCODE
if($diffCode -ne 0){$errors.Add('Staged whitespace check failed; '+$diffOutput.Count+' diagnostic lines (inspect git diff --cached --check)')}
$result=[ordered]@{
    Date='2026-11-30';Task='StagedCleanup.BytePreservation';Status=$(if($errors.Count){'Failed'}else{'Completed'})
    OriginalStagedFiles=$beforeCount;CurrentStagedFiles=$staged.Count;OriginalFilesRetained=($errors.Count -eq 0);IntentionalExistingWorkingEdits=$intentionalEdits
    RuntimeToolHashesPreserved=@($step7.Fingerprints).Count;OwnerDefinitionHashesPreserved=@($completion.DefinitionHashes).Count;PriorEvidenceChainPreserved=($errors.Count -eq 0)
    FilteredPaths=$targets.Count;AutocrlfSettings=@('true','false','input');CheckoutByteComparisons=$comparisons;CheckoutByteMismatches=@($errors|Where-Object{$_ -like 'Checkout bytes differ:*'})
    Checks=$checks;StagedWhitespaceExitCode=$diffCode;ManualWorkRequired=$false;CommitCreated=$false
    Scope='Original hashes plus index-to-checkout Git filter bytes; no checkout/reset, history regeneration, Unity/compiler/Test Runner/build or Scene operations. New report must be staged after generation.'
    Errors=@($errors.ToArray())
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '20261130_25_StagedCleanupAudit.json'),($result|ConvertTo-Json -Depth 10)+"`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Status=$result.Status;Staged=$staged.Count;Paths=$targets.Count;CheckoutComparisons=$comparisons;Errors=@($errors.ToArray())}|ConvertTo-Json -Depth 4
if($errors.Count){exit 1}
