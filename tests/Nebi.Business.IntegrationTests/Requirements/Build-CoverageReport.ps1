<#
.SYNOPSIS
    Validates the business requirement catalogue and generates the coverage totals.

.DESCRIPTION
    The catalogue (business-requirements.psv) is the single source of truth. This script never
    accepts a number that was typed by hand: every total, every percentage and every traceability
    row is derived from the catalogue, the .feature files and the TRX produced by the last run.

    It fails - loudly, with a non-zero exit code - when any of these is not true:

      * every requirement identifier is unique;
      * every status is one of the agreed values;
      * every scenario a requirement cites exists in a feature file;
      * every cited scenario was actually executed in the recorded run;
      * every requirement marked as passing cites only scenarios that passed.

    A requirement that is properly tested but failing counts towards coverage and not towards the
    pass rate, which is why the two percentages are reported separately.

.OUTPUTS
    Nebi_Requirements_Traceability.md and a totals block written to the console for the coverage
    report. Nothing else is modified.
#>

[CmdletBinding()]
param(
    [string] $Catalogue = (Join-Path $PSScriptRoot 'business-requirements.psv'),
    [string] $FeatureDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Features'),
    [string] $TrxPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'TestResults\Nebi.Business.IntegrationTests.trx'),
    [string] $TraceabilityOut = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Nebi_Requirements_Traceability.md')
)

$ErrorActionPreference = 'Stop'

$KnownStatuses = @(
    'FullyCoveredAndPassed',
    'CoveredButFailed',
    'PartiallyCovered',
    'NotCovered',
    'Blocked',
    'BusinessDecisionRequired'
)

# Statuses that count as "the requirement is exercised by executable scenarios".
$CoveringStatuses = @('FullyCoveredAndPassed', 'CoveredButFailed')

# ---- the catalogue ---------------------------------------------------------------------------

$requirements = Import-Csv -Path $Catalogue -Delimiter '|'
if ($requirements.Count -eq 0) { throw "The catalogue at $Catalogue is empty." }

$problems = New-Object System.Collections.Generic.List[string]

$duplicates = $requirements | Group-Object Id | Where-Object { $_.Count -gt 1 }
foreach ($duplicate in $duplicates) {
    $problems.Add("Requirement id '$($duplicate.Name)' appears $($duplicate.Count) times.")
}

foreach ($requirement in $requirements) {
    if ($KnownStatuses -notcontains $requirement.Status) {
        $problems.Add("$($requirement.Id): unknown status '$($requirement.Status)'.")
    }
    if ([string]::IsNullOrWhiteSpace($requirement.Scenarios) -and $CoveringStatuses -contains $requirement.Status) {
        $problems.Add("$($requirement.Id): status '$($requirement.Status)' but no scenario is cited.")
    }
}

# ---- the scenarios that exist ------------------------------------------------------------------

$declared = @{}
$titles = @{}
foreach ($file in Get-ChildItem -Path $FeatureDirectory -Filter '*.feature') {
    $feature = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
    foreach ($line in Get-Content -LiteralPath $file.FullName) {
        if ($line -match '^\s*Scenario(?: Outline)?:\s*(.+?)\s*$') {
            $title = $Matches[1]
            $declared["$feature::$title"] = $true

            # A TRX reports a scenario by its title alone, so two scenarios sharing one title
            # could not be told apart when matching a requirement to its result.
            if ($titles.ContainsKey($title)) {
                $problems.Add("Scenario title '$title' is used by both $($titles[$title]) and $feature.")
            }
            $titles[$title] = $feature
        }
    }
}

# ---- the scenarios that ran --------------------------------------------------------------------

$executed = @{}
if (Test-Path -LiteralPath $TrxPath) {
    [xml] $trx = Get-Content -LiteralPath $TrxPath
    $namespace = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }

    foreach ($result in (Select-Xml -Xml $trx -XPath '//t:UnitTestResult' -Namespace $namespace)) {
        $name = $result.Node.testName
        # An outline case is reported as "Title(param: ..., ...)"; the title is what a
        # requirement cites, so the parameters are trimmed off.
        $title = ($name -replace '\(.*$', '').Trim()
        if (-not $executed.ContainsKey($title)) {
            $executed[$title] = [pscustomobject]@{ Total = 0; Passed = 0 }
        }
        $executed[$title].Total++
        if ($result.Node.outcome -eq 'Passed') { $executed[$title].Passed++ }
    }
} else {
    $problems.Add("No TRX at $TrxPath. Run the suite before generating the report.")
}

# ---- validate every citation --------------------------------------------------------------------

