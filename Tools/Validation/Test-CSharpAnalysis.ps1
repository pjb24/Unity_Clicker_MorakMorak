param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor',
    [string]$VectorsAssemblyPath = 'C:/Program Files/Microsoft Visual Studio/2022/Community/Common7/IDE/CommonExtensions/Microsoft/FSharp/Tools/System.Numerics.Vectors.dll',
    [ValidateSet('None','DropSmallAddition','LateExpiry','SharedGameKey')][string]$Mutation = 'None'
)

# Static syntax/type binding only. Never calls Emit, compiler executables, Unity or tests.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$data = Join-Path $UnityEditorPath 'Data'
$roslyn = Join-Path $data 'MonoBleedingEdge/lib/mono/4.5'
foreach ($name in @('System.Collections.Immutable','System.Reflection.Metadata','System.Memory','System.Runtime.CompilerServices.Unsafe','Microsoft.CodeAnalysis','Microsoft.CodeAnalysis.CSharp')) {
    [Reflection.Assembly]::LoadFrom((Join-Path $roslyn ($name + '.dll'))) | Out-Null
}
$unsafeAssembly = [Reflection.Assembly]::LoadFrom((Join-Path $roslyn 'System.Runtime.CompilerServices.Unsafe.dll'))
$vectorsAssembly = [Reflection.Assembly]::LoadFrom($VectorsAssemblyPath)
# Installed Roslyn requests 4.0.4.1; Unity ships the compatible 4.0.6 helper.
# This resolver affects only this short-lived analysis process, never Unity/project settings.
$resolver = [ResolveEventHandler]{ param($sender,$event)
    if ($event.Name.StartsWith('System.Runtime.CompilerServices.Unsafe,',[StringComparison]::Ordinal)) { return $unsafeAssembly }
    if ($event.Name.StartsWith('System.Numerics.Vectors,',[StringComparison]::Ordinal)) { return $vectorsAssembly }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
$parseOptions = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp9)
$parseOptions = $parseOptions.WithPreprocessorSymbols([string[]]@('UNITY_EDITOR','UNITY_INCLUDE_TESTS'))
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$options = $options.WithConcurrentBuild($false)
$references = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$referenceRoot = Join-Path $data 'UnityReferenceAssemblies/unity-4.8-api'
foreach ($file in Get-ChildItem -LiteralPath $referenceRoot -File -Filter '*.dll') {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}
$references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $referenceRoot 'Facades/netstandard.dll')))
$engineReferences = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $data 'Managed/UnityEngine') -File -Filter 'UnityEngine*.dll') {
    $engineReferences.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}
$editorReference = [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $data 'Managed/UnityEngine/UnityEditor.CoreModule.dll'))
$nunit = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Library/PackageCache') -Directory -Filter 'com.unity.ext.nunit@*' |
    ForEach-Object { Join-Path $_.FullName 'net40/unity-custom/nunit.framework.dll' } | Where-Object { Test-Path -LiteralPath $_ })
if ($nunit.Count -ne 1) { throw 'Expected one installed NUnit reference; static analysis cannot select an ambiguous cache.' }
$nunitReference = [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($nunit[0])
$codeRoot = Join-Path $ProjectRoot 'Assets/MorakMorak'
$entries = @{}
foreach ($file in Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.asmdef') {
    $definition = [IO.File]::ReadAllText($file.FullName) | ConvertFrom-Json
    $entries[$definition.name] = [PSCustomObject]@{Definition=$definition; Directory=$file.DirectoryName; Compilation=$null}
}
$errors = [Collections.Generic.List[string]]::new()
$warnings = [Collections.Generic.List[string]]::new()
$sourceCount = 0
$mutationApplied = $false
$remaining = [Collections.Generic.List[string]]::new()
foreach ($name in $entries.Keys) { $remaining.Add($name) }
while ($remaining.Count -gt 0) {
    $progress = $false
    foreach ($name in @($remaining.ToArray())) {
        $entry = $entries[$name]
        $ready = $true
        foreach ($dependency in $entry.Definition.references) {
            if (-not $entries.ContainsKey($dependency)) { throw "Unknown analysis dependency: $name -> $dependency" }
            if ($null -eq $entries[$dependency].Compilation) { $ready = $false }
        }
        if (-not $ready) { continue }
        $trees = [Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
        foreach ($file in Get-ChildItem -LiteralPath $entry.Directory -Recurse -File -Filter '*.cs') {
            $text = [IO.File]::ReadAllText($file.FullName)
            $oldText = $null
            $newText = $null
            if ($Mutation -eq 'DropSmallAddition' -and $file.Name -eq 'NumericPolicy.cs') {
                $oldText = 'left.Numerator * right.Denominator + right.Numerator * left.Denominator'
                $newText = 'left.Numerator * right.Denominator'
            } elseif ($Mutation -eq 'LateExpiry' -and $file.Name -eq 'TimePolicy.cs') {
                $oldText = '_numbers.Compare(now, end) >= 0'
                $newText = '_numbers.Compare(now, end) > 0'
            } elseif ($Mutation -eq 'SharedGameKey' -and $file.Name -eq 'IdentifierPolicy.cs') {
                $oldText = '"saves/" + gameId + "/" + slotId + "/progress.json"'
                $newText = '"saves/shared/" + slotId + "/progress.json"'
            }
            if ($null -ne $oldText) {
                if (-not $text.Contains($oldText)) { throw "Mutation source not found: $Mutation" }
                $text = $text.Replace($oldText,$newText)
                $mutationApplied = $true
            }
            $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text,$parseOptions,$file.FullName,[Text.Encoding]::UTF8,[Threading.CancellationToken]::None)
            $trees.Add($tree)
            $sourceCount++
        }
        $assemblyReferences = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new($references)
        if ($entry.Definition.noEngineReferences -ne $true) {
            foreach ($reference in $engineReferences) { $assemblyReferences.Add($reference) }
            if (@($entry.Definition.includePlatforms) -contains 'Editor') { $assemblyReferences.Add($editorReference) }
        }
        if (@($entry.Definition.optionalUnityReferences) -contains 'TestAssemblies') { $assemblyReferences.Add($nunitReference) }
        foreach ($dependency in $entry.Definition.references) {
            $assemblyReferences.Add($entries[$dependency].Compilation.ToMetadataReference([Collections.Immutable.ImmutableArray[string]]::Empty,$false))
        }
        $entry.Compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($name,$trees,$assemblyReferences,$options)
        foreach ($diagnostic in $entry.Compilation.GetDiagnostics([Threading.CancellationToken]::None)) {
            if ($diagnostic.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error) { $errors.Add($diagnostic.ToString()) }
            elseif ($diagnostic.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Warning) { $warnings.Add($diagnostic.ToString()) }
        }
        $remaining.Remove($name) | Out-Null
        $progress = $true
    }
    if (-not $progress) { throw 'Cannot bind cyclic analysis assembly dependencies' }
}
if ($Mutation -ne 'None' -and -not $mutationApplied) { throw 'Requested mutation was not applied' }
[PSCustomObject]@{
    Assemblies=$entries.Count; Sources=$sourceCount; Errors=@($errors.ToArray()); Warnings=@($warnings.ToArray())
    Language='CSharp9'; ReferenceProfile='Installed Unity .NET 4.8 API and installed NUnit metadata'
    Mutation=$Mutation; MutationAppliedInMemory=$mutationApplied; NUnitExecuted=$false
    Scope='Static syntax/type diagnostics only. No Emit, generated DLL, compiler executable, Unity, build or NUnit execution.'
} | ConvertTo-Json -Depth 5
if ($errors.Count -gt 0) { exit 1 }
