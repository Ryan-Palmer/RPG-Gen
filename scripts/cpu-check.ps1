<#
.SYNOPSIS
    #209 STOPGAP check: run Core.Tests many times pinned to some logical processors and count crashes, failures and hangs.

.DESCRIPTION
    On 18 Dec the default mask 5555 (one thread per P-core of the i9-14900K, logical processor 0 included) failed
    51 of 150 runs. Logical processors without 0 failed none. Run this after a BIOS, microcode or Windows change:
    0 failures in 150 runs means the fault is gone, and then the RPGGEN_TEST_AFFINITY block in scripts/test.ps1
    and this script are deleted (docs/DECISIONS.md, 18 Dec, #209). Build first (dotnet build RPGGen.slnx).
    Each run that does not finish within -TimeoutSeconds is stopped and counted as a hang.

.EXAMPLE
    pwsh -File scripts/cpu-check.ps1
    pwsh -File scripts/cpu-check.ps1 -Runs 40 -Mask FFFF0000
#>
[CmdletBinding()]
param(
    [int] $Runs = 150,
    # Hex mask of logical processors.
    [string] $Mask = '5555',
    [int] $TimeoutSeconds = 120
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'tests/RPGGen.Core.Tests/bin/Debug/net11.0/RPGGen.Core.Tests.exe'
$log = Join-Path ([IO.Path]::GetTempPath()) "rpggen-cpu-check.txt"
if (-not (Test-Path $exe)) { throw "Build first: $exe is missing (dotnet build RPGGen.slnx)." }

# Children inherit the affinity of this process.
[Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity = [IntPtr] [Convert]::ToInt64($Mask, 16)

$outcomes =
    foreach ($run in 1..$Runs) {
        $process = Start-Process -FilePath $exe -ArgumentList '--summary' -WorkingDirectory $root -PassThru `
            -WindowStyle Hidden -RedirectStandardOutput $log
        $outcome =
            if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
                $process.Kill($true)
                'hang'
            }
            else {
                switch ($process.ExitCode) {
                    0 { 'pass' }
                    { $_ -in 1, 2, 3 } { 'test failure' }
                    default { 'crash 0x{0:X8}' -f $_ }
                }
            }
        Write-Host ("{0,4} {1}" -f $run, $outcome)
        $outcome
    }

Write-Host "`nMask 0x$Mask, $Runs runs:"
$outcomes | Group-Object | Sort-Object Count -Descending | ForEach-Object { Write-Host ("  {0,4} {1}" -f $_.Count, $_.Name) }
$bad = @($outcomes | Where-Object { $_ -ne 'pass' }).Count
Write-Host "$bad/$Runs runs failed." -ForegroundColor ($bad -eq 0 ? 'Green' : 'Red')
exit ($bad -eq 0 ? 0 : 1)
