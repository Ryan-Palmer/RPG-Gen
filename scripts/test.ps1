<#
.SYNOPSIS
    Build RPGGen, run every tests/*.Tests project, and check formatting with Fantomas.

.DESCRIPTION
    1. dotnet build RPGGen.slnx (warnings are errors).
    2. dotnet run --no-build --project tests/<each>.Tests (Expecto; Engine.Tests replays the compass cassette, no GPU).
    3. dotnet fantomas --check src tests (local tool from dotnet-tools.json).
       The codebase has not been formatted with Fantomas yet, so "needs formatting" is a warning unless -StrictFormat.
       A Fantomas error (exit code other than 0 or 99, e.g. a parse failure) is always a failure.

    Exits non-zero if any step fails, after printing a summary.

.EXAMPLE
    pwsh -File scripts/test.ps1
    pwsh -File scripts/test.ps1 -StrictFormat
    pwsh -File scripts/test.ps1 -E2E
#>
[CmdletBinding()]
param(
    # Treat "files need formatting" as a failure instead of a warning.
    [switch] $StrictFormat,

    # Skip the Fantomas check.
    [switch] $NoFormat,

    # Also compile the page (tsc) and run the Playwright tests (needs `npm install` once; see package.json).
    [switch] $E2E
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Root = Split-Path $PSScriptRoot -Parent
Push-Location $Root

function New-Result([string] $Step, [string] $Outcome, [string] $Detail, [double] $Seconds) {
    [pscustomobject]@{ Step = $Step; Outcome = $Outcome; Seconds = [math]::Round($Seconds, 1); Detail = $Detail }
}

# Runs a native command, streaming its output; returns its exit code and duration.
function Invoke-Step([string] $Title, [string[]] $Arguments) {
    Write-Host "`n=== $Title ===" -ForegroundColor Cyan
    Write-Host "dotnet $($Arguments -join ' ')"
    $watch = [Diagnostics.Stopwatch]::StartNew()
    & dotnet @Arguments | Out-Host
    [pscustomobject]@{ Code = $LASTEXITCODE; Seconds = $watch.Elapsed.TotalSeconds }
}

try {
    $results = @()

    $build = Invoke-Step 'build' @('build', 'RPGGen.slnx', '--nologo', '-v', 'minimal')
    $results += New-Result 'build RPGGen.slnx' ($build.Code -eq 0 ? 'pass' : 'FAIL') "exit $($build.Code)" $build.Seconds

    if ($build.Code -eq 0) {
        $projects = Get-ChildItem (Join-Path $Root 'tests') -Directory -Filter '*.Tests' |
            Where-Object { Get-ChildItem $_.FullName -Filter '*.fsproj' } |
            Sort-Object Name
        foreach ($project in $projects) {
            $relative = "tests/$($project.Name)"
            $run = Invoke-Step $project.Name @('run', '--no-build', '--project', $relative)
            $results += New-Result $project.Name ($run.Code -eq 0 ? 'pass' : 'FAIL') "exit $($run.Code)" $run.Seconds
        }
    }
    else {
        $results += New-Result 'tests' 'SKIP' 'build failed' 0
    }

    if ($NoFormat) {
        $results += New-Result 'fantomas --check' 'SKIP' '-NoFormat' 0
    }
    else {
        Write-Host "`n=== fantomas --check src tests ===" -ForegroundColor Cyan
        $watch = [Diagnostics.Stopwatch]::StartNew()
        & dotnet tool restore | Out-Null
        if ($LASTEXITCODE -ne 0) {
            $results += New-Result 'fantomas --check' 'FAIL' 'dotnet tool restore failed' $watch.Elapsed.TotalSeconds
        }
        else {
            $output = @(& dotnet fantomas --check src tests 2>&1 | ForEach-Object { "$_" })
            $code = $LASTEXITCODE
            $needing = @($output | Where-Object { $_ -match 'needs formatting' })
            $output | Where-Object { $_ -notmatch 'needs formatting' } | Out-Host
            if ($needing) {
                Write-Host "Files needing formatting:"
                $needing | ForEach-Object { Write-Host "  $_" }
            }
            $outcome, $detail =
                switch ($code) {
                    0 { 'pass', 'all files formatted' }
                    99 {
                        if ($StrictFormat) { 'FAIL', "$($needing.Count) files need formatting" }
                        else { 'warn', "$($needing.Count) files need formatting (warning only; -StrictFormat to fail)" }
                    }
                    default { 'FAIL', "fantomas error, exit $code" }
                }
            $results += New-Result 'fantomas --check' $outcome $detail $watch.Elapsed.TotalSeconds
        }
    }

    if ($E2E) {
        # Playwright against the fake engine on 127.0.0.1:5081 (no GPU). Browsers and the npm cache live on I:.
        Write-Host "`n=== e2e (npm run test:e2e) ===" -ForegroundColor Cyan
        if (-not $env:PLAYWRIGHT_BROWSERS_PATH) { $env:PLAYWRIGHT_BROWSERS_PATH = 'I:\.cache\ms-playwright' }
        if (-not $env:npm_config_cache) { $env:npm_config_cache = 'I:\.cache\npm' }
        $watch = [Diagnostics.Stopwatch]::StartNew()
        & npm run test:e2e | Out-Host
        $code = $LASTEXITCODE
        $results += New-Result 'e2e (Playwright)' ($code -eq 0 ? 'pass' : 'FAIL') "exit $code" $watch.Elapsed.TotalSeconds
    }

    Write-Host "`n=== summary ===" -ForegroundColor Cyan
    $results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
    $failed = @($results | Where-Object Outcome -eq 'FAIL')
    if ($failed) {
        Write-Host "FAILED: $(($failed | ForEach-Object Step) -join ', ')" -ForegroundColor Red
        exit 1
    }
    Write-Host 'All steps passed.' -ForegroundColor Green
    exit 0
}
finally {
    Pop-Location
}
