param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),[string]$MutationFilter,[switch]$MetadataOnly)
# Registered definitions, but source edits are confined to fresh temporary copies.
$ErrorActionPreference='Stop'; $ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'FeatureMutation.Manifest.ps1')
$temporary=Join-Path $ProjectRoot ('.utmp/RegisteredMutations-'+[Guid]::NewGuid().ToString('N'))
$results=[Collections.Generic.List[object]]::new(); $errors=[Collections.Generic.List[string]]::new()
function Check([string]$Name,[bool]$Passed,$Details=$null) {
    $results.Add([pscustomobject]@{Name=$Name;Passed=$Passed;Details=$Details})
    if (!$Passed) {$errors.Add('Registered mutation fixture failed: '+$Name)}
}
function Run-Copy([string]$Root,[string]$Mode,[string]$Id) {
    $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-FeatureMutation.ps1') -ProjectRoot $Root -Mode $Mode -Mutation $Id)
    $code=$LASTEXITCODE
    return [pscustomobject]@{Code=$code;Report=(($raw -join "`n")|ConvertFrom-Json)}
}
try {
    $entries=@(Get-FeatureMutationEntries $ProjectRoot $PSScriptRoot $null | Where-Object RequiresSourceHash)
    if ($MutationFilter) {
        $requested=@($MutationFilter.Split(',')); $entries=@($entries|Where-Object {$_.id -cin $requested})
        if ($entries.Count -ne $requested.Count) {throw 'Unknown or duplicate registered mutation filter'}
    }

    $baselineWarnings=@()
    if ($MetadataOnly) {
        $baselineRaw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot)
        $baselineCode=$LASTEXITCODE; $baseline=($baselineRaw -join "`n")|ConvertFrom-Json
        if ($baselineCode -ne 0 -or $baseline.Errors.Count) {throw 'Normal metadata baseline failed'}
        $baselineWarnings=@($baseline.Warnings|Sort-Object)
    }

    foreach ($entry in $entries) {
        $source=Get-MutationTarget $ProjectRoot $entry; $original=[IO.File]::ReadAllBytes($source); $originalHash=Get-MutationHash $original
        if ($originalHash -cne $entry.sourceSha256.ToLowerInvariant()) {throw 'Registered source hash changed'}
        if ($MetadataOnly) {
            $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CSharpAnalysis.ps1') -ProjectRoot $ProjectRoot -Mutation $entry.id)
            $code=$LASTEXITCODE; $analysis=($raw -join "`n")|ConvertFrom-Json
            Check ($entry.id+'.InMemoryTypeBindingOnly') ($code -eq 0 -and $analysis.Errors.Count -eq 0 -and (@($analysis.Warnings|Sort-Object) -join '|') -ceq ($baselineWarnings -join '|') -and
                $analysis.Mutation -ceq $entry.id -and $analysis.MutationAppliedInMemory -and !$analysis.NUnitExecuted -and
                (Get-MutationHash ([IO.File]::ReadAllBytes($source))) -ceq $originalHash) @{Errors=$analysis.Errors;Warnings=$analysis.Warnings;Sources=$analysis.Sources;Assemblies=$analysis.Assemblies;Test=$entry.test;CaseSelector=$entry.caseSelector}
        } else {
            $root=Join-Path $temporary $entry.id; $target=Get-MutationTarget $root $entry
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null; [IO.File]::WriteAllBytes($target,$original)
            $apply=Run-Copy $root 'Apply' $entry.id; $bytes=[IO.File]::ReadAllBytes($target)
            Check ($entry.id+'.CopyApplyAndExactDeclaredDiff') ($apply.Code -eq 0 -and $apply.Report.Mode -ceq $entry.id -and
                $apply.Report.OriginalSha256 -ceq $originalHash -and (Get-MutationHash $bytes) -cne $originalHash -and
                $apply.Report.MutatedSha256 -ceq (Get-MutationHash $bytes) -and $apply.Report.Diff.From -ceq $entry.from -and $apply.Report.Diff.To -ceq $entry.to -and
                ([Text.UTF8Encoding]::new($false,$true)).GetString($bytes).Contains($entry.to))
            $active=Run-Copy $root 'Inspect' $entry.id
            Check ($entry.id+'.ActiveInspection') ($active.Code -eq 0 -and $active.Report.Mode -ceq $entry.id -and $active.Report.SourceState -ceq 'Mutated' -and !$active.Report.RestoreBlocked)
            $duplicate=Run-Copy $root 'Apply' $entry.id
            Check ($entry.id+'.RejectActiveCopy') ($duplicate.Code -eq 1 -and ($duplicate.Report.Errors -join ' ').Contains('active mutation backup') -and (Get-MutationHash ([IO.File]::ReadAllBytes($target))) -ceq (Get-MutationHash $bytes))
            $restore=Run-Copy $root 'Restore' $entry.id; $none=Run-Copy $root 'Inspect' $entry.id
            Check ($entry.id+'.ExactRestoreAndNone') ($restore.Code -eq 0 -and $restore.Report.RestoredExactBytes -and
                (Get-MutationHash ([IO.File]::ReadAllBytes($target))) -ceq $originalHash -and $none.Code -eq 0 -and $none.Report.Mode -ceq 'None' -and
                !(Test-Path -LiteralPath (Join-Path $root 'Library/MorakMorakFeatureMutation.json')) -and (Get-MutationHash ([IO.File]::ReadAllBytes($source))) -ceq $originalHash)
        }
    }
} catch {$errors.Add('ToolFailure: '+$_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($temporary); $allowed=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp'))+[IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -notlike 'RegisteredMutations-*') {throw 'Unsafe registered fixture cleanup'}
    if (Test-Path -LiteralPath $resolved) {Remove-Item -LiteralPath $resolved -Recurse -Force}
}
[pscustomobject]@{RegisteredEntries=$entries.Count;MetadataOnly=[bool]$MetadataOnly;BaselineWarnings=$baselineWarnings;Cases=$results.Count;Passed=@($results|Where-Object Passed).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());NUnitExecuted=$false;
    Scope='Registered source copies or in-memory type diagnostics only;no live source mutation,Emit,Unity,NUnit,build or Scene access.'}|ConvertTo-Json -Depth 8
if ($errors.Count) {exit 1}
