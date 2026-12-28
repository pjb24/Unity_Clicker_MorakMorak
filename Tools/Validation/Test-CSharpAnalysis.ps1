param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor',
    [string]$VectorsAssemblyPath = 'C:/Program Files/Microsoft Visual Studio/2022/Community/Common7/IDE/CommonExtensions/Microsoft/FSharp/Tools/System.Numerics.Vectors.dll',
    [string]$Mutation = 'None',
    [string]$Phase2ManifestPath,
    [string]$Phase3ManifestPath,
    [ValidateSet('Default','AndroidRelease','AndroidDevelopment','AndroidReleaseWithVerificationSymbol','AndroidVerification','EditorWithVerificationSymbol')]
    [string]$SaveVerificationProfile = 'Default'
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
$symbols = switch ($SaveVerificationProfile) {
    'Default' { 'UNITY_EDITOR'; 'UNITY_INCLUDE_TESTS' }
    'AndroidRelease' { 'UNITY_ANDROID' }
    'AndroidDevelopment' { 'UNITY_ANDROID'; 'DEVELOPMENT_BUILD' }
    'AndroidReleaseWithVerificationSymbol' { 'UNITY_ANDROID'; 'MORAKMORAK_SAVE_VERIFICATION' }
    'AndroidVerification' { 'UNITY_ANDROID'; 'DEVELOPMENT_BUILD'; 'MORAKMORAK_SAVE_VERIFICATION' }
    'EditorWithVerificationSymbol' { 'UNITY_EDITOR'; 'UNITY_INCLUDE_TESTS'; 'UNITY_ANDROID'; 'DEVELOPMENT_BUILD'; 'MORAKMORAK_SAVE_VERIFICATION' }
}
$parseOptions = $parseOptions.WithPreprocessorSymbols([string[]]$symbols)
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
# Unity supplies this implicit TestAssemblies reference (also visible in its existing Bee response file).
# Read cached package DLL metadata only; do not load or execute the test framework.
$testRunnerPath = Join-Path $ProjectRoot 'Library/ScriptAssemblies/UnityEngine.TestRunner.dll'
$testRunnerReference = $null
if (Test-Path -LiteralPath $testRunnerPath) { $testRunnerReference = [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($testRunnerPath) }
$codeRoot = Join-Path $ProjectRoot 'Assets/MorakMorak'
if ($symbols -notcontains 'UNITY_EDITOR') {
    # Player profiles bind runtime assemblies only. Editor and Edit Mode code depend on Editor-only APIs.
    $codeRoot = Join-Path $codeRoot 'Runtime'
}
$entries = @{}
foreach ($file in Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.asmdef') {
    $definition = [IO.File]::ReadAllText($file.FullName) | ConvertFrom-Json
    $entries[$definition.name] = [PSCustomObject]@{Definition=$definition; Directory=$file.DirectoryName; Compilation=$null}
}
$errors = [Collections.Generic.List[string]]::new()
$warnings = [Collections.Generic.List[string]]::new()
$sourceCount = 0
$mutationApplied = $false
$testMethods = [Collections.Generic.List[object]]::new()
$verificationTokens = @{
    'AndroidSaveVerification.cs' = 'AndroidSaveVerification'
    'PrototypeGameBootstrap.cs' = 'ConfigureAndroidSaveVerification'
    'StorageOperation.cs' = 'IsVerificationSettlement'
    'SessionProgressSave.OfflineStaging.cs' = 'IsVerificationSettlement'
    'ProgressSaveWritePreparation.Prepublication.cs' = 'BeforeW4'
    'ProgressSaveWritePreparation.Verification.cs' = 'BeforeW6'
    'AndroidSavePublicationExecution.cs' = 'ObserveNameChange'
    'SessionSavePump.Offline.cs' = 'AfterW6'
}
$checkedVerificationSources = 0
. (Join-Path $PSScriptRoot 'FeatureMutation.Manifest.ps1')
$featureMutations = @(Get-FeatureMutationEntries $ProjectRoot $PSScriptRoot $Phase2ManifestPath $Phase3ManifestPath)
if ($Mutation -notin @('None','DropSmallAddition','LateExpiry','SharedGameKey') -and @($featureMutations | Where-Object {$_.id -ceq $Mutation}).Count -ne 1) {throw 'Unknown metadata mutation'}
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
            $featureMutation = @($featureMutations | Where-Object {$_.id -ceq $Mutation -and (Join-Path $ProjectRoot $_.path) -ceq $file.FullName})
            if ($Mutation -eq 'DropSmallAddition' -and $file.Name -eq 'NumericPolicy.cs') {
                $oldText = 'left.Numerator * right.Denominator + right.Numerator * left.Denominator'
                $newText = 'left.Numerator * right.Denominator'
            } elseif ($Mutation -eq 'LateExpiry' -and $file.Name -eq 'TimePolicy.cs') {
                $oldText = '_numbers.Compare(now, end) >= 0'
                $newText = '_numbers.Compare(now, end) > 0'
            } elseif ($Mutation -eq 'SharedGameKey' -and $file.Name -eq 'ProgressSaveKey.cs') {
                $oldText = '"saves/" + gameId + "/" + slotId + "/progress.json"'
                $newText = '"saves/shared/" + slotId + "/progress.json"'
            }
            if ($featureMutation.Count -eq 1) {
                $text=([Text.UTF8Encoding]::new($false,$true)).GetString((Get-MutationBytes ([IO.File]::ReadAllBytes($file.FullName)) $featureMutation[0]))
                $mutationApplied = $true
            } elseif ($null -ne $oldText) {
                if ([regex]::Matches($text,[regex]::Escape($oldText)).Count -ne 1) { throw "Mutation source absent or ambiguous: $Mutation" }
                $text = $text.Replace($oldText,$newText)
                $mutationApplied = $true
            }
            $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text,$parseOptions,$file.FullName,[Text.Encoding]::UTF8,[Threading.CancellationToken]::None)
            $trees.Add($tree)
            if ($SaveVerificationProfile -ne 'Default' -and $verificationTokens.ContainsKey($file.Name)) {
                $token = $verificationTokens[$file.Name]
                $active = @($tree.GetRoot().DescendantTokens() | Where-Object { $_.ValueText -ceq $token }).Count -gt 0
                if ($active -ne ($SaveVerificationProfile -eq 'AndroidVerification')) {
                    $errors.Add("Unexpected verification branch for $SaveVerificationProfile in $($file.Name): $token")
                }
                $checkedVerificationSources++
            }
            foreach ($method in $tree.GetRoot().DescendantNodes() | Where-Object {$_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax]}) {
                $attributes=@($method.AttributeLists | ForEach-Object {$_.Attributes} | Where-Object {$_.Name.ToString() -in @('Test','TestCase','TestCaseSource')})
                if ($attributes.Count -gt 0) {
                    $testMethods.Add([pscustomobject]@{File=$file.Name;Class=$method.Parent.Identifier.ValueText;Method=$method.Identifier.ValueText;Attributes=@($attributes | ForEach-Object ToString)})
                }
            }
            $sourceCount++
        }
        $assemblyReferences = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new($references)
        if ($entry.Definition.noEngineReferences -ne $true) {
            foreach ($reference in $engineReferences) { $assemblyReferences.Add($reference) }
            if (@($entry.Definition.includePlatforms) -contains 'Editor') { $assemblyReferences.Add($editorReference) }
        }
        if (@($entry.Definition.optionalUnityReferences) -contains 'TestAssemblies') {
            $assemblyReferences.Add($nunitReference)
            if ($null -ne $testRunnerReference) { $assemblyReferences.Add($testRunnerReference) }
        }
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
if ($SaveVerificationProfile -ne 'Default' -and $checkedVerificationSources -ne $verificationTokens.Count) {
    $errors.Add("Expected $($verificationTokens.Count) verification sources but checked $checkedVerificationSources")
}
[PSCustomObject]@{
    Assemblies=$entries.Count; Sources=$sourceCount; Errors=@($errors.ToArray()); Warnings=@($warnings.ToArray())
    Language='CSharp9'; ReferenceProfile='Installed Unity .NET 4.8 API, installed NUnit and available cached Unity TestRunner metadata'
    Mutation=$Mutation; MutationAppliedInMemory=$mutationApplied; NUnitExecuted=$false; TestMethods=@($testMethods.ToArray())
    SaveVerificationProfile=$SaveVerificationProfile; VerificationSourcesChecked=$checkedVerificationSources
    Scope='Static syntax/type diagnostics only. No Emit, generated DLL, compiler executable, Unity, build or NUnit execution.'
} | ConvertTo-Json -Depth 5
if ($errors.Count -gt 0) { exit 1 }
