/// How long a line waits that is sent while the page before is read aloud: from the press to the first word of the next
/// page, beside a server with the voice off, given the same lines at the same moments after each page.
/// dotnet fsi spikes/voice-wait/time.fsx <url with voice> <url without> <story id> <seconds in all> <page to begin from>...
open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Net.WebSockets
open System.Text
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let withVoice, without, story, seconds = args[0], args[1], args[2], float args[3]
let starts = args |> List.skip 4 |> List.map int
let clock = Stopwatch.StartNew()
let now () = clock.Elapsed.TotalSeconds
let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let isOver () = now () > seconds

let post (url: string) (body: string) =
    new HttpRequestMessage(HttpMethod.Post, url, Content = new StringContent(body, Encoding.UTF8, "application/json"))

/// Seconds at which each event of a turn first came.
type Turn = ConcurrentDictionary<string, float>

let send (url: string) id (input: string) : Turn * Task =
    let turn = Turn()

    turn,
    task {
        let body = JsonObject([ Collections.Generic.KeyValuePair("Input", JsonValue.Create input :> JsonNode) ])
        use! response =
            http.SendAsync(post $"{url}/api/stories/{id}/turns" (body.ToJsonString()), HttpCompletionOption.ResponseHeadersRead)

        if not response.IsSuccessStatusCode then
            printfn $"  refused: {int response.StatusCode}"

        turn["Began"] <- now ()
        use! stream = response.Content.ReadAsStreamAsync()
        use reader = new StreamReader(stream)

        let rec read () =
            task {
                match! reader.ReadLineAsync() with
                | null -> ()
                | line ->
                    if line.StartsWith "event: " then
                        turn.TryAdd(line.Substring 7, now ()) |> ignore
                    return! read ()
            }

        do! read ()
        turn["Over"] <- now ()
    }

/// What the browser's socket brings: the first sentence of each page, and the last sound.
let sentences = ConcurrentDictionary<string * int, float>()
let sound = ConcurrentDictionary<string, float>()

/// Each piece of sound: when it came, and its seconds.
let pieces = ConcurrentQueue<float * float>()

/// From the first piece after `since`: when it came, the seconds of sound, and the seconds of silence a listener has
/// inside them (a piece that comes after the sound before it has run out).
let heardSince since =
    let after = pieces |> Seq.filter (fun (at, _) -> at >= since) |> List.ofSeq

    match after with
    | [] -> None
    | (first, _) :: _ ->
        let _, silence =
            after
            |> List.fold (fun (playedTo, silence) (at, length) -> max playedTo at + length, silence + max 0.0 (at - playedTo)) (first, 0.0)

        Some(first, List.sumBy snd after, silence)

let listen () =
    task {
        let socket = new ClientWebSocket()
        do! socket.ConnectAsync(Uri(withVoice.Replace("http", "ws") + "/api/voice"), CancellationToken.None)
        let buffer = Array.zeroCreate<byte> 200_000
        let mutable rate = 48000.0

        while socket.State = WebSocketState.Open do
            let! got = socket.ReceiveAsync(ArraySegment buffer, CancellationToken.None)

            if got.MessageType = WebSocketMessageType.Binary then
                sound["last"] <- now ()
                pieces.Enqueue(now (), float got.Count / 2.0 / rate)
            elif got.MessageType = WebSocketMessageType.Text then
                let said = JsonNode.Parse(Encoding.UTF8.GetString(buffer, 0, got.Count))

                if not (isNull said["rate"]) then
                    rate <- float (string said["rate"])

                if string said["kind"] = "sentence" && not (isNull said["page"]) then
                    sentences.TryAdd((string said["story"], int (string said["page"])), now ()) |> ignore
    }

let rec until (isSo: unit -> bool) =
    task {
        if not (isSo ()) && not (isOver ()) then
            do! Task.Delay 20
            return! until isSo
    }

let lines =
    let folder = Environment.GetEnvironmentVariable "STORIES"

    File.ReadLines(Path.Combine(folder, story, "pages.jsonl"))
    |> Seq.map (fun line -> string ((JsonNode.Parse line).["Input"]))
    |> List.ofSeq

/// Press each line while the page before it is read, or `delays` seconds after that page came. Gives the delays.
let chain name (url: string) (start: int) (delays: float list option) =
    task {
        let! forked = http.SendAsync(post $"{url}/api/stories/{story}/fork" $"{{\"Page\":{start}}}")
        let! header = forked.Content.ReadAsStringAsync()
        let id = string ((JsonNode.Parse header).["Id"])
        let inputs = lines |> List.skip (start + 1) |> List.filter (fun line -> not (line.StartsWith "/")) |> List.truncate 4
        let first, _ = send url id inputs.Head
        let mutable before = first
        let mutable used = []

        for index, input in inputs.Tail |> List.indexed do
            do! until (fun () -> before.ContainsKey "PageReady" || before.ContainsKey "Over")

            if before.ContainsKey "PageReady" && not (isOver ()) then
                let ready = before["PageReady"]

                match delays with
                | Some delays when index < delays.Length -> do! until (fun () -> now () >= ready + delays[index])
                | Some _ -> ()
                | None ->
                    let page = start + 1 + index
                    do! until (fun () -> sentences.ContainsKey((id, page)))
                    if sentences.ContainsKey((id, page)) then
                        let heard = sentences[(id, page)]
                        do! until (fun () -> now () >= heard + 5.0)

                if not (isOver ()) && (delays.IsNone || index < delays.Value.Length) then
                    let pressed = now ()
                    used <- used @ [ pressed - ready ]
                    let turn, _ = send url id input
                    do! until (fun () -> turn.ContainsKey "PageReady" || turn.ContainsKey "Over")
                    let after key = match turn.TryGetValue key with | true, at -> sprintf "%.2f" (at - pressed) | _ -> "-"
                    let quiet = match sound.TryGetValue "last" with | true, at when delays.IsNone -> sprintf "%.2f" (at - pressed) | _ -> "-"
                    let told =
                        match (if delays.IsNone then heardSince ready else None) with
                        | Some(first, length, silence) ->
                            sprintf "first sound %.1f s after the page, %.1f s of sound, %.1f s of silence inside it" (first - ready) length silence
                        | None -> ""

                    let words, page, began = after "NarrationDelta", after "PageReady", after "Began"
                    printfn $"{name}\tfrom {start}\t{index + 1}\tpressed %.1f{pressed - ready} s after the page\tbegan {began}\twords {words}\tpage {page}\tlast sound {quiet}\t{told}"
                    before <- turn

        // Whatever a player asks for ends the last page's reading: the other server gets the card to itself.
        if delays.IsNone then
            let! _ = http.SendAsync(post $"{url}/api/stories/{story}/fork" "{\"Page\":0}")
            do! Task.Delay 6000

        return used
    }

let main =
    task {
        listen () |> ignore

        for start in starts do
            if not (isOver ()) then
                let! delays = chain "voice" withVoice start None
                let! _ = chain "off" without start (Some delays)
                ()
    }

main.Wait()
printfn $"done at %.0f{now ()} s"
