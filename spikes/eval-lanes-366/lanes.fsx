/// How much text work the card does with 1, 2, 3, 4 and 6 requests at once (#366). The work is the 248 requests saved in
/// the compass and skirmish cassettes, as the app's `Llm` sent them, in 12 pieces kept in order (so a prompt's shared
/// start is read as in play). Every arm does all of it: each lane takes the next piece until none is left.
/// Build first. It UNLOADS and LOADS Gemma: only in a slot the coordinator has given.
///   dotnet fsi --nowarn:3370 spikes/eval-lanes-366/lanes.fsx --check      the work, no model
///   dotnet fsi --nowarn:3370 spikes/eval-lanes-366/lanes.fsx --rehearse   the whole script against a pretend server
///   dotnet fsi --nowarn:3370 spikes/eval-lanes-366/lanes.fsx --go         the measurement
/// Stops itself at a reading above 30,500 MiB, on any failed request, or after 7 minutes, and always leaves Gemma in
/// eval mode (24576, parallel 2).
///
/// Marks (written before the run): wider is worth it if answers a minute are at least 1.3 times those of 2 lanes, with no
/// failed request and a peak of 30,500 MiB or less. The narrowest arm within 5% of the best one wins.
#load "../refs.fsx"

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Engine
open RPGGen.Eval

let has (flag: string) = fsi.CommandLineArgs |> Array.contains flag
let rehearsal = has "--rehearse"
let limit = 30500
let roomEach = 12288
let arms = [ 2; 4; 6; 3; 1 ] // the arms that decide first, in case the time runs out
let model = Llm.defaults.Model

// ---------- The work ----------

let cassettes = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "tests", "RPGGen.Engine.Tests", "cassettes")

let requests (cassette: string) =
    Directory.GetFiles(Path.Combine(cassettes, cassette), "*.json")
    |> Array.map (fun file ->
        match Json.deserialize<Cassette.Entry>(File.ReadAllText file) with
        | Ok entry -> entry
        | Error error -> failwith $"{file}: {error}")
    |> Array.sortBy (fun entry -> int64 (Regex.Match(entry.Response, "\"created\":\\s*(\\d+)").Groups[1].Value))
    |> Array.map _.Request

let pieces = [| "compass"; "skirmish" |] |> Array.collect requests |> Array.splitInto 12
let total = pieces |> Array.sumBy _.Length
let streamed = pieces |> Array.concat |> Array.filter _.Contains("\"stream\":true") |> Array.length
printfn "work: %d requests (%d streamed) in %d pieces of about %d" total streamed pieces.Length pieces[0].Length

// ---------- One arm ----------

type Reply = { Seconds: float; Read: int; Written: int }

let endpoint = if rehearsal then "http://127.0.0.1:18366/v1" else Llm.defaults.Endpoint
let http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)

let count (name: string) (text: string) =
    let found = Regex.Match(text, $"\"{name}\":\\s*(\\d+)")
    if found.Success then int found.Groups[1].Value else 0

let ask (ct: CancellationToken) (body: string) =
    task {
        let clock = Stopwatch.StartNew()
        use content = new StringContent(body, Encoding.UTF8, "application/json")
        use! response = http.PostAsync(endpoint + "/chat/completions", content, ct)
        let! text = response.Content.ReadAsStringAsync ct

        if not response.IsSuccessStatusCode then
            failwith $"HTTP {int response.StatusCode}: {text.Substring(0, min 300 text.Length)}"

        // A streamed reply has no usage: one token a delta (Llm.maxProseDeltas), and what it read is not known.
        let written =
            match count "completion_tokens" text with
            | 0 -> Regex.Matches(text, "\"content\":").Count
            | tokens -> tokens

        return
            { Seconds = clock.Elapsed.TotalSeconds
              Read = count "prompt_tokens" text
              Written = written }
    }

let lane (ct: CancellationToken) (waiting: ConcurrentQueue<string array>) =
    task {
        let replies = ResizeArray<Reply>() // a spike's sink, one lane's own

        let rec next () =
            task {
                match waiting.TryDequeue() with
                | false, _ -> return ()
                | true, piece ->
                    for body in piece do
                        let! reply = ask ct body
                        replies.Add reply

                    return! next ()
            }

        do! next ()
        return List.ofSeq replies
    }

// ---------- Gemma and the memory ----------

let lms (arguments: string) =
    task {
        if rehearsal then
            printfn "  (rehearsal) lms %s" arguments
        else
            match! ModelGuard.runProgram "lms" arguments with
            | Ok _ -> ()
            | Error reason -> failwith reason
    }

let reload (lanes: int) =
    task {
        do! lms $"unload {model}"
        do! lms $"load {model} -c {lanes * roomEach} --gpu max --parallel {lanes} -y"

        if not rehearsal then
            match! ModelGuard.read () with
            | ModelGuard.Loaded(context, Some slots) when context = lanes * roomEach && slots = lanes -> ()
            | other -> failwith $"after the load: {other}"
    }

