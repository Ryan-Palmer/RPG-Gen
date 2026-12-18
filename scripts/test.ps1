<#
.SYNOPSIS
    Build RPGGen, run every tests/*.Tests project, and check formatting with Fantomas.

.DESCRIPTION
    1. dotnet build RPGGen.slnx (warnings are errors).
    2. dotnet run --no-build --project tests/<each>.Tests (Expecto; Engine.Tests replays the compass cassette, no GPU).
       #209 STOPGAP, both parts to be removed once scripts/cpu-check.ps1 passes (docs/DECISIONS.md, 18 Dec):
       a test host that dies with a native crash code (this machine faults on logical processor 0) runs once
       more; the summary lists each such crash, and the project passes only if the rerun passes.
       $env:RPGGEN_TEST_AFFINITY = 'FFFFFFFE' (all but processor 0) or 'FFFF0000' (E-cores) pins the whole run.
    3. dotnet fantomas --check src tests (local tool from dotnet-tools.json).
       The codebase is formatted (#56, 10 Dec), so "needs formatting" fails the run; fix with `dotnet fantomas src tests`.
       A Fantomas error (exit code other than 0 or 99, e.g. a parse failure) is always a failure.

    Exits non-zero if any step fails, after printing a summary.

.EXAMPLE
    pwsh -File scripts/test.ps1
    pwsh -File scripts/test.ps1 -E2E
#>
[CmdletBinding()]
param(
    # Kept so older commands still run: the check is always strict now (#56).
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

# Exit codes of a test host that died natively (#209), not of an Expecto run (0 pass, 1 test failures).
$HostCrashCodes = @{
    -1073741819 = '0xC0000005 access violation'
    -1073741795 = '0xC000001D illegal instruction'
    -1073740791 = '0xC0000409 fail fast'
    -2146234106 = '0x80131506 internal CLR error'
    -2146232797 = '0x80131623 .NET fail fast'
}

# #209 STOPGAP: remove this block, the rerun below and scripts/cpu-check.ps1 once that check passes after the BIOS
# update (docs/DECISIONS.md, 18 Dec). RPGGEN_TEST_AFFINITY (a hex mask of logical processors, e.g. FFFFFFFE for
# all but processor 0) pins this script, and so the build and every test host it starts. Unset: no pinning.
if ($env:RPGGEN_TEST_AFFINITY) {
    $mask = [Convert]::ToInt64($env:RPGGEN_TEST_AFFINITY, 16)
    [Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity = [IntPtr] $mask
    Write-Host "Pinned to processors 0x$($mask.ToString('X')) (RPGGEN_TEST_AFFINITY, #209)." -ForegroundColor Yellow
}

try {
    $results = @()
    $hostCrashes = @()

    $build = Invoke-Step 'build' @('build', 'RPGGen.slnx', '--nologo', '-v', 'minimal')
    $results += New-Result 'build RPGGen.slnx' ($build.Code -eq 0 ? 'pass' : 'FAIL') "exit $($build.Code)" $build.Seconds

    if ($build.Code -eq 0) {
        $projects = Get-ChildItem (Join-Path $Root 'tests') -Directory -Filter '*.Tests' |
            Where-Object { Get-ChildItem $_.FullName -Filter '*.fsproj' } |
            Sort-Object Name
        foreach ($project in $projects) {
            $relative = "tests/$($project.Name)"
            $run = Invoke-Step $project.Name @('run', '--no-build', '--project', $relative)
            if ($HostCrashCodes.ContainsKey($run.Code)) {
                # #209 STOPGAP: the machine faults now and then on logical processor 0, and the test host dies
                # with a native crash code, never a test failure. Run the project once more and say so loudly.
                $crash = "$($HostCrashCodes[$run.Code]) (exit $($run.Code))"
                Write-Host "HOST CRASH in $($project.Name): $crash. Running it once more (#209)." -ForegroundColor Yellow
                $hostCrashes += "$($project.Name): $crash"
                $rerun = Invoke-Step "$($project.Name) (rerun after host crash)" @('run', '--no-build', '--project', $relative)
                $outcome = $rerun.Code -eq 0 ? 'pass' : 'FAIL'
                $detail = "host crash, $crash; rerun exit $($rerun.Code)"
                $results += New-Result $project.Name $outcome $detail ($run.Seconds + $rerun.Seconds)
            }
            else {
                $results += New-Result $project.Name ($run.Code -eq 0 ? 'pass' : 'FAIL') "exit $($run.Code)" $run.Seconds
            }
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
                        'FAIL', "$($needing.Count) files need formatting (run: dotnet fantomas src tests)"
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
    if ($hostCrashes) {
        Write-Host "HOST CRASHES (#209, rerun once; record each on the issue):" -ForegroundColor Yellow
        $hostCrashes | ForEach-Object { Write-Host "  $_" -ForegroundColor Yellow }
    }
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
