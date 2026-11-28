param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$PolicyPath = 'Tools/Validation/ValidationPolicy.json'
)

# Read-only host checks. Does not read Scene content/metadata or build Scene lists.
$ErrorActionPreference = 'Stop'
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$issues = [Collections.Generic.List[object]]::new()
$notes = [Collections.Generic.List[string]]::new()
function Get-ProjectPath([string]$Relative) { Join-Path $ProjectRoot $Relative }
function Get-RelativePath([string]$Absolute) {
    $Absolute.Substring($ProjectRoot.TrimEnd('\','/').Length + 1).Replace('\','/')
}
function Add-Issue([string]$Code, [string]$Path, [string]$Location, [string]$Message) {
    $issues.Add([PSCustomObject]@{Code=$Code; Path=$Path; Location=$Location; Message=$Message})
}
function Read-CheckedJson([string]$Relative) {
    $path = Get-ProjectPath $Relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Add-Issue 'MissingJson' $Relative '$' 'Required JSON file does not exist.'
        return $null
    }
    try { return ([IO.File]::ReadAllText($path) | ConvertFrom-Json) }
    catch { Add-Issue 'MalformedJson' $Relative '$' $_.Exception.Message; return $null }
}
function Get-LineNumber([string]$Text, [int]$Offset) {
    1 + [regex]::Matches($Text.Substring(0,$Offset), '\n').Count
}
function Test-Headings([string]$Relative, [string[]]$Headings) {
    $path = Get-ProjectPath $Relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return }
    $body = [IO.File]::ReadAllText($path)
    $actual = @([regex]::Matches($body,'(?m)^#{1,2} .+?\r?$') | ForEach-Object { $_.Value.TrimEnd() })
    foreach ($heading in $Headings) {
        if (@($actual | Where-Object { $_ -ceq $heading }).Count -ne 1) {
            Add-Issue 'MissingOrDuplicateSection' $Relative $heading 'Expected exactly one section.'
        }
    }
}
$policyFile = if ([IO.Path]::IsPathRooted($PolicyPath)) { $PolicyPath } else { Get-ProjectPath $PolicyPath }
$policy = [IO.File]::ReadAllText($policyFile) | ConvertFrom-Json
if ($policy.schemaVersion -ne 1) { throw 'Unsupported static validation policy' }

foreach ($relative in $policy.requiredDocuments) {
    if (-not (Test-Path -LiteralPath (Get-ProjectPath $relative) -PathType Leaf)) {
        Add-Issue 'MissingDocument' $relative '$' 'Required document does not exist.'
    }
}
foreach ($sectionRule in $policy.requiredSections) { Test-Headings $sectionRule.path $sectionRule.headings }
foreach ($group in $policy.templateGroups) {
    $templatePath = Get-ProjectPath $group.template
    if (-not (Test-Path -LiteralPath $templatePath -PathType Leaf)) {
        Add-Issue 'MissingTemplate' $group.template '$' 'Template is required.'
        continue
    }
    $headings = @([regex]::Matches([IO.File]::ReadAllText($templatePath),'(?m)^#{1,2} .+?\r?$') |
        ForEach-Object { $_.Value.TrimEnd() } | Select-Object -Skip 1)
    # The final Feature template section contains authoring instructions, not Feature behavior.
    if ($group.excludeFinalGuidance) { $headings = @($headings | Select-Object -First ($headings.Count - 1)) }
    $directory = Get-ProjectPath $group.directory
    if (-not (Test-Path -LiteralPath $directory -PathType Container)) {
        Add-Issue 'MissingDocumentDirectory' $group.directory '$' 'Document group does not exist.'
        continue
    }
    foreach ($file in Get-ChildItem -LiteralPath $directory -File -Filter '*.md') {
        if ($file.Name -ne 'README.md') { Test-Headings (Get-RelativePath $file.FullName) $headings }
    }
}
$markdown = [Collections.Generic.List[object]]::new()
foreach ($relative in $policy.markdownRoots) {
    $path = Get-ProjectPath $relative
    if (Test-Path -LiteralPath $path -PathType Container) {
        foreach ($file in Get-ChildItem -LiteralPath $path -Recurse -File -Filter '*.md') { $markdown.Add($file) }
    } elseif (Test-Path -LiteralPath $path -PathType Leaf) { $markdown.Add((Get-Item -LiteralPath $path)) }
}
$linkCount = 0
foreach ($file in $markdown) {
    $body = [IO.File]::ReadAllText($file.FullName)
    foreach ($match in [regex]::Matches($body,'\[[^\]]+\]\(([^)]+)\)')) {
        $target = $match.Groups[1].Value
        if ($target -match '^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|#)') { continue }
        $target = $target.Trim('<','>').Split('#')[0]
        $linkCount++
        $destination = if ([IO.Path]::IsPathRooted($target)) { $target } else { Join-Path $file.DirectoryName $target }
        if (-not (Test-Path -LiteralPath $destination)) {
            Add-Issue 'BrokenDocumentLink' (Get-RelativePath $file.FullName) ("line " + (Get-LineNumber $body $match.Index)) $target
        }
    }
}
foreach ($relative in $policy.jsonFiles) { $null = Read-CheckedJson $relative }
foreach ($relative in @('Packages/manifest.json','Packages/packages-lock.json')) {
    $json = Read-CheckedJson $relative
    if ($null -ne $json -and ($json.dependencies -isnot [PSCustomObject])) {
        Add-Issue 'InvalidPackageShape' $relative '$.dependencies' 'Expected a dependency object.'
    }
}