/// Every reading until `stop`; one above the limit, or none to be had, cancels the work.
let watch (stop: CancellationTokenSource) (readings: ConcurrentQueue<int>) =
    task {
        while not stop.IsCancellationRequested do
            match! Gpu.used CancellationToken.None with
            | Ok used ->
                readings.Enqueue used

                if used > limit then
                    printfn "STOP: %d MiB is above %d" used limit
                    stop.Cancel()
            | Error reason ->
                printfn "STOP: the card cannot be read (%s)" reason
                stop.Cancel()

            do! Task.Delay 300
    }

/// A lane that fails stops the others at once.
let stopping (stop: CancellationTokenSource) (work: Task<Reply list>) =
    task {
        try
            return! work
        with error ->
            stop.Cancel()
            return raise error
    }

/// The PC's processor time so far: idle, and all of it (kernel time holds the idle time).
module Cpu =
    [<System.Runtime.InteropServices.DllImport "kernel32.dll">]
    extern bool GetSystemTimes(int64& idle, int64& kernel, int64& user)

    let read () =
        let mutable idle, kernel, user = 0L, 0L, 0L
        GetSystemTimes(&idle, &kernel, &user) |> ignore
        idle, kernel + user

let percentile (share: float) (values: float list) =
    let sorted = List.sort values
    sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]

let arm (stop: CancellationTokenSource) (readings: ConcurrentQueue<int>) (lanes: int) =
    task {
        let ct = stop.Token
        do! reload lanes
        ct.ThrowIfCancellationRequested()
        let! _ = ask ct (Array.head pieces[0]) // the first call after a load is slow: not counted
        readings.Clear()
        let idleBefore, allBefore = Cpu.read ()
        let waiting = ConcurrentQueue pieces
        let clock = Stopwatch.StartNew()
        let! lanesDone = Task.WhenAll [ for _ in 1..lanes -> stopping stop (lane ct waiting) ]
        let wall = clock.Elapsed.TotalSeconds
        let idleAfter, allAfter = Cpu.read ()
        let cpu = 100.0 * (1.0 - float (idleAfter - idleBefore) / float (allAfter - allBefore))
        let replies = List.concat lanesDone
        let seconds = replies |> List.map _.Seconds
        let read, written = replies |> List.sumBy _.Read, replies |> List.sumBy _.Written
        let rate = 60.0 * float replies.Length / wall
        // The end of an arm, when fewer lanes still work, is part of its wall time; `busy` says how much.
        let busy = 100.0 * List.sum seconds / (wall * float lanes)

        printfn
            "| %d | %.0f | %.0f | %.0f | %.0f | %.2f | %.2f | %.0f%% | %d | %.0f%% |"
            lanes
            wall
            rate
            (float read / wall)
            (float written / wall)
            (percentile 0.5 seconds)
            (percentile 0.95 seconds)
            busy
            (Seq.max readings)
            cpu

        return lanes, rate
    }

// ---------- The pretend server of the rehearsal ----------

let pretend () =
    let listener = new HttpListener()
    listener.Prefixes.Add "http://127.0.0.1:18366/"
    listener.Start()

    let answer (context: HttpListenerContext) =
        task {
            do! Task.Delay 20
            let reply = Encoding.UTF8.GetBytes """{"usage":{"prompt_tokens": 400,"completion_tokens": 50}}"""
            do! context.Response.OutputStream.WriteAsync(ReadOnlyMemory reply)
            context.Response.Close()
        }

    task {
        while true do
            let! context = listener.GetContextAsync()
            answer context |> ignore
    }
    |> ignore

let measure () =
    task {
        if not rehearsal then
            let! listed = ModelGuard.runProgram "lms" "ps --json"

            match listed with
            | Ok text when text.Contains "\"status\":\"idle\"" && count "queued" text = 0 -> ()
            | other -> failwith $"Gemma is not idle, so nothing was touched: {other}"

        use stop = new CancellationTokenSource(TimeSpan.FromMinutes 7.0)
        let readings = ConcurrentQueue<int>()
        let watching = watch stop readings
        let clock = Stopwatch.StartNew()
        printfn "| lanes | wall s | answers/min | read tok/s | written tok/s | p50 s | p95 s | lanes busy | peak MiB | CPU |"
        printfn "|---|---|---|---|---|---|---|---|---|---|"

        try
            try
                for lanes in arms do
                    let! _ = arm stop readings lanes
                    ()
            with error ->
                printfn "STOPPED: %s" error.Message
        finally
            stop.Cancel()

        do! watching
        do! reload 2
        printfn "Gemma is back in eval mode; %.1f min in all" clock.Elapsed.TotalMinutes
    }

if rehearsal then
    pretend ()

if rehearsal || has "--go" then
    measure().GetAwaiter().GetResult()
