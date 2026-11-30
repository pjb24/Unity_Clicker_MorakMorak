param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),[string]$PolicyPath='Assets/MorakMorak/Policies/PrototypePolicy.json')
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'PrototypePolicy.Validation.ps1')
$prototypeErrors=[Collections.Generic.List[object]]::new();$prototypeValue=$null
try {
    $resolved=if ([IO.Path]::IsPathRooted($PolicyPath)) {[IO.Path]::GetFullPath($PolicyPath)} else {[IO.Path]::GetFullPath((Join-Path $ProjectRoot $PolicyPath))}
    if (-not $resolved.StartsWith($ProjectRoot.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetExtension($resolved) -cne '.json') {Stop-Configuration 'InvalidPrototypePolicyPath' 'policyPath'}
    $prototypeValue=Read-ConfigurationFile $resolved
    $prototypeText=([Text.UTF8Encoding]::new($false,$true)).GetString([IO.File]::ReadAllBytes($resolved))
    if ($prototypeText.TrimStart([char]0xfeff).Length -gt 262144) {Stop-Configuration 'PrototypePolicyJsonBudgetExceeded' 'text'}
    $prototypeProfile=Read-ConfigurationFile (Join-Path $ProjectRoot 'AI/00_Project/IDENTIFIER_POLICY.json')
    Assert-PrototypePolicy $prototypeValue $prototypeProfile
} catch {
    $prototypeCode=$_.Exception.Data['Code'];if (-not $prototypeCode) {$prototypeCode='PrototypePolicyToolFailure'}
    $prototypeErrors.Add([pscustomobject]@{Code=$prototypeCode;Field=$_.Exception.Data['Field'];TargetId=$_.Exception.Data['TargetId'];Message=$_.Exception.Message})
}
[pscustomobject]@{Status=$(if($prototypeErrors.Count){'Failed'}else{'ValidatedPrototypeDefinition'});PolicyPath=$PolicyPath;PolicyRevision=$(if($prototypeValue){$prototypeValue.policyRevision}else{$null});Automations=$(if($prototypeValue){@($prototypeValue.automations).Count}else{0});Errors=@($prototypeErrors.ToArray());Scope='Host exact-number/schema/reference cross-check. No runtime CSharp execution, Apply, game state, product support or Unity tests.'}|ConvertTo-Json -Depth 6
if($prototypeErrors.Count){exit 1}
