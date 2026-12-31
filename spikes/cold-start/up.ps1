<# What `dev.ps1 up` says from a cold PC, without touching a real service: a copy of the script with ports of its own (5571 to
   5574), node stand-ins for the programs, and a made-up lms and nvidia-smi. pwsh -File spikes/cold-start/up.ps1 [case,...]
   Exits 1 when a case does not say what it must. #>
param([string[]] $Case = @('cold', 'game', 'eval', 'other', 'own', 'models', 'shared', 'starting', 'stuck', 'broken', 'only'))
$ErrorActionPreference = 'Stop'
$here = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$box = Join-Path $here '.run/cold/up'
$half = Join-Path $PSScriptRoot 'half.mjs'
if (5571..5574 | Where-Object { Get-NetTCPConnection -State Listen -LocalPort $_ -ErrorAction SilentlyContinue }) { throw 'a port of 5571 to 5574 is taken' }
$source = Get-Content -Raw (Join-Path $here 'scripts/dev.ps1')
foreach ($pair in @('1234', '5571'), @('8188', '5572'), @('8766', '5573'), @('5080', '5574')) { $source = $source -replace "\b$($pair[0])\b", $pair[1] }
# The made-up programs. `lms` and `nvidia-smi` as functions stand before any program of that name.
$fakes = @'
function lms {
    Add-Content (Join-Path $env:COLD_BOX 'lms.txt') ($args -join ' ')
    $global:LASTEXITCODE = 0
    if ($args[0] -eq 'server') { Start-Process node -ArgumentList "`"$env:COLD_HALF`"", 5571, 'ok' -WindowStyle Hidden }
    elseif ($args[0] -eq 'load') { Set-Content (Join-Path $env:COLD_BOX 'loaded.txt') '12288 1' }
    elseif ($args[0] -eq 'ps') {
        $file = Join-Path $env:COLD_BOX 'loaded.txt'
        if (Test-Path $file) { $context, $parallel = (Get-Content $file) -split ' '; if (-not $parallel) { return '[{"identifier":"other-model","modelKey":"other-model","contextLength":8192,"parallel":1}]' }; "[{`"identifier`":`"google/gemma-4-26b-a4b-qat`",`"modelKey`":`"google/gemma-4-26b-a4b-qat`",`"status`":`"idle`",`"queued`":0,`"sizeBytes`":1,`"contextLength`":$context,`"parallel`":$parallel}]" } else { '[]' }
    }
}
function nvidia-smi { "$env:COLD_USED, 32607" }
'@
$source = $source -replace '(?m)^Set-StrictMode -Version Latest', ($fakes.Replace('$', '$$') + "`nSet-StrictMode -Version Latest")
$source = $source -replace [regex]::Escape("`$Selected = if"), "foreach (`$one in 'comfyui', 'voice', 'app') { `$Services[`$one].Exe = 'node'; `$Services[`$one].Arguments = @(`$env:COLD_HALF, `$Services[`$one].Port, 'ok'); `$Services[`$one].WorkDir = `$env:COLD_BOX; `$Services[`$one].TimeoutSec = 30 }`nif (`$env:COLD_BROKEN) { `$Services[`$env:COLD_BROKEN].Arguments = @('-e', 'process.exit(3)') }`n`$Selected = if"
$bad = 0
function Try-Up([string] $Name, [int] $Used, [string] $Loaded, [string] $Broken, [string[]] $Says, [string[]] $Never, [scriptblock] $Before, [string[]] $What = @()) {
    if ($Name -notin $Case) { return }
    if (Test-Path $box) { Remove-Item -Recurse -Force $box }
    New-Item -ItemType Directory -Force (Join-Path $box 'scripts') | Out-Null
    Set-Content (Join-Path $box 'scripts/dev.ps1') $source
    $env:COLD_BOX = $box; $env:COLD_HALF = $half; $env:COLD_USED = $Used; $env:COLD_BROKEN = $Broken
    if ($Loaded) { Set-Content (Join-Path $box 'loaded.txt') $Loaded }
    $mine = if ($Before) { & $Before }
    $said = (pwsh -NoProfile -File (Join-Path $box 'scripts/dev.ps1') up @What *>&1 | Out-String)
    $code = $LASTEXITCODE
    # Only the stand-ins listen on these ports: they were free before.
    5571..5574 | ForEach-Object { Get-NetTCPConnection -State Listen -LocalPort $_ -ErrorAction SilentlyContinue } | ForEach-Object { Stop-Process -Id $_.OwningProcess }
    $asked = if (Test-Path (Join-Path $box 'lms.txt')) { Get-Content (Join-Path $box 'lms.txt') | Out-String }
    $wrong = @($Says | Where-Object { $said -notmatch $_ } | ForEach-Object { "does not say: $_" }) + @($Never | Where-Object { "$said`n$asked" -match $_ } | ForEach-Object { "says or does: $_" })
    Write-Host "== $Name (exit $code): $(if ($wrong) { 'WRONG' } else { 'right' })"
    $wrong | ForEach-Object { Write-Host "   $_" }
    if ($wrong) { $script:bad++ }
    if ($wrong -or $env:COLD_SHOW) { Write-Host $said }
    Start-Sleep -Milliseconds 500
}
$page = 'http://127\.0\.0\.1:5574'
$open = "Open $page"
Try-Up cold 3500 '' '' @('loaded', $open) @('Failed')
# A game holds the card: Gemma is not pushed in beside it, the voice and the pictures wait too, and the book can be read.
Try-Up game 18000 '' '' @('18\.0 GB', 'close it', 'up again', $page) @('^load', '\nload', 'comfyui healthy', 'voice healthy')
Try-Up eval 21000 '24576 2' '' @('eval mode', 'mode play', $open) @('\nload', 'Failed')
Try-Up other 21000 '4096 4' '' @('other settings', 'mode play', $page) @('\nload', $open)
Try-Up own 21000 '16384 1' '' @('mode play', $open) @('\nload', 'Not running')
Try-Up shared 21000 '12288 4' '' @('other settings', 'mode play', $page) @('\nload', $open)
Try-Up models 24000 'other-model' '' @('LM Studio holds other models', 'lms unload', $page) @('\nload', 'A game')
# ComfyUI was started a moment ago and is not well yet: it is waited for.
Try-Up starting 21000 '12288 1' '' @('comfyui.*healthy', $open) @('Failed') { Start-Process node -ArgumentList "`"$half`"", 5572, 500, 15 -WindowStyle Hidden; Start-Sleep 1 }
# One that listens and never answers: the book opens all the same, and the program to end is named.
Try-Up stuck 21000 '12288 1' '' @('stuck', 'end process \d+', 'app healthy', 'without', $open) @() { Start-Process node -ArgumentList "`"$half`"", 5572 -WindowStyle Hidden; Start-Sleep 1 }
Try-Up broken 21000 '12288 1' 'voice' @('logs voice', 'without', $open) @()
Try-Up only 21000 '12288 1' '' @('voice healthy') @($open) $null @('voice')
exit $bad