foreach ($requirement in $requirements) {
    if ([string]::IsNullOrWhiteSpace($requirement.Scenarios)) { continue }

    foreach ($reference in ($requirement.Scenarios -split ';')) {
        $reference = $reference.Trim()
        if ($reference -eq '') { continue }

        if (-not $declared.ContainsKey($reference)) {
            $problems.Add("$($requirement.Id): cites '$reference', which is not a scenario in any feature file.")
            continue
        }

        $title = ($reference -split '::', 2)[1]

        if (-not $executed.ContainsKey($title)) {
            $problems.Add("$($requirement.Id): cites '$reference', which was not executed in the recorded run.")
            continue
        }

        if ($requirement.Status -eq 'FullyCoveredAndPassed' -and $executed[$title].Passed -ne $executed[$title].Total) {
            $problems.Add(
                "$($requirement.Id): marked FullyCoveredAndPassed but '$title' had " +
                "$($executed[$title].Total - $executed[$title].Passed) failing case(s).")
        }
    }
}

# ---- totals, all derived ------------------------------------------------------------------------

$total = $requirements.Count
$byStatus = @{}
foreach ($status in $KnownStatuses) {
    $byStatus[$status] = @($requirements | Where-Object { $_.Status -eq $status }).Count
}

$covered = @($requirements | Where-Object { $CoveringStatuses -contains $_.Status }).Count
$passing = $byStatus['FullyCoveredAndPassed']

$cases = 0; $casesPassed = 0; $casesFailed = 0
foreach ($entry in $executed.Values) {
    $cases += $entry.Total
    $casesPassed += $entry.Passed
}
$casesFailed = $cases - $casesPassed

function Percent([int] $part, [int] $whole) {
    if ($whole -eq 0) { return '0.0' }
    return ([math]::Round(100.0 * $part / $whole, 1)).ToString('0.0')
}

# ---- traceability document -----------------------------------------------------------------------

$lines = New-Object System.Collections.Generic.List[string]
$dash = [char]0x2014
$lines.Add("# Nebi $dash requirements traceability")
$lines.Add('')
$lines.Add('Generated by `Requirements/Build-CoverageReport.ps1` from `Requirements/business-requirements.psv`,')
$lines.Add('the feature files and the TRX of the recorded run. Every row was checked: the scenario exists,')
$lines.Add('it was executed, and - for a requirement marked as passing - every case of it passed.')
$lines.Add('')
$lines.Add("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
$lines.Add('')
$lines.Add("| Requirement | Area | Statement | Status | Scenarios | Cases | Passed |")
$lines.Add("| --- | --- | --- | --- | --- | --- | --- |")

foreach ($requirement in ($requirements | Sort-Object Id)) {
    $references = @($requirement.Scenarios -split ';' | Where-Object { $_.Trim() -ne '' })
    $caseCount = 0
    $passedCount = 0
    foreach ($reference in $references) {
        $title = ($reference.Trim() -split '::', 2)[1]
        if ($executed.ContainsKey($title)) {
            $caseCount += $executed[$title].Total
            $passedCount += $executed[$title].Passed
        }
    }

    $tick = [char]96
    $shown = ($references | ForEach-Object { $tick + $_.Trim() + $tick }) -join '<br>'
    $lines.Add("| $($requirement.Id) | $($requirement.Area) | $($requirement.Requirement) | $($requirement.Status) | $shown | $caseCount | $passedCount |")
}

$lines.Add('')
$lines.Add('## Totals')
$lines.Add('')
$lines.Add('| Measure | Value |')
$lines.Add('| --- | --- |')
$lines.Add("| Total agreed business requirements | $total |")
foreach ($status in $KnownStatuses) {
    $lines.Add("| $status | $($byStatus[$status]) |")
}
$lines.Add("| Executed test cases (TRX) | $cases |")
$lines.Add("| Passed | $casesPassed |")
$lines.Add("| Failed | $casesFailed |")
$lines.Add("| Business requirement coverage | $(Percent $covered $total) % |")
$lines.Add("| Business requirement pass rate | $(Percent $passing $total) % |")
$lines.Add("| Test execution pass rate | $(Percent $casesPassed $cases) % |")

Set-Content -LiteralPath $TraceabilityOut -Value $lines -Encoding utf8

# ---- report to the console --------------------------------------------------------------------------

Write-Host ''
Write-Host "Requirements              : $total"
foreach ($status in $KnownStatuses) {
    Write-Host ("  {0,-26}: {1}" -f $status, $byStatus[$status])
}
Write-Host "Scenarios declared        : $($declared.Count)"
Write-Host "Scenario titles executed  : $($executed.Count)"
Write-Host "Executed cases            : $cases (passed $casesPassed, failed $casesFailed)"
Write-Host ''
Write-Host "Business requirement coverage : $(Percent $covered $total) %  ($covered of $total)"
Write-Host "Business requirement pass rate: $(Percent $passing $total) %  ($passing of $total)"
Write-Host "Test execution pass rate      : $(Percent $casesPassed $cases) %  ($casesPassed of $cases)"
Write-Host ''
Write-Host "Traceability written to $TraceabilityOut"

if ($problems.Count -gt 0) {
    Write-Host ''
    Write-Host "VALIDATION FAILED - $($problems.Count) problem(s):" -ForegroundColor Red
    foreach ($problem in $problems) { Write-Host "  - $problem" -ForegroundColor Red }
    exit 1
}

Write-Host 'Validation passed: ids unique, statuses known, every cited scenario exists, ran and agrees with its status.'
exit 0
