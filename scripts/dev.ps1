<#
.SYNOPSIS
    Start, stop and inspect RPGGen's local services: LM Studio, ComfyUI, the voice sidecar and the app server.

.DESCRIPTION
    dev.ps1 up     [service...]   Start each service whose port is not already answering, wait for its health check,
                                  log to .run/logs/<service>.log and record the listening PID in .run/pids/<service>.pid.
                                  For LM Studio: `lms server start` if the server is down, then load Gemma unless it is
                                  already loaded with the expected context and parallel settings. When Gemma is to be
                                  loaded and another program (a game) holds too much of the graphics card, nothing that needs the card is started,
                                  only the app, where saved stories can be read. Ends with the address to open, or with
                                  what to do.
    dev.ps1 down   [service...]   Stop only what dev.ps1 started: a recorded PID that still listens on its service's
                                  port. Never stops anything else. LM Studio is stopped with `lms server stop` (and the
                                  model unloaded) only if dev.ps1 started the server (and loaded the model).
    dev.ps1 status [service...]   Health of each service, the PIDs dev.ps1 owns, LM Studio's loaded models, GPU memory
                                  against the 30.5 GB target and 31.5 GB ceiling. Read-only.
    dev.ps1 logs   [service]      Tail a service's log (-Tail N, -Follow). Without a service, list the logs.
    dev.ps1 mode   play|eval      Reload Gemma in a mode (#170): play is context 12288, parallel 1 (the app, latency);
                                  eval is context 24576, parallel 2 (two evals side by side). Unloads only Gemma, and
                                  only when it is the one copy, idle, with nothing queued; then loads it with the
                                  mode's settings and checks them. Does nothing when Gemma is already in that mode.

    Services: lmstudio (1234), comfyui (8188), voice (8766), app (5080). Default: all, started in that order and
    stopped in reverse. -WhatIf shows what up/down would do without starting, stopping or writing anything.

.EXAMPLE
    pwsh -File scripts/dev.ps1 up
    pwsh -File scripts/dev.ps1 up voice -WhatIf
    pwsh -File scripts/dev.ps1 status
    pwsh -File scripts/dev.ps1 logs comfyui -Tail 100
    pwsh -File scripts/dev.ps1 mode eval -WhatIf
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Position = 0)]
    [ValidateSet('up', 'down', 'status', 'logs', 'mode')]
    [string] $Command = 'status',

    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [ValidateSet('lmstudio', 'comfyui', 'voice', 'app', 'play', 'eval')]
    [string[]] $Service,

    # Lines to show for `logs`.
    [int] $Tail = 60,

    # Keep following the log (`logs` only).
    [switch] $Follow
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$script:Cmdlet = $PSCmdlet
# Load NetTCPIP now, outside -WhatIf, so its alias set-up does not print "What if" lines.
$savedWhatIf = $WhatIfPreference; $WhatIfPreference = $false
Import-Module NetTCPIP -ErrorAction SilentlyContinue
$WhatIfPreference = $savedWhatIf

$Root = Split-Path $PSScriptRoot -Parent
$RunDir = Join-Path $Root '.run'
$LogDir = Join-Path $RunDir 'logs'
$PidDir = Join-Path $RunDir 'pids'

$Model = 'google/gemma-4-26b-a4b-qat'
# The two ways Gemma is loaded (#170; the same pairs as src/RPGGen.Eval/ModelGuard.fs). `up` loads play.
$Modes = [ordered]@{
    play = @{ Context = 12288; Parallel = 1 }
    eval = @{ Context = 24576; Parallel = 2 }
}
$ModelContext = $Modes.play.Context
$ModelParallel = $Modes.play.Parallel

# The mode a loaded instance is in, or $null.
function Get-ModeOf($Instance) {
    foreach ($name in $Modes.Keys) {
        if ($Instance.contextLength -eq $Modes[$name].Context -and $Instance.parallel -eq $Modes[$name].Parallel) { return $name }
    }
    $null
}

