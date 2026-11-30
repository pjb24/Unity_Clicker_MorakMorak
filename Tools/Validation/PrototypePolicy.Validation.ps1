# Host reference validation. Reuses strict JSON and exact rational host libraries.
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
. (Join-Path $PSScriptRoot 'Test-NumericPolicy.ps1') -ProjectRoot $ProjectRoot -LibraryOnly

function Test-PrototypeValueGraph($Value,[string]$Field,[int]$Depth,$State,[bool]$CountNode=$true) {
    if ($CountNode) {if ($State.Nodes -ge 4096) {Stop-Configuration 'PrototypePolicyBudgetExceeded' $Field};$State.Nodes++}
    if ($Value -is [string]) {
        if ($Value.Length -gt 262144-$State.Characters) {Stop-Configuration 'PrototypePolicyBudgetExceeded' $Field}
        $State.Characters+=$Value.Length
        for ($i=0;$i -lt $Value.Length;$i++) {
            if ([char]::IsHighSurrogate($Value[$i])) {if ($i+1 -ge $Value.Length -or -not [char]::IsLowSurrogate($Value[$i+1])) {Stop-Configuration 'InvalidPrototypeUnicode' $Field};$i++}
            elseif ([char]::IsLowSurrogate($Value[$i])) {Stop-Configuration 'InvalidPrototypeUnicode' $Field}
        }
        return
    }
    if ($Value -is [pscustomobject] -or $Value -is [array]) {
        if ($Depth -ge 8) {Stop-Configuration 'PrototypePolicyBudgetExceeded' $Field}
        if ($Value -is [array]) {for ($i=0;$i -lt $Value.Count;$i++) {Test-PrototypeValueGraph $Value[$i] ($Field+'['+$i+']') ($Depth+1) $State}}
        else {foreach ($property in $Value.PSObject.Properties) {Test-PrototypeValueGraph $property.Name $Field $Depth $State $false;Test-PrototypeValueGraph $property.Value ($Field+'.'+$property.Name) ($Depth+1) $State}}
    }
}
function Get-PrototypeAmount($Value,[string]$Field,[bool]$Positive=$true) {
    if ($Value -isnot [string]) {Stop-Configuration 'InvalidPrototypeNumber' $Field}
    try {$result=Read-Rational $Value} catch {Stop-Configuration $_.Exception.Message $Field}
    if ($Positive -and $result.N.IsZero) {Stop-Configuration 'NonPositivePrototypeNumber' $Field}
    return $result
}
function Assert-PrototypeContentId($Value,[string]$Kind,[string]$Field,$Profile) {
    $category=Assert-ConfigurationId $Value 'content' $Field $Profile
    if ($category.contentKind -cne $Kind) {Stop-Configuration 'PrototypeContentKindMismatch' $Field $Value}
}
function Assert-PrototypeName($Value,[string]$Field) {
    if ($Value -isnot [string] -or [string]::IsNullOrWhiteSpace($Value) -or $Value.Length -gt 128 -or $Value.IndexOfAny([char[]]@(0,10,13)) -ge 0) {Stop-Configuration 'InvalidPrototypeName' $Field}
}
function Assert-PrototypePolicy($Value,$Profile) {
    $script:operationCount=0
    Test-PrototypeValueGraph $Value 'prototype' 0 @{Nodes=0;Characters=0}
    Assert-ConfigurationFields $Value 'prototype' @('prototypePolicySchema','policyRevision','scope','resource','automations','input','layout')
    Assert-ConfigurationVersion $Value.prototypePolicySchema 'prototype.prototypePolicySchema'
    if ($Value.prototypePolicySchema -ne 1) {Stop-Configuration 'UnsupportedPrototypePolicySchema' 'prototype.prototypePolicySchema'}
    Assert-ConfigurationVersion $Value.policyRevision 'prototype.policyRevision'
    if ($Value.scope -isnot [string] -or $Value.scope -cne 'prototype-definition') {Stop-Configuration 'UnsupportedPrototypePolicyScope' 'prototype.scope'}
    Assert-ConfigurationFields $Value.resource 'prototype.resource' @('id','displayName','initialAmount','tapAmount')
    Assert-PrototypeContentId $Value.resource.id 'resource' 'prototype.resource.id' $Profile
    Assert-PrototypeName $Value.resource.displayName 'prototype.resource.displayName'
    $initial=Get-PrototypeAmount $Value.resource.initialAmount 'prototype.resource.initialAmount' $false
    $tap=Get-PrototypeAmount $Value.resource.tapAmount 'prototype.resource.tapAmount'
    if (-not $initial.N.IsZero) {Stop-Configuration 'InvalidPrototypeInitialState' 'prototype.resource.initialAmount'}
    if ((Compare-Rational $tap (New-Rational 1 1)) -ne 0) {Stop-Configuration 'InvalidPrototypeInitialState' 'prototype.resource.tapAmount'}
    if ($Value.automations -isnot [array] -or $Value.automations.Count -lt 1 -or $Value.automations.Count -gt 64) {Stop-Configuration 'PrototypeAutomationBudgetExceeded' 'prototype.automations'}
    $ids=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $null=$ids.Add($Value.resource.id)
    for ($index=0;$index -lt $Value.automations.Count;$index++) {
        $row=$Value.automations[$index];$field='prototype.automations['+$index+']'
        Assert-ConfigurationFields $row $field @('id','displayName','resourceId','basePrice','growthRatio','production','periodSeconds','initialCount')
        Assert-PrototypeContentId $row.id 'automation' ($field+'.id') $Profile
        if (-not $ids.Add($row.id)) {Stop-Configuration 'DuplicatePrototypeContent' ($field+'.id') $row.id}
        Assert-PrototypeName $row.displayName ($field+'.displayName')
        Assert-PrototypeContentId $row.resourceId 'resource' ($field+'.resourceId') $Profile
        if ($row.resourceId -cne $Value.resource.id) {Stop-Configuration 'UnknownPrototypeResource' ($field+'.resourceId') $row.id}
        $null=Get-PrototypeAmount $row.basePrice ($field+'.basePrice')
        $ratio=Get-PrototypeAmount $row.growthRatio ($field+'.growthRatio')
        if ((Compare-Rational $ratio (New-Rational 1 1)) -le 0) {Stop-Configuration 'InvalidPricePolicy' ($field+'.growthRatio') $row.id}
        $null=Get-PrototypeAmount $row.production ($field+'.production')
        $null=Get-PrototypeAmount $row.periodSeconds ($field+'.periodSeconds')
        $count=Get-PrototypeAmount $row.initialCount ($field+'.initialCount') $false
        Use-Operation
        if ($count.D -ne 1) {Stop-Configuration 'InvalidCount' ($field+'.initialCount') $row.id}
    }
    Assert-ConfigurationFields $Value.input 'prototype.input' @('trigger','pointerMode','holdMode','cancelOnExit','cancelOnLayoutChange','maximumMovement','successSeconds','amountLabelSeconds')
    foreach ($pair in @(@('trigger','PointerUp'),@('pointerMode','FirstUntilAllReleased'),@('holdMode','NoRepeat'))) {if ($Value.input.($pair[0]) -isnot [string] -or $Value.input.($pair[0]) -cne $pair[1]) {Stop-Configuration 'UnsupportedPrototypeInputPolicy' ('prototype.input.'+$pair[0])}}
    foreach ($flag in @('cancelOnExit','cancelOnLayoutChange')) {if ($Value.input.$flag -isnot [bool] -or -not $Value.input.$flag) {Stop-Configuration 'UnsupportedPrototypeInputPolicy' ('prototype.input.'+$flag)}}
    foreach ($name in @('maximumMovement','successSeconds','amountLabelSeconds')) {
        $number=Get-PrototypeAmount $Value.input.$name ('prototype.input.'+$name)
        $maximum=if ($name -eq 'maximumMovement') {16384} else {5}
        if ((Compare-Rational $number (New-Rational $maximum 1)) -gt 0) {Stop-Configuration 'PrototypePolicyRangeExceeded' ('prototype.input.'+$name)}
    }
    $dimensionNames=@('minimumWidth','minimumHeight','topMinimum','centerMinimum','bottomMinimum','rowMinimum','touchMinimum')
    $weightNames=@('topWeight','centerWeight','bottomWeight')
    Assert-ConfigurationFields $Value.layout 'prototype.layout' ($dimensionNames+$weightNames)
    $dimensionValues=@{}
    foreach ($name in $dimensionNames) {
        $number=Get-PrototypeAmount $Value.layout.$name ('prototype.layout.'+$name)
        Use-Operation
        if ($number.D -ne 1) {Stop-Configuration 'InvalidCount' ('prototype.layout.'+$name)}
        if ((Compare-Rational $number (New-Rational 16384 1)) -gt 0) {Stop-Configuration 'PrototypePolicyRangeExceeded' ('prototype.layout.'+$name)}
        $dimensionValues[$name]=$number
    }
    $sum=New-Rational 0 1
    foreach ($name in $weightNames) {
        $number=Get-PrototypeAmount $Value.layout.$name ('prototype.layout.'+$name)
        if ((Compare-Rational $number (New-Rational 1 1)) -gt 0) {Stop-Configuration 'InvalidLayoutWeight' ('prototype.layout.'+$name)}
        $sum=Add-Rational $sum $number
    }
    $height=Add-Rational (Add-Rational $dimensionValues.topMinimum $dimensionValues.centerMinimum) $dimensionValues.bottomMinimum
    if ((Compare-Rational $sum (New-Rational 1 1)) -ne 0 -or (Compare-Rational $height $dimensionValues.minimumHeight) -ne 0) {Stop-Configuration 'InconsistentPrototypeLayout' 'prototype.layout'}
    foreach ($name in @('minimumWidth','centerMinimum','bottomMinimum','rowMinimum')) {if ((Compare-Rational $dimensionValues[$name] $dimensionValues.touchMinimum) -lt 0) {Stop-Configuration 'InconsistentPrototypeLayout' ('prototype.layout.'+$name)}}
}