$model = Read-CheckedJson $policy.architectureMap
$planned = @{}
if ($null -ne $model) { foreach ($assembly in $model.assemblies) { $planned[$assembly.id] = $assembly } }
$codeRoot = Get-ProjectPath $policy.codeRoot
$assemblyIndex = @{}
$guidIndex = @{}
$directoryIndex = @{}
$assemblies = @()
$sources = @()
$asmrefs = @()
if (Test-Path -LiteralPath $codeRoot -PathType Container) {
    $assemblies = @(Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.asmdef')
    $sources = @(Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.cs')
    $asmrefs = @(Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.asmref')
}
foreach ($file in $assemblies) {
    $relative = Get-RelativePath $file.FullName
    $definition = Read-CheckedJson $relative
    if ($null -eq $definition) { continue }
    if ([string]::IsNullOrWhiteSpace($definition.name)) {
        Add-Issue 'EmptyAssemblyName' $relative '$.name' 'Assembly name is required.'
        continue
    }
    if ($assemblyIndex.ContainsKey($definition.name)) {
        Add-Issue 'DuplicateAssemblyName' $relative '$.name' $definition.name
        continue
    }
    if (-not $planned.ContainsKey($definition.name)) { Add-Issue 'UnplannedAssembly' $relative '$.name' $definition.name }
    $entry = [PSCustomObject]@{Definition=$definition; Path=$relative; Targets=@(); State=0}
    $assemblyIndex[$definition.name] = $entry
    $directoryIndex[$file.DirectoryName] = $definition.name
    if (Test-Path -LiteralPath ($file.FullName + '.meta')) {
        $match = [regex]::Match([IO.File]::ReadAllText($file.FullName + '.meta'),'(?m)^guid: ([a-fA-F0-9]{32})\s*$')
        if ($match.Success) { $guidIndex[$match.Groups[1].Value] = $definition.name }
    }
}
function Resolve-Assembly([string]$Reference) {
    if ($Reference -cmatch '^GUID:([a-fA-F0-9]{32})$') { return $guidIndex[$Matches[1]] }
    if ($assemblyIndex.ContainsKey($Reference)) { return $Reference }
    return $null
}
foreach ($file in $asmrefs) {
    $relative = Get-RelativePath $file.FullName
    $reference = Read-CheckedJson $relative
    $target = if ($null -ne $reference) { Resolve-Assembly $reference.reference } else { $null }
    if ($null -eq $target) { Add-Issue 'UnknownAsmrefTarget' $relative '$.reference' 'Target is absent from project-owned assemblies.' }
    elseif ($directoryIndex.ContainsKey($file.DirectoryName)) { Add-Issue 'DuplicateAssemblyScope' $relative '$' 'Multiple assembly scopes in one directory.' }
    else { $directoryIndex[$file.DirectoryName] = $target }
}
foreach ($name in @($assemblyIndex.Keys)) {
    $entry = $assemblyIndex[$name]
    $expected = $planned[$name]
    if ($null -ne $expected) {
        if ($expected.kind -ne 'Runtime' -and (@($entry.Definition.includePlatforms).Count -ne 1 -or $entry.Definition.includePlatforms[0] -ne 'Editor')) {
            Add-Issue 'EditorOrTestNotIsolated' $entry.Path '$.includePlatforms' 'Editor/Test assemblies must be Editor-only.'
        }
        if ($expected.kind -eq 'Test' -and @($entry.Definition.optionalUnityReferences) -notcontains 'TestAssemblies') {
            Add-Issue 'MissingTestAssemblyMarker' $entry.Path '$.optionalUnityReferences' 'Expected TestAssemblies.'
        }
        if ($expected.pure -and $entry.Definition.noEngineReferences -ne $true) {
            Add-Issue 'PureAssemblyHasEngineReferences' $entry.Path '$.noEngineReferences' 'Pure assemblies require noEngineReferences=true.'
        }
    }
    foreach ($reference in $entry.Definition.references) {
        $target = Resolve-Assembly $reference
        if ($null -eq $target) { Add-Issue 'UnknownAssemblyReference' $entry.Path '$.references' $reference; continue }
        $entry.Targets += $target
        if ($target -eq $name) { Add-Issue 'AssemblySelfReference' $entry.Path '$.references' $target }
        if ($null -ne $expected -and @($expected.references) -notcontains $target) {
            Add-Issue 'UnplannedAssemblyReference' $entry.Path '$.references' "$name -> $target"
        }
        if ($null -ne $expected -and $planned.ContainsKey($target)) {
            if ($expected.kind -eq 'Runtime' -and $planned[$target].kind -ne 'Runtime') {
                Add-Issue 'RuntimeToEditorOrTest' $entry.Path '$.references' "$name -> $target"
            }
            if ($expected.pure -and -not $planned[$target].pure) {
                Add-Issue 'PureToPlatformAssembly' $entry.Path '$.references' "$name -> $target"
            }
        }
    }
}
function Visit-Assembly([string]$Name) {
    $entry = $assemblyIndex[$Name]
    if ($entry.State -eq 1) { Add-Issue 'AssemblyCycle' $entry.Path '$.references' $Name; return }
    if ($entry.State -eq 2) { return }
    $entry.State = 1
    foreach ($target in $entry.Targets) { Visit-Assembly $target }
    $entry.State = 2
}
foreach ($name in @($assemblyIndex.Keys)) { Visit-Assembly $name }

# Lexical masking preserves line numbers. This is a bounded review aid, not a C# parser.
function Mask-CSharpTrivia([string]$Text) {
    [regex]::Replace($Text,'(?s)//[^\r\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|''(?:\\.|[^''\\])*''',
        [Text.RegularExpressions.MatchEvaluator]{param($match) [regex]::Replace($match.Value,'[^\r\n]',' ')})
}
$sourceFindings = [Collections.Generic.List[object]]::new()
foreach ($file in $sources) {
    $relative = Get-RelativePath $file.FullName
    $directory = $file.DirectoryName
    $owner = $null
    while ($directory.StartsWith($codeRoot,[StringComparison]::OrdinalIgnoreCase)) {
        if ($directoryIndex.ContainsKey($directory)) { $owner = $directoryIndex[$directory]; break }
        $directory = [IO.Path]::GetDirectoryName($directory)
        if ($null -eq $directory) { break }
    }
    if ($null -eq $owner) { Add-Issue 'UnassignedProjectScript' $relative 'assembly' 'No enclosing project asmdef/asmref.' }
    $body = [IO.File]::ReadAllText($file.FullName)
    $masked = Mask-CSharpTrivia $body
    foreach ($rule in $policy.sourceRules) {
        if ($rule.pureOnly -and ($null -eq $owner -or -not $planned.ContainsKey($owner) -or -not $planned[$owner].pure)) { continue }
        $textToScan = if ($rule.scanLiterals) { $body } else { $masked }
        foreach ($match in [regex]::Matches($textToScan,$rule.pattern)) {
            $sourceFindings.Add([PSCustomObject]@{Code=$rule.code; Path=$relative; Line=(Get-LineNumber $body $match.Index); Token=$match.Value})
        }
    }
}
$usedExceptions = @{}
foreach ($finding in $sourceFindings) {
    $allowed = @($policy.sourceExceptions | Where-Object {
        $_.path -ceq $finding.Path -and $_.code -ceq $finding.Code -and $_.line -eq $finding.Line -and
        $_.token -ceq $finding.Token -and -not [string]::IsNullOrWhiteSpace($_.reason)
    })
    if ($allowed.Count -eq 1) { $usedExceptions[($finding.Path + ':' + $finding.Code + ':' + $finding.Line)] = $true }
    else { Add-Issue $finding.Code $finding.Path ("line " + $finding.Line) $finding.Token }
}
foreach ($exception in $policy.sourceExceptions) {
    if (-not $usedExceptions.ContainsKey(($exception.path + ':' + $exception.code + ':' + $exception.line))) {
        Add-Issue 'UnusedOrInvalidSourceException' $exception.path 'sourceExceptions' 'Remove stale exceptions or supply exact path/rule/line/token and reason.'
    }
}
if ($sources.Count -eq 0) { $notes.Add('Project-owned C# is not present; source checks are not runtime/compile verification.') }
if ($assemblies.Count -eq 0) { $notes.Add('Actual project asmdefs are not present; planned graph checks run separately.') }
$notes.Add('Only project-owned asmdefs are resolved; package assembly additions require an explicit architecture decision.')
$notes.Add('C# lexical rules require review; aliases, interpolation expressions and semantic/type conversions are not fully analyzed.')
$notes.Add('Inline Markdown local destinations are checked; anchors, reference-style links and external URLs are not resolved.')
$notes.Add('No Scene, Scene metadata/template, build Scene list, Unity, compiler, Test Runner or build was used.')
[PSCustomObject]@{
    MarkdownFiles=$markdown.Count; RelativeLinks=$linkCount
    ActualAssemblies=$assemblies.Count; Asmrefs=$asmrefs.Count; ProjectOwnedScripts=$sources.Count
    SourceExceptionsApplied=$usedExceptions.Count
    ProductDefinitions='See FeatureConfiguration check for actual authored JSON discovery and schema/reference results; policy fixtures are not product content.'
    Errors=@($issues.ToArray()); Limitations=@($notes.ToArray())
} | ConvertTo-Json -Depth 6
if ($issues.Count -gt 0) { exit 1 }