$ModeNames = @($Service | Where-Object { $_ -in $Modes.Keys })
if ($Command -eq 'mode') {
    if ($ModeNames.Count -ne 1 -or @($Service).Count -ne 1) { Write-Host 'Usage: dev.ps1 mode play|eval [-WhatIf]' -ForegroundColor Red; exit 2 }
}
elseif ($ModeNames) { Write-Host "'$($ModeNames -join ', ')' is a mode, not a service: dev.ps1 mode play|eval" -ForegroundColor Red; exit 2 }

# GPU budget in nvidia-smi units (MiB; the card's 32607 MiB is what the docs call 32.6 GB).
$VramTargetMiB = 30500
$VramCeilingMiB = 31500
# What Gemma takes in play mode (docs/phase0-findings.md: about 16 GB).
$ModelMiB = 16500

$ComfyHome = 'C:\Users\Ryan\AppData\Local\Comfy-Desktop\ComfyUI-Installs\ComfyUI'
$ComfyPython = 'I:\ComfyUI Docs\.venv\Scripts\python.exe'
$ComfyUser = Join-Path $RunDir 'comfy-user'

# One entry per service, in start order. Launch-based services give Exe/Arguments/WorkDir/Env.
$Services = [ordered]@{
    lmstudio = @{
        Port = 1234
        Health = 'http://127.0.0.1:1234/v1/models'
        TimeoutSec = 60
    }
    comfyui = @{
        Port = 8188
        Health = 'http://127.0.0.1:8188/system_stats'
        TimeoutSec = 180
        Exe = $ComfyPython
        Arguments = @(
            '-s', 'ComfyUI\main.py',
            '--base-directory', 'I:/ComfyUI Docs',
            '--user-directory', $ComfyUser,
            '--database-url', "sqlite:///$(($ComfyUser -replace '\\', '/'))/comfyui.db",
            '--input-directory', (Join-Path $RunDir 'comfy-input'),
            '--output-directory', (Join-Path $RunDir 'comfy-output'),
            '--extra-model-paths-config', (Join-Path $Root 'comfy\words.yaml'),
            '--listen', '127.0.0.1', '--port', '8188')
        WorkDir = $ComfyHome
        Dirs = @($ComfyUser, (Join-Path $RunDir 'comfy-input\rpggen'), (Join-Path $RunDir 'comfy-output\words'))
        # Its own copies of our pictures too: each story has its own, and no copy outlives a deleted story.
        Clear = @(
            (Join-Path $RunDir 'comfy-output\words\*.safetensors'),
            (Join-Path $RunDir 'comfy-output\rpggen_*.png'),
            (Join-Path $RunDir 'comfy-input\rpggen\*.png'))
        Env = @{ PYTHONUNBUFFERED = '1' }
    }
    voice = @{
        Port = 8766
        Health = 'http://127.0.0.1:8766/health'
        TimeoutSec = 300
        Exe = Join-Path $Root 'voice\.venv\Scripts\python.exe'
        Arguments = @('-m', 'uvicorn', 'server:app', '--app-dir', 'voice', '--host', '127.0.0.1', '--port', '8766')
        WorkDir = $Root
        Env = @{ HF_HOME = 'I:\.cache\huggingface'; HF_HUB_OFFLINE = '1'; PYTHONUNBUFFERED = '1' }
    }
    app = @{
        Port = 5080
        Health = 'http://127.0.0.1:5080/api/stories'
        TimeoutSec = 300
        Exe = 'dotnet'
        Arguments = @('run', '--project', 'src/RPGGen.Server')
        WorkDir = $Root
        Env = @{}
    }
}

$Selected = if ($Command -eq 'mode') { @('lmstudio') } elseif ($Service) { @($Services.Keys | Where-Object { $_ -in $Service }) } else { @($Services.Keys) }

# ---------------------------------------------------------------------------------------------------------------------
# Every side effect goes through here, so -WhatIf covers all of them.

function Invoke-Change([string] $Target, [string] $Action, [scriptblock] $Change) {
    if ($script:Cmdlet.ShouldProcess($Target, $Action)) { & $Change | Out-Null; return $true }
    return $false
}

# ---------------------------------------------------------------------------------------------------------------------
# Read-only probes.

function Get-ListenerPids([int] $Port) {
    @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique)
}

