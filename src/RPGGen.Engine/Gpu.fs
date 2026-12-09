/// GPU memory in use on the whole device, from nvidia-smi. ComfyUI's own /system_stats cannot say when /free has
/// taken effect: under cudaMallocAsync its torch_vram_total stays at ~33 MB while FLUX.3 holds ~6 GB (9 Dec).
module RPGGen.Engine.Gpu

open System
open System.Diagnostics
open System.Threading
open System.Threading.Tasks
open FSharp.Control

/// MiB in use on the first GPU, from `nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits`.
let readUsed (output: string) : Result<int, string> =
    match output.Split('\n', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries) |> Array.tryHead with
    | Some line ->
        match Int32.TryParse line with
        | true, megabytes -> Ok megabytes
        | _ -> Error $"nvidia-smi said '{line}'"
    | None -> Error "nvidia-smi said nothing"

/// MiB in use on the first GPU now.
let used (ct: CancellationToken) =
    task {
        try
            let start =
                ProcessStartInfo(
                    "nvidia-smi",
                    "--query-gpu=memory.used --format=csv,noheader,nounits",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                )

            match Process.Start start with
            | null -> return Error "nvidia-smi did not start"
            | nvidiaSmi ->
                use nvidiaSmi = nvidiaSmi
                let! output = nvidiaSmi.StandardOutput.ReadToEndAsync ct
                do! nvidiaSmi.WaitForExitAsync ct
                return readUsed output
        with
        | :? OperationCanceledException -> return Error "cancelled"
        | error -> return Error $"nvidia-smi failed: {error.Message}"
    }

/// Read until a reading is at or below `limit` MiB, at most `timeout`. Ok with that reading; Error with the last
/// one when the time runs out.
let waitUntilAtMost
    (read: CancellationToken -> Task<Result<int, string>>)
    (limit: int)
    (poll: TimeSpan)
    (timeout: TimeSpan)
    (ct: CancellationToken)
    =
    task {
        use deadline = CancellationTokenSource.CreateLinkedTokenSource ct
        deadline.CancelAfter timeout

        let readings =
            taskSeq {
                while not deadline.Token.IsCancellationRequested do
                    let! reading = read deadline.Token
                    yield reading

                    match reading with
                    | Ok megabytes when megabytes > limit ->
                        do! Task.Delay(poll, deadline.Token).ContinueWith(fun (_: Task) -> ())
                    | _ -> ()
            }

        // Stop at the first reading at or below the limit (or an error); the last one read decides.
        let! last =
            readings
            |> TaskSeq.takeWhileInclusive (fun reading ->
                match reading with
                | Ok megabytes -> megabytes > limit
                | Error _ -> false)
            |> TaskSeq.tryLast

        return
            match last with
            | _ when ct.IsCancellationRequested -> Error "cancelled"
            | Some(Ok megabytes) when megabytes > limit ->
                Error $"GPU memory still {megabytes} MiB after {timeout.TotalSeconds} s (waiting for {limit} MiB or less)"
            | Some(Error "cancelled")
            | None -> Error $"no GPU memory reading within {timeout.TotalSeconds} s"
            | Some reading -> reading
    }
