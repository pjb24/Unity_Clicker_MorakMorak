param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'), [switch]$JsonReport)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
$checker = Join-Path $PSScriptRoot 'Test-OfflinePolicy.ps1'
$fixturePath = Join-Path $PSScriptRoot 'Fixtures/OfflinePolicyCases.json'
$fixtureText = [IO.File]::ReadAllText($fixturePath)
$fixture = $fixtureText | ConvertFrom-Json
$sources = @{
    profile=[IO.File]::ReadAllText((Join-Path $root 'AI/00_Project/OFFLINE_POLICY.json'))
    time=[IO.File]::ReadAllText((Join-Path $root 'AI/00_Project/TIME_POLICY.json'))
    graph=[IO.File]::ReadAllText((Join-Path $root 'Assets/MorakMorak/Configuration/FeatureDependencies.json'))
    definition=[IO.File]::ReadAllText((Join-Path $root 'Assets/MorakMorak/Configuration/PrototypeGame.json'))
}
$utf8 = [Text.UTF8Encoding]::new($false,$true)
$folder = Join-Path ([IO.Path]::GetTempPath()) ('MorakMorak-OfflinePolicy-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($folder)
$paths = @{}
foreach ($key in @('profile','time','graph','definition','evidence')) { $paths[$key] = Join-Path $folder "$key.json" }
$passed = 0

function Edit-OfflineCase($Document, [string[]]$Parts, [int]$Index, $Change) {
    $key = $Parts[$Index].Replace('~1','/').Replace('~0','~')
    if ($Index -lt $Parts.Length - 1) {
        $child = if ($Document -is [array]) { ,$Document[[int]$key] } else { ,$Document.$key }
        $value = Edit-OfflineCase $child $Parts ($Index + 1) $Change
    } else {
        if ($Change.remove) {
            if ($Document -is [array]) {
                $items = [Collections.Generic.List[object]]::new()
                $items.AddRange([object[]]$Document)
                $items.RemoveAt([int]$key)
                return ,$items.ToArray()
            }
            $Document.PSObject.Properties.Remove($key)
            return ,$Document
        }
        $value = $Change.value
        if ($Change.digits) { $value = '9' * $Change.digits }
    }
    if ($Document -is [array]) {
        $Document[[int]$key] = $value
    } else {
        $Document | Add-Member -MemberType NoteProperty -Name $key -Value $value -Force
    }
    return ,$Document
}

function Write-OfflineCaseProfile($Document, $Case) {
    $json = $Document | ConvertTo-Json -Depth 40 -Compress
    switch ($Case.raw) {
        'bom' { $json = [string][char]0xfeff + $json }
        'duplicate' { $json = '{"offlinePolicySchema":1,' + $json.Substring(1) }
        'trailing' { $json = $json.Substring(0,$json.Length - 1) + ',}' }
        'invalidUtf8' { [IO.File]::WriteAllBytes($paths.profile,[byte[]]@(0x7b,0xc0,0xaf,0x7d)); return }
        'policyBudget' { $json += ' ' * 262144 }
    }
    [IO.File]::WriteAllBytes($paths.profile,$utf8.GetBytes($json))
}

function Get-OfflineCaseVersion([string]$Path) {
    $hash = [Security.Cryptography.SHA256]::Create()
    try { [Convert]::ToBase64String($hash.ComputeHash([IO.File]::ReadAllBytes($Path))) }
    finally { $hash.Dispose() }
}

try {
    foreach ($case in $fixture.cases) {
        $documents = @{}
        foreach ($key in $sources.Keys) { $documents[$key] = $sources[$key] | ConvertFrom-Json }
        $documents.evidence = ($fixtureText | ConvertFrom-Json).supported
        $documents.evidence.contentRevision = $documents.definition.contentRevision
        if ($case.definition -ceq 'Initial') {
            $documents.definition.featureFlags = @($documents.definition.featureFlags | Where-Object {
                $_.id -cne 'feature-0003' -and $_.id -cne 'feature-0030'
            })
            $documents.definition.featureFlags += @(
                [pscustomobject]@{id='feature-0003';requested=$true}
                [pscustomobject]@{id='feature-0030';requested=$true}
            )
        } elseif ($case.definition -ceq 'Missing') {
            $documents.definition.featureFlags = @($documents.definition.featureFlags | Where-Object { $_.id -cne 'feature-0003' })
        }
        foreach ($change in $case.changes) {
            $key = $change.file
            $documents[$key] = Edit-OfflineCase $documents[$key] ($change.field.Substring(2).Split('/')) 0 $change
        }
        Write-OfflineCaseProfile $documents.profile $case
        foreach ($key in @('time','graph','definition','evidence')) {
            [IO.File]::WriteAllText($paths[$key],($documents[$key] | ConvertTo-Json -Depth 40 -Compress),$utf8)
        }
        $arguments = @{ProjectRoot=$root; PolicyPath=$paths.profile; TimePolicyPath=$paths.time; GraphPath=$paths.graph}
        if ($case.definition) { $arguments.DefinitionPath = $paths.definition }
        if ($case.evidence) { $arguments.AvailabilityEvidencePath = $paths.evidence }
        $before = @{}
        foreach ($key in $paths.Keys) { $before[$key] = Get-OfflineCaseVersion $paths[$key] }
        $report = & $checker @arguments
        $exitCode = $LASTEXITCODE
        $result = ($report -join [Environment]::NewLine) | ConvertFrom-Json
        foreach ($key in $paths.Keys) {
            if ($before[$key] -cne (Get-OfflineCaseVersion $paths[$key])) { throw "Input changed for $($case.id): $key" }
        }
        if ($exitCode -ne $case.exit -or $result.ProductRuntimeEvaluated -ne $false -or $result.PayoutEvaluated -ne $false) {
            throw "Unexpected exit or runtime status for $($case.id): $report"
        }
        if ($case.exit -eq 0) {
            $rate = $result.Rate.Numerator + '/' + $result.Rate.Denominator
            $cap = if ($null -ne $result.CapSeconds) { $result.CapSeconds.Numerator + '/' + $result.CapSeconds.Denominator }
            if ($result.Status -cne 'ProfileStructureValidated' -or $result.ProfileVersion -cne $before.profile -or
                $rate -cne $case.rate -or $result.CapMode -cne $case.capMode -or $cap -cne $case.cap -or
                $result.SharedTimeCapUnspecified -ne $true -or $result.Errors.Count -ne 0 -or
                $result.InitialProductRequest.Source -cne 'Explicit' -or $result.InitialProductRequest.Requested -ne $true -or
                $result.MissingFeatureRequest.Source -cne 'Default' -or $result.MissingFeatureRequest.Requested -ne $false) {
                throw "Unexpected profile values for $($case.id): $report"
            }
            if ($case.admission) {
                $admission = $result.Admission
                $basis = if ($case.evidence) { 'IsolatedEvidence' } else { 'AuthoringConfiguration' }
                $actual = @($admission.Blockers | ForEach-Object { $_.FeatureId + '/' + $_.Code } | Sort-Object)
                $expected = @($case.admission.blockers | Sort-Object)
                if ($admission.Status -cne $case.admission.status -or $admission.Source -cne $case.admission.source -or
                    $admission.Requested -ne $case.admission.requested -or $admission.Basis -cne $basis -or
                    ($actual -join ',') -cne ($expected -join ',')) {
                    throw "Unexpected admission for $($case.id): $report"
                }
            } elseif ($null -ne $result.Admission) {
                throw "Unexpected admission for $($case.id): $report"
            }
        } else {
            $diagnostic = $result.Errors[0]
            $inputKey = if ($case.input) { $case.input } else { 'profile' }
            if ($result.Status -cne 'Failed' -or $result.Errors.Count -ne 1 -or $diagnostic.Code -cne $case.code -or
                $diagnostic.Field -cne $case.field -or $diagnostic.InputPath -cne $paths[$inputKey] -or
                ($case.offsetUnit -and ($diagnostic.OffsetUnit -cne $case.offsetUnit -or $null -eq $diagnostic.Offset)) -or
                ($null -ne $case.offset -and $diagnostic.Offset -ne $case.offset) -or
                ($case.limit -and $diagnostic.Limit -cne $case.limit)) {
                throw "Unexpected diagnostic for $($case.id): $report"
            }
        }
        $passed++
    }
}
finally {
    foreach ($path in $paths.Values) { [IO.File]::Delete($path) }
    [IO.Directory]::Delete($folder)
}

if ($JsonReport) {
    [pscustomobject]@{Cases=$passed; Errors=@()} | ConvertTo-Json -Depth 3
} else {
    Write-Output "Offline policy structure: $passed isolated CLI cases passed."
}