function Test-Health([string] $Url, [int] $TimeoutSec = 3) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try {
        $response = Invoke-WebRequest -Uri $Url -TimeoutSec $TimeoutSec -UseBasicParsing -SkipHttpErrorCheck
        [pscustomobject]@{ Ok = ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300); Code = $response.StatusCode; Ms = $watch.ElapsedMilliseconds }
    }
    catch {
        [pscustomobject]@{ Ok = $false; Code = 'no answer'; Ms = $watch.ElapsedMilliseconds }
    }
}

function Get-PidFile([string] $Name) { Join-Path $PidDir "$Name.pid" }

function Get-RecordedPid([string] $Name) {
    $file = Get-PidFile $Name
    if (-not (Test-Path $file)) { return $null }
    $text = (Get-Content $file -TotalCount 1).Trim()
    $value = 0
    if ([int]::TryParse($text, [ref] $value)) { $value } else { $null }
}

# What `down` may stop: the recorded PID, only if it still listens on the service's port.
function Get-StopDecision([Nullable[int]] $Recorded, [int[]] $Listeners) {
    if ($null -eq $Recorded) { 'not-ours' }
    elseif ($Recorded -in $Listeners) { 'stop' }
    else { 'stale' }
}

# True if $ProcessId is $AncestorId or descends from it (walks ParentProcessId).
function Test-Descendant([int] $ProcessId, [int] $AncestorId) {
    $parents = @{}
    Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId |
        ForEach-Object { $parents[[int] $_.ProcessId] = [int] $_.ParentProcessId }
    $current = $ProcessId
    foreach ($step in 1..32) {
        if ($current -eq $AncestorId) { return $true }
        if (-not $parents.ContainsKey($current) -or $parents[$current] -eq $current -or $parents[$current] -eq 0) { return $false }
        $current = $parents[$current]
    }
    $false
}

function Get-LoadedModels {
    try { @((lms ps --json 2>$null) -join "`n" | ConvertFrom-Json) } catch { @() }
}

function Get-Gpu {
    try {
        $line = nvidia-smi --query-gpu=memory.used,memory.total --format=csv,noheader,nounits 2>$null | Select-Object -First 1
        $used, $total = $line -split ',' | ForEach-Object { [int] $_.Trim() }
        [pscustomobject]@{ UsedMiB = $used; TotalMiB = $total }
    }
    catch { $null }
}

function Format-GB([int] $MiB) { '{0:N1} GB' -f ($MiB / 1000) }

function Write-Gpu {
    $gpu = Get-Gpu
    if (-not $gpu) { Write-Host 'GPU: nvidia-smi unavailable' -ForegroundColor Yellow; return }
    $verdict, $colour =
        if ($gpu.UsedMiB -gt $VramCeilingMiB) { 'OVER THE 31.5 GB CEILING', 'Red' }
        elseif ($gpu.UsedMiB -gt $VramTargetMiB) { 'over the 30.5 GB target (ceiling 31.5 GB)', 'Yellow' }
        else { "within the 30.5 GB target ($(Format-GB ($VramTargetMiB - $gpu.UsedMiB)) headroom)", 'Green' }
    Write-Host ("GPU: {0} used of {1}; {2}" -f (Format-GB $gpu.UsedMiB), (Format-GB $gpu.TotalMiB), $verdict) -ForegroundColor $colour
}

# ---------------------------------------------------------------------------------------------------------------------
# status

