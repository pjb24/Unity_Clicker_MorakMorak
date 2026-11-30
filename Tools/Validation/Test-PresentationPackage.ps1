param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'),[string]$PackagePath)
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
. (Join-Path $PSScriptRoot 'PresentationPackage.Validation.ps1')
$errors=[Collections.Generic.List[string]]::new(); $packages=[Collections.Generic.List[object]]::new(); $inputs=@()
$diagnostics=[Collections.Generic.List[object]]::new()
try {
    $inputs=@(Get-PresentationInputs $ProjectRoot)
    if ($PackagePath) {$packages.Add((Test-PresentationArtifact $ProjectRoot $PackagePath $true))}
    else {
        $pointer=Get-PresentationPath $ProjectRoot 'Assets/MorakMorak/Generated/Presentation/current-package.txt'
        $name=[IO.File]::ReadAllText($pointer)
        if ($name -cnotmatch '\Apackage-[0-9a-f]{16}\z') {throw 'InvalidPresentationPackagePointer'}
        foreach ($file in Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($pointer)) -File) {
            if ($file.Name -cne 'current-package.txt' -and $file.Extension -cne '.meta') {throw ('UnclassifiedPresentationArtifact: '+$file.Name)}
        }
        $packages.Add((Test-PresentationArtifact $ProjectRoot ('Assets/MorakMorak/Generated/Presentation/'+$name) $true))
        foreach ($folder in Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($pointer)) -Directory) {
            if ($folder.Name -cnotmatch '\Apackage-[0-9a-f]{16}\z') {throw ('UnclassifiedPresentationArtifact: '+$folder.Name)}
            if ($folder.Name -cne $name) {$packages.Add((Test-PresentationArtifact $ProjectRoot ('Assets/MorakMorak/Generated/Presentation/'+$folder.Name) $false))}
        }
    }
} catch {
    $errors.Add($_.Exception.Message)
    $diagnostics.Add([pscustomobject]@{Code=$_.Exception.Message.Split(':')[0];Path=$_.Exception.Data['Path'];SourcePath=$_.Exception.Data['SourcePath'];Field=$_.Exception.Data['Field'];Message=$_.Exception.Message})
}
[pscustomobject]@{Inputs=$inputs;Packages=@($packages.ToArray());Diagnostics=@($diagnostics.ToArray());Errors=@($errors.ToArray());Scope='Actual authored/generated non-Scene provenance, strict host JSON and source classification. Native asset content/types and rendering still require C# and user Unity results.'} | ConvertTo-Json -Depth 7
if ($errors.Count) {exit 1}
