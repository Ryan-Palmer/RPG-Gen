<#
.SYNOPSIS
    Build RPGGen, run every tests/*.Tests project, and check formatting with Fantomas.

.DESCRIPTION
    1. dotnet build RPGGen.slnx (warnings are errors).
    2. dotnet run --no-build --project tests/<each>.Tests (Expecto; Engine.Tests replays the compass cassette, no GPU).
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
    [switch] $E2E,

    # Playwright groups run at the same time. Each has its own server, port (the next one up from
    # RPGGEN_E2E_PORT, so that gates run side by side stay in their own blocks of ten) and stories. Which files a group
    # runs, evened out by time, is in tests/e2e/groups.mjs (#299).
    [ValidateRange(1, 6)] [int] $E2EGroups = 4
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
                        'FAIL', "$($needing.Count) files need formatting (run: dotnet fantomas src tests)"
                    }
                    default { 'FAIL', "fantomas error, exit $code" }
                }
            $results += New-Result 'fantomas --check' $outcome $detail $watch.Elapsed.TotalSeconds
        }
    }

    if ($E2E) {
        # Playwright against the fake engine from 127.0.0.1:5081 (no GPU). Browsers and the npm cache live on I:.
        Write-Host "`n=== e2e (Playwright, $E2EGroups groups) ===" -ForegroundColor Cyan
        if (-not $env:PLAYWRIGHT_BROWSERS_PATH) { $env:PLAYWRIGHT_BROWSERS_PATH = 'I:\.cache\ms-playwright' }
        if (-not $env:npm_config_cache) { $env:npm_config_cache = 'I:\.cache\npm' }
        $watch = [Diagnostics.Stopwatch]::StartNew()
        & npm run build | Out-Host
        $code = $LASTEXITCODE
        $passed = 0
        $skipped = 0
        $total = 0
        if ($code -eq 0 -and $build.Code -eq 0) {
            $firstPort = [int]($env:RPGGEN_E2E_PORT ?? 5081)
            $env:RPGGEN_E2E_BUILT = '1'
            # Node looks upwards for it: a worktree uses the main checkout's node_modules.
            $playwright = & node -p "require.resolve('@playwright/test/cli')"
            # How many tests there are: the groups together must account for every one.
            $listed = @(& node $playwright test -c tests/e2e/playwright.config.ts --list) -join "`n"
            if ($listed -match '(?m)^Total: (\d+) tests? in') { $total = [int]$Matches[1] }
            $groups = 1..$E2EGroups | ForEach-Object -ThrottleLimit $E2EGroups -Parallel {
                $port = $using:firstPort + $_ - 1
                $start = [Diagnostics.ProcessStartInfo]::new('node')
                $start.WorkingDirectory = $using:Root
                $start.RedirectStandardOutput = $true
                $start.RedirectStandardError = $true
                $start.StandardOutputEncoding = [Text.Encoding]::UTF8
                $start.Environment['RPGGEN_E2E_PORT'] = "$port"
                Set-Location $using:Root
                $files = @(& node tests/e2e/groups.mjs $_ $using:E2EGroups)
                if ($LASTEXITCODE -ne 0 -or -not $files) {
                    return [pscustomobject]@{ Port = $port; Code = 1; Output = 'tests/e2e/groups.mjs gave no files' }
                }
                foreach ($argument in @($using:playwright, 'test', '-c', 'tests/e2e/playwright.config.ts',
                        "--output=tests/e2e/test-results/$port") + $files) { $start.ArgumentList.Add($argument) }
                $process = [Diagnostics.Process]::Start($start)
                $errors = $process.StandardError.ReadToEndAsync()
                $output = $process.StandardOutput.ReadToEnd()
                $process.WaitForExit()
                [pscustomobject]@{ Port = $port; Code = $process.ExitCode; Output = $output + $errors.Result }
            }
            Remove-Item Env:RPGGEN_E2E_BUILT
            foreach ($group in $groups) {
                Write-Host "--- e2e group on port $($group.Port), exit $($group.Code) ---"
                $group.Output | Out-Host
                if ($group.Output -match '(?m)^\s*(\d+) passed') { $passed += [int]$Matches[1] }
                if ($group.Output -match '(?m)^\s*(\d+) skipped') { $skipped += [int]$Matches[1] }
            }
            $code = @($groups | Where-Object Code -ne 0).Count
            # A group that stops early and still exits 0, or a file in no group, leaves tests unaccounted for.
            if ($total -eq 0 -or $passed + $skipped -ne $total) { $code += 1 }
        }
        elseif ($code -eq 0) { $code = 1 }
        $results += New-Result 'e2e (Playwright)' ($code -eq 0 ? 'pass' : 'FAIL') "$passed passed, $skipped skipped, of $total" $watch.Elapsed.TotalSeconds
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