function Show-Status {
    $rows = foreach ($name in $Selected) {
        $spec = $Services[$name]
        $listeners = Get-ListenerPids $spec.Port
        $health = if ($listeners) { Test-Health $spec.Health } else { [pscustomobject]@{ Ok = $false; Code = '-'; Ms = 0 } }
        $recorded = Get-RecordedPid $name
        $owned = switch (Get-StopDecision $recorded $listeners) {
            'stop' { "yes (PID $recorded)" }
            'stale' { "stale pid file ($recorded)" }
            default { 'no' }
        }
        $listenerText = if ($listeners) {
            ($listeners | ForEach-Object {
                $process = Get-Process -Id $_ -ErrorAction SilentlyContinue
                if ($process) { "$_ $($process.ProcessName)" } else { "$_" }
            }) -join ', '
        } else { '-' }
        [pscustomobject]@{
            Service = $name
            Port = $spec.Port
            Listening = $listenerText
            Health = if ($health.Ok) { "ok ($($health.Code), $($health.Ms) ms)" } elseif ($listeners) { "FAIL ($($health.Code))" } else { 'down' }
            'Started by dev.ps1' = $owned
        }
    }
    $rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Host

    if ('lmstudio' -in $Selected) {
        $models = Get-LoadedModels
        if ($models) {
            Write-Host 'LM Studio models loaded:'
            $models | ForEach-Object {
                [pscustomobject]@{
                    Identifier = $_.identifier
                    Status = $_.status
                    Size = '{0:N2} GB' -f ($_.sizeBytes / 1e9)
                    Context = $_.contextLength
                    Parallel = $_.parallel
                    Queued = $_.queued
                    Mode = if ($_.modelKey -eq $Model) { $mode = Get-ModeOf $_; if ($mode) { $mode } else { "NONE (play: -c $($Modes.play.Context) --parallel $($Modes.play.Parallel); eval: -c $($Modes.eval.Context) --parallel $($Modes.eval.Parallel))" } } else { 'not ours' }
                }
            } | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
        }
        else { Write-Host 'LM Studio models loaded: none (or lms unavailable)' }
        if ((Get-StopDecision (Get-RecordedPid 'lmstudio-model') (Get-ListenerPids 1234)) -eq 'stop') { Write-Host "Model loaded by dev.ps1: $Model" }
    }

    if (Get-ListenerPids 8765) { Write-Host "Note: port 8765 (Holly's monitor) is listening. Holly and RPGGen cannot run together." -ForegroundColor Yellow }
    Write-Gpu
}

# ---------------------------------------------------------------------------------------------------------------------
# up

# Set when another program holds so much of the card that Gemma does not fit: nothing else that needs the card is started.
$script:CardTaken = $false
# The other models LM Studio holds then.
$script:OtherModels = @()

function Format-Argument([string] $Value) { if ($Value -match '[\s"]') { '"' + ($Value -replace '"', '\"') + '"' } else { $Value } }

function Wait-Healthy([string] $Name, [hashtable] $Spec, $Launcher) {
    $deadline = (Get-Date).AddSeconds($Spec.TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        if ((Get-ListenerPids $Spec.Port) -and (Test-Health $Spec.Health).Ok) { return $true }
        if ($Launcher -and $Launcher.HasExited) {
            Write-Host "  $Name exited (code $($Launcher.ExitCode)) before answering." -ForegroundColor Red
            return $false
        }
        Start-Sleep -Milliseconds 1000
    }
    Write-Host "  $Name did not pass its health check within $($Spec.TimeoutSec) s." -ForegroundColor Red
    $false
}

function Show-LogTail([string] $Name, [int] $Lines = 20) {
    $log = Join-Path $LogDir "$Name.log"
    if (Test-Path $log) { Write-Host "  last lines of $log`:"; Get-Content $log -Tail $Lines | ForEach-Object { Write-Host "    $_" } }
}

