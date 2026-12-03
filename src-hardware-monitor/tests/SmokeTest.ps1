param(
    [Parameter(Mandatory = $true)]
    [string] $Executable
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Executable -PathType Leaf)) {
    throw "Hardware monitor executable not found: $Executable"
}

$lines = @(& $Executable --once)
$exitCode = $LASTEXITCODE
if ($exitCode -ne 0) {
    throw "Hardware monitor exited with code $exitCode"
}
if ($lines.Count -ne 1) {
    throw "Expected exactly one JSON line, received $($lines.Count)"
}

try {
    $snapshot = $lines[0] | ConvertFrom-Json -ErrorAction Stop
}
catch {
    throw "Output is not valid JSON: $($_.Exception.Message)"
}

if ($snapshot.schemaVersion -ne 1) {
    throw "Expected schemaVersion 1, received '$($snapshot.schemaVersion)'"
}
if ([string]::IsNullOrWhiteSpace([string]$snapshot.capturedAt)) {
    throw 'capturedAt is missing'
}
if ($null -eq $snapshot.pawnIo -or $snapshot.pawnIo.installed -isnot [bool]) {
    throw 'pawnIo.installed must be a Boolean'
}
if ($null -eq $snapshot.hardware) {
    throw 'hardware array is missing'
}

foreach ($hardware in @($snapshot.hardware)) {
    foreach ($field in @('id', 'name', 'type', 'sensors')) {
        if ($null -eq $hardware.PSObject.Properties[$field]) {
            throw "hardware item is missing '$field'"
        }
    }

    foreach ($sensor in @($hardware.sensors)) {
        foreach ($field in @('name', 'type', 'value')) {
            if ($null -eq $sensor.PSObject.Properties[$field]) {
                throw "sensor item is missing '$field'"
            }
        }
    }
}

Write-Output "PASS: schemaVersion=1, hardware=$(@($snapshot.hardware).Count), one JSON line"
