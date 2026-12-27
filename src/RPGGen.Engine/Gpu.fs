/// GPU memory in use on the whole device, from nvidia-smi. ComfyUI's own /system_stats cannot say when /free has
/// taken effect: under cudaMallocAsync its torch_vram_total stays at ~33 MB while FLUX.3 holds ~6 GB (9 Dec).
module RPGGen.Engine.Gpu

open System
open System.Collections.Generic
open System.Diagnostics
open System.Diagnostics.Metrics
open System.Threading
open System.Threading.Tasks
open FSharp.Control

/// The most the whole card should hold (MiB; CLAUDE.md, PLAN), and the hard ceiling. `scripts/dev.ps1` has its own copies.
let targetMiB = 30500
let ceilingMiB = 31500

/// MiB in use on the first GPU, from `nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits`.
let readUsed (output: string) : Result<int, string> =
    match
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
        |> Array.tryHead
    with
    | Some line ->
        match Int32.TryParse line with
        | true, megabytes -> Ok megabytes
        | _ -> Error $"nvidia-smi said '{line}'"
    | None -> Error "nvidia-smi said nothing"

/// What a program prints, given at most `limit` to finish. A program that does not finish in time (a hung driver
/// call) is killed and the answer is an Error; the wait never depends on the program reading its token (a
/// redirected pipe read on Windows cannot be cancelled). `ct` cancelled: Error "cancelled".
let outputWithin (limit: TimeSpan) (start: ProcessStartInfo) (ct: CancellationToken) : Task<Result<string, string>> =
    task {
        let name = start.FileName
        start.RedirectStandardOutput <- true
        start.UseShellExecute <- false
        start.CreateNoWindow <- true

        try
            match Process.Start start with
            | null -> return Error $"{name} did not start"
            | program ->
                use program = program
                use deadline = CancellationTokenSource.CreateLinkedTokenSource ct
                deadline.CancelAfter limit

                try
                    let! output = program.StandardOutput.ReadToEndAsync().WaitAsync deadline.Token
                    do! program.WaitForExitAsync deadline.Token
                    return Ok output
                with :? OperationCanceledException ->
                    try
                        program.Kill true
                    with _ ->
                        ()

                    return
                        if ct.IsCancellationRequested then
                            Error "cancelled"
                        else
                            Error $"{name} did not answer within {limit.TotalSeconds} s"
        with
        | :? OperationCanceledException -> return Error "cancelled"
        | error -> return Error $"{name} failed: {error.Message}"
    }

/// How long one nvidia-smi reading may take (it answers in well under a second unless the driver hangs).
let readingLimit = TimeSpan.FromSeconds 10.0

/// MiB in use on the first GPU now (at most `readingLimit` per reading).
let used (ct: CancellationToken) =
    task {
        let! output =
            outputWithin
                readingLimit
                (ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits"))
                ct

        return output |> Result.bind readUsed
    }

/// The card's memory in use as a metric (#463), until the result is disposed. It is read only when metrics are sent
/// (Telemetry.export, every 15 s), on the sender's own thread, so no turn waits for it; no reading, no number.
let gauge (read: CancellationToken -> Task<Result<int, string>>) : IDisposable =
    let meter = new Meter(Telemetry.sourceName)

    let now () =
        match (read CancellationToken.None).GetAwaiter().GetResult() with
        | Ok megabytes -> [ Measurement(int64 megabytes * 1024L * 1024L, KeyValuePair("hw.id", box "0")) ]
        | Error _ -> []

    meter.CreateObservableUpDownCounter<int64>(
        "hw.gpu.memory.usage",
        (fun () -> Seq.ofList (now ())),
        "By",
        "Memory in use on the whole graphics card"
    )
    |> ignore

    meter

/// Reads until one is at or below `limit` MiB, an error, or no time is `left`: the last reading that did complete.
let rec private settle
    (clock: TimeProvider)
    (read: CancellationToken -> Task<Result<int, string>>, deadline: CancellationToken)
    (limit: int)
    (poll: TimeSpan)
    (left: unit -> TimeSpan)
    (ct: CancellationToken)
    (last: Result<int, string> option)
    : Task<Result<int, string> option> =
    task {
        match! read deadline with
        // Cut short by the deadline, it says nothing about the card (#153).
        | Error "cancelled" -> return last
        | Ok megabytes when megabytes > limit ->
            let rest = min poll (left ())

            if rest > TimeSpan.Zero then
                do! Task.Delay(rest, clock, ct).ContinueWith(fun (_: Task) -> ())

            if ct.IsCancellationRequested || left () <= TimeSpan.Zero then
                return Some(Ok megabytes)
            else
                return! settle clock (read, deadline) limit poll left ct (Some(Ok megabytes))
        | reading -> return Some reading
    }

/// Read until a reading is at or below `limit` MiB, at most `timeout` by `clock`. Ok with that reading; Error with the
/// last one when the time runs out. It reads once whatever the time.
let waitUntilAtMost
    (clock: TimeProvider)
    (read: CancellationToken -> Task<Result<int, string>>)
    (limit: int)
    (poll: TimeSpan)
    (timeout: TimeSpan)
    (ct: CancellationToken)
    =
    task {
        // A read that hangs is cut short in real time, whatever the clock.
        use deadline = CancellationTokenSource.CreateLinkedTokenSource ct
        deadline.CancelAfter timeout
        let started = clock.GetTimestamp()

        let left () = timeout - clock.GetElapsedTime started
        let! last = settle clock (read, deadline.Token) limit poll left ct None

        return
            match last with
            | _ when ct.IsCancellationRequested -> Error "cancelled"
            | Some(Ok megabytes) when megabytes > limit ->
                Error
                    $"GPU memory still {megabytes} MiB after {timeout.TotalSeconds} s (waiting for {limit} MiB or less)"
            | None -> Error $"no GPU memory reading within {timeout.TotalSeconds} s"
            | Some reading -> reading
    }
