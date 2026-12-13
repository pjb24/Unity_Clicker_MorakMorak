param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'), [switch]$JsonReport)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
$checker = Join-Path $PSScriptRoot 'Test-SavePolicy.ps1'
$fixturePath = Join-Path $PSScriptRoot 'Fixtures/SavePolicyCases.json'
$profilePath = Join-Path $root 'AI/00_Project/SAVE_POLICY.json'
$fixtureText = [IO.File]::ReadAllText($fixturePath)
$fixture = $fixtureText | ConvertFrom-Json
$profileText = [IO.File]::ReadAllText($profilePath)
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$directory = Join-Path ([IO.Path]::GetTempPath()) ('MorakMorak-SavePolicyCases-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($directory)
$path = Join-Path $directory 'isolated.json'
$passed = 0

function Edit-SaveCase($Document, [string]$Field, [string]$Operation, $Value) {
    $parts = $Field.Substring(2).Split('/')
    for ($index = 0; $index -lt $parts.Length - 1; $index++) {
        $segment = $parts[$index].Replace('~1','/').Replace('~0','~')
        if ($Document -is [array]) { $Document = $Document[[int]$segment] }
        else { $Document = $Document.$segment }
    }
    $name = $parts[-1].Replace('~1','/').Replace('~0','~')
    if ($Operation -ceq 'remove') { $Document.PSObject.Properties.Remove($name); return }
    $Document | Add-Member -MemberType NoteProperty -Name $name -Value $Value -Force
}

function Write-SaveCase($Case, $Document) {
    $target = if ($Case.target) { $Case.target } else { $Case.field }
    switch ($Case.operation) {
        { $_ -cin @('set','remove') } { Edit-SaveCase $Document $target $Case.operation $Case.value }
        'digits' { Edit-SaveCase $Document $target 'set' ('9' * $Case.length) }
        'reverseRoot' {
            $properties = @($Document.PSObject.Properties)
            [array]::Reverse($properties)
            $reordered = [ordered]@{}
            foreach ($property in $properties) { $reordered.Add($property.Name, $property.Value) }
            $Document = $reordered
        }
    }
    $json = $Document | ConvertTo-Json -Depth 50 -Compress
    switch ($Case.operation) {
        'duplicateOwner' { $json = '{"gameId":"dup", "gameId":"game-0003",' + $json.Substring(1) }
        'trailingComma' { $json = $json.Substring(0, $json.Length - 1) + ',}' }
        'rawVersion' { $json = $json.Replace('"saveSchema":1', ('"saveSchema":' + $Case.value)) }
        'validBom' { $json = [string][char]0xfeff + $json }
        'invalidUtf8' { [IO.File]::WriteAllBytes($path, [byte[]]@(0x7b,0xc0,0xaf,0x7d)); return }
        'invalidBom' { [IO.File]::WriteAllBytes($path, [byte[]]@(0xff,0xfe,0x7b,0x00,0x7d,0x00)); return }
    }
    [IO.File]::WriteAllBytes($path, $utf8.GetBytes($json))
}

try {
    foreach ($kind in @('progress','profile')) {
        foreach ($case in $fixture.($kind+'Cases')) {
            $document = if ($kind -ceq 'progress') { ($fixtureText | ConvertFrom-Json).progress } else { $profileText | ConvertFrom-Json }
            if ($case.usePending) { $document.payload.time.pending = ($fixtureText | ConvertFrom-Json).pending }
            Write-SaveCase $case $document
            $before = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
            if ($kind -ceq 'progress') {
                $report = & $checker -ProjectRoot $root -ProgressPath $path -ExpectedGameId $fixture.gameId -ExpectedSlotId $fixture.slotId
                $successStatus = 'ProgressStructureValidated'
            } else {
                $report = & $checker -ProjectRoot $root -PolicyPath $path
                $successStatus = 'ProfileStructureValidated'
            }
            $exitCode = $LASTEXITCODE
            $result = ($report -join [Environment]::NewLine) | ConvertFrom-Json
            $after = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
            if ($before -cne $after -or $exitCode -ne $case.exit -or $result.RestoreEvaluated -ne $false) {
                throw "Unexpected exit, restore status or byte change for $($case.id): $report"
            }
            if ($case.exit -eq 0) {
                if ($result.Status -cne $successStatus -or $result.Errors.Count -ne 0) {
                    throw "Expected structural success for $($case.id): $report"
                }
            } else {
                $diagnostic = $result.Errors[0]
                if ($result.Status -cne 'Failed' -or $result.Errors.Count -ne 1 -or
                    $diagnostic.Code -cne $case.code -or $diagnostic.Field -cne $case.field -or $diagnostic.InputPath -cne $path -or
                    ($case.offsetUnit -and ($diagnostic.OffsetUnit -cne $case.offsetUnit -or $null -eq $diagnostic.Offset)) -or
                    ($null -ne $case.offset -and $diagnostic.Offset -ne $case.offset)) {
                    throw "Unexpected diagnostic for $($case.id): $report"
                }
            }
            $passed++
        }
    }
}
finally {
    [IO.File]::Delete($path)
    [IO.Directory]::Delete($directory)
}

if ($JsonReport) {
    [pscustomobject]@{Cases=$passed; Errors=@()} | ConvertTo-Json -Depth 3
} else {
    Write-Output "Save policy structure: $passed isolated CLI cases passed."
}