function Start-Launched([string] $Name) {
    $spec = $Services[$Name]
    $exePath = if ([IO.Path]::IsPathRooted($spec.Exe)) { $spec.Exe } else { (Get-Command $spec.Exe -ErrorAction SilentlyContinue)?.Source }
    if (-not $exePath -or -not (Test-Path $exePath)) { Write-Host "  $Name`: executable not found: $($spec.Exe)" -ForegroundColor Red; return $false }
    if (-not (Test-Path $spec.WorkDir)) { Write-Host "  $Name`: working directory not found: $($spec.WorkDir)" -ForegroundColor Red; return $false }

    $log = Join-Path $LogDir "$Name.log"
    $commandLine = (@($exePath) + $spec.Arguments | ForEach-Object { Format-Argument $_ }) -join ' '
    # cmd /s strips the outer quotes and runs the rest as typed; > 2>&1 puts stdout and stderr in one log.
    $cmdArguments = "/d /s /c `"$commandLine > `"$log`" 2>&1`""
    $envText = ($spec.Env.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' '

    $launcher = $null
    $started = Invoke-Change $Name "start: $(if ($envText) { "$envText " })$commandLine (cwd $($spec.WorkDir); log $log)" {
        foreach ($dir in @($LogDir, $PidDir) + @($spec['Dirs'] | Where-Object { $_ })) { New-Item -ItemType Directory -Force $dir | Out-Null }
        if ($spec['Clear']) { Remove-Item $spec.Clear }
        if (Test-Path $log) { Move-Item -Force $log (Join-Path $LogDir "$Name.prev.log") }
        $saved = @{}
        foreach ($entry in $spec.Env.GetEnumerator()) {
            $saved[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key)
            [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
        }
        try {
            $script:launcher = Start-Process -FilePath $env:ComSpec -ArgumentList $cmdArguments -WorkingDirectory $spec.WorkDir -WindowStyle Hidden -PassThru
        }
        finally {
            foreach ($entry in $saved.GetEnumerator()) { [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value) }
        }
    }
    if (-not $started) { return $true }
    $launcher = $script:launcher
    Write-Host "  launched (cmd PID $($launcher.Id)); waiting up to $($spec.TimeoutSec) s for $($spec.Health)"

    if (-not (Wait-Healthy $Name $spec $launcher)) { Show-LogTail $Name; return $false }

    $listener = Get-ListenerPids $spec.Port | Where-Object { Test-Descendant $_ $launcher.Id } | Select-Object -First 1
    if (-not $listener) {
        Write-Host "  $Name is healthy, but the process on port $($spec.Port) is not one dev.ps1 launched; not recording it." -ForegroundColor Yellow
        return $true
    }
    Set-Content -Path (Get-PidFile $Name) -Value $listener
    Write-Host "  $Name healthy; PID $listener recorded in $(Get-PidFile $Name)" -ForegroundColor Green
    $true
}

function Start-LmStudio {
    $spec = $Services.lmstudio
    $log = Join-Path $LogDir 'lmstudio.log'
    if (-not (Get-Command lms -ErrorAction SilentlyContinue)) { Write-Host '  lms not found on PATH' -ForegroundColor Red; return $false }

    if (Get-ListenerPids $spec.Port) {
        Write-Host "  server already listening on $($spec.Port); leaving it as it is"
    }
    else {
        $started = Invoke-Change 'lmstudio' "lms server start --port $($spec.Port) (log $log)" {
            foreach ($dir in @($LogDir, $PidDir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
            lms server start --port $spec.Port *>> $log
        }
        if ($started) {
            if (-not (Wait-Healthy 'lmstudio' $spec $null)) { Show-LogTail 'lmstudio'; return $false }
            # LM Studio's own process owns the port; the PID marks that dev.ps1 turned the server on.
            $listener = Get-ListenerPids $spec.Port | Select-Object -First 1
            Set-Content -Path (Get-PidFile 'lmstudio') -Value $listener
            Write-Host "  server started; listener PID $listener recorded (down will run 'lms server stop')" -ForegroundColor Green
        }
    }

    $instances = @(Get-LoadedModels | Where-Object { $_.modelKey -eq $Model -or $_.identifier -eq $Model })
    $matching = @($instances | Where-Object { Get-ModeOf $_ })
    if ($matching) {
        $mode = Get-ModeOf $matching[0]
        Write-Host "  $Model already loaded in $mode mode (context $($matching[0].contextLength), parallel $($matching[0].parallel))"
        if ($mode -ne 'play') { Write-Host '  That is for tests and slower to play on. For an evening of play: dev.ps1 mode play' -ForegroundColor Yellow }
        return $true
    }
    # LM Studio shares the context among the calls that it takes at once.
    if ($instances | Where-Object { $_.contextLength / $_.parallel -ge $ModelContext }) {
        Write-Host "  $Model is loaded with settings of somebody's own; a page fits. For those of play: dev.ps1 mode play" -ForegroundColor Yellow
        return $true
    }
    if ($instances) {
        $found = ($instances | ForEach-Object { "context $($_.contextLength), parallel $($_.parallel)" }) -join '; '
        Write-Host "  $Model is loaded with other settings ($found). Not loading a second copy (VRAM); use dev.ps1 mode play (or unload it yourself), then rerun." -ForegroundColor Yellow
        return $false
    }
    $others = @(Get-LoadedModels)
    if ($others) { Write-Host "  note: other models are loaded: $(($others | ForEach-Object identifier) -join ', ')" -ForegroundColor Yellow }

    $gpu = Get-Gpu
    if ($gpu -and $gpu.UsedMiB + $ModelMiB -gt $VramTargetMiB) {
        $script:CardTaken = $true
        $script:OtherModels = @($others | ForEach-Object identifier)
        Write-Host "  Other programs hold $(Format-GB $gpu.UsedMiB) of the graphics card, and $Model needs about $(Format-GB $ModelMiB). Not loading it." -ForegroundColor Yellow
        return $false
    }

    $loaded = Invoke-Change 'lmstudio' "lms load $Model -c $ModelContext --gpu max --parallel $ModelParallel -y" {
        foreach ($dir in @($LogDir, $PidDir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
        lms load $Model -c $ModelContext --gpu max --parallel $ModelParallel -y *>> $log
        if ($LASTEXITCODE -eq 0) { Set-Content -Path (Get-PidFile 'lmstudio-model') -Value (Get-ListenerPids $spec.Port | Select-Object -First 1) }
    }
    if (-not $loaded) { return $true }
    if (@(Get-LoadedModels | Where-Object { $_.modelKey -eq $Model -and $_.contextLength -eq $ModelContext }).Count -eq 0) {
        Write-Host "  lms load did not leave $Model loaded" -ForegroundColor Red
        Show-LogTail 'lmstudio'
        return $false
    }
    Write-Host "  $Model loaded" -ForegroundColor Green
    $true
}

function Invoke-Up {
    $failed = @()
    foreach ($name in $Selected) {
        $spec = $Services[$name]
        Write-Host "[$name] port $($spec.Port)" -ForegroundColor Cyan
        $ok =
            if ($name -eq 'lmstudio') { Start-LmStudio }
            elseif (Get-ListenerPids $spec.Port) {
                $health = Test-Health $spec.Health
                Write-Host "  already running on $($spec.Port) (health: $(if ($health.Ok) { 'ok' } else { "$($health.Code)" })); not starting another"
                if ($health.Ok) { $true }
                elseif ($WhatIfPreference) { $false }
                else {
                    # It may have been started a moment ago. Not the whole time of a start: it may be stuck too.
                    $brief = $spec.Clone()
                    $brief.TimeoutSec = [Math]::Min(60, $spec.TimeoutSec)
                    Write-Host "  waiting up to $($brief.TimeoutSec) s for it to be ready"
                    $well = Wait-Healthy $name $brief $null
                    if ($well) { Write-Host "  $name healthy" -ForegroundColor Green }
                    else { Write-Host "  still starting, or stuck. If it is not ready in a few minutes, end process $((Get-ListenerPids $spec.Port) -join ', ') and run up again." -ForegroundColor Yellow }
                    $well
                }
            }
            elseif ($script:CardTaken -and $name -ne 'app') { Write-Host '  not started: the graphics card is taken' -ForegroundColor Yellow; $false }
            else { Start-Launched $name }
        if (-not $ok) { $failed += $name }
    }
    Write-Host ''
    Write-Gpu
    Write-NextStep $failed
    if ($failed) { exit 1 }
}

# The last lines of `up`: where the book is, or what to do about each thing that did not come up.
function Write-NextStep([string[]] $Failed) {
    $up = 'pwsh -File scripts/dev.ps1 up'
    if ($Failed) { Write-Host "Not running: $($Failed -join ', ')" -ForegroundColor Red }
    if ($script:CardTaken -and $script:OtherModels) { Write-Host "LM Studio holds other models on the graphics card ($($script:OtherModels -join ', ')). If nothing uses them: lms unload <name>, then run $up again." -ForegroundColor Yellow }
    elseif ($script:CardTaken) { Write-Host "A game or another program holds the graphics card: close it, then run $up again." -ForegroundColor Yellow }
    else {
        foreach ($name in $Failed) {
            $without = switch ($name) {
                'comfyui' { ' You can play without it: the pages have no pictures.' }
                'voice' { ' You can play without it: the pages are not read aloud.' }
                'lmstudio' { ' No page can be written without it.' }
                default { '' }
            }
            Write-Host "${name}: the reason is above, or in: pwsh -File scripts/dev.ps1 logs $name. Then run $up again.$without" -ForegroundColor Yellow
        }
    }
    if ('app' -notin $Selected -or 'app' -in $Failed -or $WhatIfPreference) { return }
    $address = "http://127.0.0.1:$($Services.app.Port)"
    if ('lmstudio' -in $Failed) { Write-Host "Your saved stories can be read at $address" }
    else { Write-Host "Open $address" -ForegroundColor Green }
}

# ---------------------------------------------------------------------------------------------------------------------
# down

function Stop-Owned([string] $Name) {
    $spec = $Services[$Name]
    $recorded = Get-RecordedPid $Name
    $listeners = Get-ListenerPids $spec.Port
    $pidFile = Get-PidFile $Name

    if ($Name -eq 'lmstudio') {
        # The marker holds LM Studio's listener PID at load time: if LM Studio has restarted since, the model
        # loaded now is not the one dev.ps1 loaded.
        $modelMarker = Get-PidFile 'lmstudio-model'
        switch (Get-StopDecision (Get-RecordedPid 'lmstudio-model') $listeners) {
            'not-ours' { Write-Host '  model not loaded by dev.ps1; leaving it loaded' }
            'stale' {
                Write-Host '  LM Studio has restarted since dev.ps1 loaded the model; leaving models alone'
                Invoke-Change $modelMarker 'remove stale model marker' { Remove-Item $modelMarker } | Out-Null
            }
            'stop' {
                Invoke-Change 'lmstudio' "lms unload $Model (dev.ps1 loaded it)" {
                    lms unload $Model *>> (Join-Path $LogDir 'lmstudio.log')
                    Remove-Item $modelMarker
                } | Out-Null
            }
        }
    }

    switch (Get-StopDecision $recorded $listeners) {
        'not-ours' { Write-Host "  nothing recorded; leaving port $($spec.Port) alone" }
        'stale' {
            Write-Host "  recorded PID $recorded no longer listens on $($spec.Port); not stopping anything"
            Invoke-Change $pidFile 'remove stale pid file' { Remove-Item $pidFile } | Out-Null
        }
        'stop' {
            if ($Name -eq 'lmstudio') {
                Invoke-Change 'lmstudio' 'lms server stop (dev.ps1 started the server)' {
                    lms server stop *>> (Join-Path $LogDir 'lmstudio.log')
                    Remove-Item $pidFile
                } | Out-Null
            }
            else {
                $process = Get-Process -Id $recorded -ErrorAction SilentlyContinue
                Invoke-Change "$Name (PID $recorded $(${process}?.ProcessName))" "stop process listening on $($spec.Port)" {
                    Stop-Process -Id $recorded
                    $deadline = (Get-Date).AddSeconds(15)
                    while ((Get-ListenerPids $spec.Port) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
                    Remove-Item $pidFile
                } | Out-Null
            }
        }
    }
}

function Invoke-Down {
    $order = @($Selected)
    [array]::Reverse($order)
    foreach ($name in $order) {
        Write-Host "[$name] port $($Services[$name].Port)" -ForegroundColor Cyan
        Stop-Owned $name
    }
    Write-Host ''
    Write-Gpu
}

# ---------------------------------------------------------------------------------------------------------------------
# logs

function Show-Logs {
    if (-not $Service) {
        if (Test-Path $LogDir) { Get-ChildItem $LogDir -Filter *.log | Format-Table Name, Length, LastWriteTime -AutoSize | Out-String | Write-Host }
        else { Write-Host "No logs yet ($LogDir)" }
        Write-Host 'Usage: dev.ps1 logs <lmstudio|comfyui|voice|app> [-Tail N] [-Follow]'
        return
    }
    $log = Join-Path $LogDir "$($Service[0]).log"
    if (-not (Test-Path $log)) { Write-Host "No log at $log"; exit 1 }
    if ($Follow) { Get-Content $log -Tail $Tail -Wait } else { Get-Content $log -Tail $Tail }
}

# ---------------------------------------------------------------------------------------------------------------------
# mode

function Set-Mode([string] $Name) {
    $wanted = $Modes[$Name]
    $log = Join-Path $LogDir 'lmstudio.log'
    Write-Host "[lmstudio] $Model to $Name mode (context $($wanted.Context), parallel $($wanted.Parallel))" -ForegroundColor Cyan
    if (-not (Get-Command lms -ErrorAction SilentlyContinue)) { Write-Host '  lms not found on PATH' -ForegroundColor Red; exit 1 }
    if (-not (Get-ListenerPids $Services.lmstudio.Port)) { Write-Host '  LM Studio is not listening; run dev.ps1 up lmstudio first' -ForegroundColor Red; exit 1 }

    $instances = @(Get-LoadedModels | Where-Object { $_.modelKey -eq $Model -or $_.identifier -eq $Model })
    if ($instances.Count -gt 1) {
        Write-Host "  $($instances.Count) copies of $Model are loaded; not touching them. Unload the extra copies yourself." -ForegroundColor Red
        exit 1
    }
    if ($instances.Count -eq 1) {
        $instance = $instances[0]
        if ((Get-ModeOf $instance) -eq $Name) {
            Write-Host "  already in $Name mode; nothing to do"
            Write-Gpu
            return
        }
        if ($instance.identifier -ne $Model) { Write-Host "  loaded as '$($instance.identifier)', not '$Model'; not touching it" -ForegroundColor Red; exit 1 }
        if ($instance.status -ne 'idle' -or $instance.queued -ne 0) {
            $busy = "  $Model is busy (status $($instance.status), queued $($instance.queued))"
            if (-not $WhatIfPreference) { Write-Host "$busy; wait for the run to end, then rerun" -ForegroundColor Red; exit 1 }
            Write-Host "$busy; a real run would stop here" -ForegroundColor Yellow
        }
        $unloaded = Invoke-Change 'lmstudio' "lms unload $Model (context $($instance.contextLength), parallel $($instance.parallel))" {
            foreach ($dir in @($LogDir, $PidDir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
            lms unload $Model *>> $log
        }
        if ($unloaded -and @(Get-LoadedModels | Where-Object { $_.identifier -eq $Model }).Count -ne 0) {
            Write-Host "  lms unload did not unload $Model" -ForegroundColor Red
            Show-LogTail 'lmstudio'
            exit 1
        }
    }

    $loaded = Invoke-Change 'lmstudio' "lms load $Model -c $($wanted.Context) --gpu max --parallel $($wanted.Parallel) -y" {
        foreach ($dir in @($LogDir, $PidDir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
        lms load $Model -c $wanted.Context --gpu max --parallel $wanted.Parallel -y *>> $log
        if ($LASTEXITCODE -eq 0) { Set-Content -Path (Get-PidFile 'lmstudio-model') -Value (Get-ListenerPids $Services.lmstudio.Port | Select-Object -First 1) }
    }
    if ($loaded) {
        $now = @(Get-LoadedModels | Where-Object { $_.identifier -eq $Model })
        if ($now.Count -ne 1 -or (Get-ModeOf $now[0]) -ne $Name) {
            $found = if ($now) { ($now | ForEach-Object { "context $($_.contextLength), parallel $($_.parallel)" }) -join '; ' } else { 'not loaded' }
            Write-Host "  after the load $Model is $found, not $Name mode. Load it with dev.ps1 mode play." -ForegroundColor Red
            Show-LogTail 'lmstudio'
            exit 1
        }
        Write-Host "  $Model loaded in $Name mode" -ForegroundColor Green
    }
    Write-Host ''
    Write-Gpu
}

switch ($Command) {
    'mode' { Set-Mode $ModeNames[0] }
    'up' { Invoke-Up }
    'down' { Invoke-Down }
    'status' { Show-Status }
    'logs' { Show-Logs }
}
