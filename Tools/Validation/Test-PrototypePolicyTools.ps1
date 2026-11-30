param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$sourcePath=Join-Path $ProjectRoot 'Assets/MorakMorak/Policies/PrototypePolicy.json'
$actualText=[IO.File]::ReadAllText($sourcePath)
$sourceText=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/Fixtures/PrototypePolicyDefinition.json'))
$sourceHash=(Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
$temporaryParent=Join-Path $ProjectRoot '.utmp'
$temporaryRoot=Join-Path $temporaryParent ('PrototypePolicyTools-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($temporaryRoot)|Out-Null
$cases=@(
    @{Name='ActualPolicy';Code='';Raw=$actualText},
    @{Name='Normal';Code='';Edit={}},
    @{Name='Missing';Code='MissingField';Edit={$prototypeCaseValue.PSObject.Properties.Remove('input')}},
    @{Name='Extra';Code='UnknownConfigurationField';Edit={$prototypeCaseValue|Add-Member -NotePropertyName extra -NotePropertyValue 1}},
    @{Name='Duplicate';Code='DuplicatePrototypeContent';Edit={$prototypeCaseValue.automations[1].id=$prototypeCaseValue.automations[0].id}},
    @{Name='ZeroPeriod';Code='NonPositivePrototypeNumber';Edit={$prototypeCaseValue.automations[0].periodSeconds='0'}},
    @{Name='NegativePrice';Code='InvalidSign';Edit={$prototypeCaseValue.automations[0].basePrice='-1'}},
    @{Name='FractionCount';Code='InvalidCount';Edit={$prototypeCaseValue.automations[0].initialCount='1/2'}},
    @{Name='UnknownResource';Code='UnknownPrototypeResource';Edit={$prototypeCaseValue.automations[0].resourceId='resource-0002'}},
    @{Name='WrongKind';Code='PrototypeContentKindMismatch';Edit={$prototypeCaseValue.automations[0].resourceId='automation-0002'}},
    @{Name='FlatPrice';Code='InvalidPricePolicy';Edit={$prototypeCaseValue.automations[0].growthRatio='1'}},
    @{Name='NumericToken';Code='InvalidPrototypeNumber';Edit={$prototypeCaseValue.automations[0].basePrice=10}},
    @{Name='InitialResource';Code='InvalidPrototypeInitialState';Edit={$prototypeCaseValue.resource.initialAmount='1'}},
    @{Name='InitialTap';Code='InvalidPrototypeInitialState';Edit={$prototypeCaseValue.resource.tapAmount='2'}},
    @{Name='TooLarge';Code='NumericLimitExceeded';Edit={$prototypeCaseValue.automations[0].basePrice='1e4096'}},
    @{Name='LayoutSum';Code='InconsistentPrototypeLayout';Edit={$prototypeCaseValue.layout.topWeight='1/5'}},
    @{Name='LayoutHeight';Code='InconsistentPrototypeLayout';Edit={$prototypeCaseValue.layout.minimumHeight='385'}},
    @{Name='InputMode';Code='UnsupportedPrototypeInputPolicy';Edit={$prototypeCaseValue.input.trigger='PointerDown'}},
    @{Name='InputTokenType';Code='UnsupportedPrototypeInputPolicy';Edit={$prototypeCaseValue.input.trigger=$true}},
    @{Name='InputBoolean';Code='UnsupportedPrototypeInputPolicy';Edit={$prototypeCaseValue.input.cancelOnExit='true'}},
    @{Name='Scope';Code='UnsupportedPrototypePolicyScope';Edit={$prototypeCaseValue.scope='product'}},
    @{Name='ScopeType';Code='UnsupportedPrototypePolicyScope';Edit={$prototypeCaseValue.scope=$true}},
    @{Name='Future';Code='UnsupportedPrototypePolicySchema';Edit={$prototypeCaseValue.prototypePolicySchema=2}},
    @{Name='FractionalSettings';Code='';Edit={$prototypeCaseValue.automations[0].basePrice='3/2';$prototypeCaseValue.automations[0].growthRatio='1.25';$prototypeCaseValue.automations[0].production='1/7';$prototypeCaseValue.automations[0].periodSeconds='1/3'}},
    @{Name='DuplicateJson';Code='DuplicateJsonProperty';Raw='{"prototypePolicySchema":1,"prototypePolicySchema":1}'},
    @{Name='Utf8';Code='InvalidConfigurationEncoding';Bytes=[byte[]]@(255)},
    @{Name='CharacterLimit';Code='PrototypePolicyJsonBudgetExceeded';Raw=((' '*262145)+'{}')}
)
$results=[Collections.Generic.List[object]]::new();$errors=[Collections.Generic.List[string]]::new()
try {
    foreach($case in $cases) {
        $prototypeCaseValue=$sourceText|ConvertFrom-Json
        if($case.Edit){& $case.Edit}
        $text=if($case.ContainsKey('Raw')){$case.Raw}else{$prototypeCaseValue|ConvertTo-Json -Depth 12}
        $file=Join-Path $temporaryRoot ($case.Name+'.json')
        if($case.ContainsKey('Bytes')){[IO.File]::WriteAllBytes($file,$case.Bytes)}else{[IO.File]::WriteAllText($file,$text,[Text.UTF8Encoding]::new($false))}
        $before=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File(Join-Path $PSScriptRoot 'Test-PrototypePolicy.ps1') -ProjectRoot $ProjectRoot -PolicyPath $file)
        $exit=$LASTEXITCODE
        $report=($raw -join [Environment]::NewLine)|ConvertFrom-Json
        $after=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        $passed=$before -eq $after -and $report.Errors -is [array]
        if($case.Code){$passed=$passed -and $exit -eq 1 -and $report.Errors.Count -eq 1 -and $report.Errors[0].Code -eq $case.Code -and -not [string]::IsNullOrWhiteSpace($report.Errors[0].Field)}
        else{$passed=$passed -and $exit -eq 0 -and $report.Errors.Count -eq 0}
        $results.Add([pscustomobject]@{Name=$case.Name;Passed=$passed;ExitCode=$exit;Errors=@($report.Errors);SourcePreserved=($before -eq $after)})
        if(-not $passed){$errors.Add('Failed fixture: '+$case.Name)}
    }
    if((Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash -ne $sourceHash){$errors.Add('Actual policy source changed')}
} catch {$errors.Add($_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($temporaryRoot)
    $prefix=[IO.Path]::GetFullPath($temporaryParent).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(-not $resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or -not [IO.Path]::GetFileName($resolved).StartsWith('PrototypePolicyTools-',[StringComparison]::Ordinal)){throw 'Unsafe fixture cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
[pscustomobject]@{Cases=$results.Count;Results=@($results.ToArray());Errors=@($errors.ToArray());Scope='Isolated host CLI fixture/exit-code/diagnostic/source-preservation checks. No Unity, CSharp execution or product source mutation.'}|ConvertTo-Json -Depth 8
if($errors.Count){exit 1}
