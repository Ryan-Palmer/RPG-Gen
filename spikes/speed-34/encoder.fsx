/// Probe A of #34 (docs/design/speed-pass.md): the picture text encoder on the GPU, unloaded before FLUX loads, against
/// the CPU as today. Eight pages of the frozen picture set, drawn by the app's own path (Illustrate.page) in three arms with
/// the same seeds and portraits: cpu-a, cpu-b (the noise) and gpu. The gpu arm only puts a step in front of ComfyUI: each
/// picture's words are encoded alone, the encoder is unloaded, and the picture then finds the encoding in ComfyUI's cache.
/// It stops itself above 30,500 MiB, interrupts ComfyUI and frees what it loaded. It starts and stops no service.
///   dotnet fsi spikes/speed-34/encoder.fsx --rehearse [--spike]   no GPU: a pretend ComfyUI (--spike: over the limit)
///   dotnet fsi spikes/speed-34/encoder.fsx --go                   needs ComfyUI, Gemma idle and the voice parked
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let rehearsing = List.contains "--rehearse" arguments
let spiking = List.contains "--spike" arguments

if not rehearsing && not (List.contains "--go" arguments) then
    eprintfn "say --rehearse (no GPU) or --go"
    exit 2

/// scenario, pages; on the last page of each the first hero's portrait is drawn again, and `crowd` gets four references.
let wanted = [ "bell-canals", [ 4; 6; 11; 9 ]; "compass-woods", [ 1; 6; 12; 10 ] ]
let crowd = "compass-woods", 12
let limit = 30500
let margin = Illustrate.freedMargin
/// `--after <run folder>`: that run's cpu arms are kept, and only the gpu arm is drawn.
let earlier = arguments |> List.tryFindIndex ((=) "--after") |> Option.map (fun at -> Path.GetFullPath arguments[at + 1])
let repo = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
// Also a limit on time: the slot is 15 minutes.
let stopping = new CancellationTokenSource(TimeSpan.FromMinutes(if Array.contains "--after" fsi.CommandLineArgs then 5.0 else 13.0))
let get (task: Task<'T>) = task.GetAwaiter().GetResult()
let orStop what result = match result with Ok value -> value | Error error -> eprintfn "%s: %s" what error; exit 1

// ---------- The card, read ten times a second ----------

/// The pretend card: 19,000 MiB idle; the encoder adds 5,000, a drawing picture 8,000 (13,000 with --spike).
let pretendUsed = ref 19000
let peak = ref 0
let now = ref 0

let seen (used: int) =
    now.Value <- used
    peak.Value <- max peak.Value used

    if used > limit && not stopping.IsCancellationRequested then
        eprintfn "STOP: %d MiB is over %d" used limit
        stopping.Cancel()

let watcher =
    if rehearsing then
        None
    else
        let start =
            ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits -lms 100", RedirectStandardOutput = true, UseShellExecute = false)

        let watcher = Process.Start start |> Option.ofObj |> Option.get
        watcher.OutputDataReceived.Add(fun line -> match Int32.TryParse line.Data with | true, used -> seen used | _ -> ())
        // A watch that ends early leaves the card unwatched: stop.
        watcher.EnableRaisingEvents <- true
        watcher.Exited.Add(fun _ -> stopping.Cancel())
        watcher.BeginOutputReadLine()
        Some watcher

/// A reading begun now, as the app takes them: the watch's last line may be older than the request before it.
let gpuUsed ct = if rehearsing then Task.FromResult(Ok pretendUsed.Value: Result<int, string>) else Gpu.used ct

let settleTo (most: int) ct =
    Gpu.waitUntilAtMost gpuUsed most (TimeSpan.FromMilliseconds 50.0) (TimeSpan.FromSeconds 30.0) ct

// ---------- A pretend ComfyUI ----------

let png = Convert.FromBase64String "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="
let calls = ConcurrentQueue<string>()
let lastSampled = ref false

type Pretend() =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let path = (request.RequestUri |> Option.ofObj |> Option.get).AbsolutePath
            let! body = match request.Content with | null -> Task.FromResult "" | content when path = "/upload/image" -> Task.FromResult "" | content -> content.ReadAsStringAsync ct
            let json (text: string) = new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(text, Encoding.UTF8, "application/json"))

            let using (more: int) =
                pretendUsed.Value <- 19000 + more
                seen pretendUsed.Value

            match path with
            | "/prompt" ->
                let sampling = body.Contains "KSampler"
                lastSampled.Value <- sampling
                calls.Enqueue(if sampling then (if body.Contains "\"cpu\"" then "draw(cpu)" else "draw(gpu)") else "encode")
                using (if not sampling then 5000 elif spiking then 13000 else 8000)
                let id = string ((JsonNode.Parse body |> Option.ofObj |> Option.get)["prompt_id"])
                return json $"""{{"prompt_id":"{id}","number":1,"node_errors":{{}}}}"""
            | "/free" ->
                calls.Enqueue(if body.Contains "free_memory" then "free" else "unload")
                pretendUsed.Value <- 19000
                return json "{}"
            | "/upload/image" -> return json """{"name":"a.png","subfolder":"rpggen","type":"input"}"""
            | "/view" -> return new HttpResponseMessage(HttpStatusCode.OK, Content = new ByteArrayContent(png))
            | path when path.StartsWith "/history/" ->
                let id = path.Substring 9
                // As the real one: words alone leave no picture.
                let pictures = if lastSampled.Value then "\"9\":{\"images\":[{\"filename\":\"a.png\",\"subfolder\":\"\",\"type\":\"output\"}]}" else "\"9\":{\"text\":[\"x\"]}"
                return json $"""{{"{id}":{{"status":{{"status_str":"success","completed":true,"messages":[["execution_cached",{{"nodes":["4"]}}]]}},"outputs":{{{pictures}}}}}}}"""
            | other ->
                calls.Enqueue other
                return json "{}"
        }

let wire () : HttpMessageHandler = if rehearsing then new Pretend() else new HttpClientHandler()
let plain = Comfy.client (new HttpClient(wire ())) Comfy.defaults

// ---------- The step in front of ComfyUI ----------

let idle = ref 0
/// Of the gpu arm's last pictures: seconds spent on encoding and unloading, and the picture's prompt id with its words' node.
let encodings = ConcurrentQueue<float * string * string>()

let unload ct =
    task {
        use content = new StringContent("""{"unload_models":true}""", Encoding.UTF8, "application/json")
        use! reply = plain.Http.PostAsync(Uri(plain.Settings.Address, "/free"), content, ct)
        reply.EnsureSuccessStatusCode() |> ignore
        let! settled = settleTo (idle.Value + margin) ct
        return settled |> function Ok _ -> () | Error error -> failwith $"the encoder was not unloaded: {error}"
    }

let encode (words: string) ct =
    task {
        let graph: Comfy.Graph =
            [ Comfy.node "text-encoder" "CLIPLoader" [ "clip_name", Comfy.Text Illustrate.textEncoderModel; "type", Comfy.Text "flux3"; "device", Comfy.Text "default" ]
              Comfy.node "prompt" "CLIPTextEncode" [ "clip", Comfy.link "text-encoder"; "text", Comfy.Text words ]
              Comfy.node "shown" "PreviewAny" [ "source", Comfy.link "prompt" ] ]

        let id = Guid.NewGuid().ToString()
        let! queued = Comfy.queue plain id graph ct
        queued |> function Ok _ -> () | Error error -> failwith $"encoding: {error}"
        let! finished = Comfy.wait plain id ct
        // Words alone make no picture, which `wait` calls an error.
        finished |> function Ok _ -> () | Error error when error.EndsWith "finished without an image" -> () | Error error -> failwith $"encoding: {error}"
    }

type EncodesFirst() =
    inherit DelegatingHandler(wire ())
    member private this.Pass(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        match request.RequestUri, request.Content with
        | (NonNull uri), (NonNull content) when uri.AbsolutePath = "/prompt" ->
            task {
                let! body = content.ReadAsStringAsync ct
                let root = JsonNode.Parse body |> Option.ofObj |> Option.get
                let nodes = (root["prompt"] |> Option.ofObj |> Option.get).AsObject()
                let ofClass name = nodes |> Seq.find (fun node -> string ((node.Value |> Option.ofObj |> Option.get)["class_type"]) = name)
                let inputs name = ((ofClass name).Value |> Option.ofObj |> Option.get)["inputs"] |> Option.ofObj |> Option.get
                let clock = Stopwatch.StartNew()
                // A portrait just drawn leaves FLUX loaded: never the two together.
                if now.Value > idle.Value + margin || (rehearsing && pretendUsed.Value > idle.Value + margin) then do! unload ct
                do! encode (string ((inputs "CLIPTextEncode")["text"])) ct
                do! unload ct
                encodings.Enqueue(clock.Elapsed.TotalSeconds, string (root["prompt_id"]), (ofClass "CLIPTextEncode").Key)
                (inputs "CLIPLoader")["device"] <- JsonValue.Create "default"
                request.Content <- new StringContent(root.ToJsonString(), Encoding.UTF8, "application/json")
                return! this.Pass(request, ct)
            }
        // The app's /free also clears the cache, and ComfyUI may do that only after the next encoding, which is then lost
        // and made again beside FLUX (30,703 MiB in the run of 23 Dec). Unloading alone gives the card back all the same.
        | (NonNull uri), _ when uri.AbsolutePath = "/free" ->
            request.Content <- new StringContent("""{"unload_models":true}""", Encoding.UTF8, "application/json")
            this.Pass(request, ct)
        | _ -> this.Pass(request, ct)

// ---------- Before anything is loaded ----------

let ask (address: string) =
    try
        use http = new HttpClient(Timeout = TimeSpan.FromSeconds 5.0)
        Ok(JsonDocument.Parse(get (http.GetStringAsync address)).RootElement)
    with error ->
        Error error.Message

if not rehearsing then
    let queue = ask "http://127.0.0.1:8188/queue" |> orStop "ComfyUI"

    if queue.GetProperty("queue_running").GetArrayLength() + queue.GetProperty("queue_pending").GetArrayLength() > 0 then
        eprintfn "ComfyUI is busy"
        exit 1

    let models = ask "http://127.0.0.1:1234/api/v0/models" |> orStop "LM Studio"
    let loaded = [ for model in models.GetProperty("data").EnumerateArray() do if model.GetProperty("state").GetString() = "loaded" then string (model.GetProperty("id").GetString()) ]

    if loaded.Length <> 1 || not (loaded.Head.Contains "gemma-4-26b") then
        eprintfn "Gemma must be loaded, alone: %A" loaded
        exit 1

    if not ((ask "http://127.0.0.1:8766/health" |> orStop "the voice").GetProperty("parked").GetBoolean()) then
        eprintfn "the voice is not parked"
        exit 1

    Comfy.free plain CancellationToken.None |> get |> orStop "freeing ComfyUI"
    Thread.Sleep 3000

idle.Value <- if rehearsing then pretendUsed.Value else now.Value

if idle.Value = 0 || idle.Value > 23000 then
    eprintfn "%d MiB in use before the start (at most 23,000, and the watch must read)" idle.Value
    exit 1

printfn "idle: %d MiB; limit %d" idle.Value limit

// ---------- Drawing ----------

let folder =
    if earlier.IsSome then
        earlier.Value
    elif rehearsing then
        Path.Combine(repo, ".run", "encoder-rehearsal", DateTime.Now.ToString "HHmmss")
    else
        Path.Combine(RunsRoot.folder repo, RunsRoot.runId "34-encoder")

type Shown =
    { Arm: string; Scenario: string; Page: int; References: int; Seconds: float; Portraits: float list; Encoding: float list; Reused: bool; Peak: int; Image: string option; Error: string option }

let stories =
    Images.readSet (Path.Combine(repo, "evals", "images", "dev.jsonl"))
    |> orStop "the frozen set"
    |> List.choose (fun (scenario, seed, pages) ->
        wanted
        |> List.tryFind (fst >> (=) scenario)
        |> Option.map (fun (_, numbers) ->
            let pages =
                pages
                |> List.map (fun page ->
                    if (scenario, page.Number) = crowd then
                        let world = Illustrate.worldAt pages page.Number
                        { page with Cast = Some(Illustrate.outsideParty world |> List.map _.Id) }
                    else
                        page)

            scenario, seed, pages, numbers))

/// Was the words' node taken from ComfyUI's cache when the picture was drawn?
let reused (id: string, node: string) =
    use document = JsonDocument.Parse(get (plain.Http.GetStringAsync(Uri(plain.Settings.Address, $"/history/{id}"))))
    let messages = document.RootElement.GetProperty(id).GetProperty("status").GetProperty("messages")

    messages.EnumerateArray()
    |> Seq.exists (fun message ->
        message[0].GetString() = "execution_cached"
        && message[1].GetProperty("nodes").EnumerateArray() |> Seq.exists (fun cached -> cached.GetString() = node))

let arm (name: string) (client: Comfy.Client) =
    [ for scenario, seed, pages, numbers in (if stopping.IsCancellationRequested then [] else stories) do
          let root = Store.StoriesRoot(Path.Combine(folder, name))
          let story = Images.export root scenario seed None None pages |> orStop "writing the story"
          let home = Store.folder root story.Header.Id
          let first = Path.Combine(folder, "cpu-a", story.Header.Id, "portraits")

          // Every arm draws with cpu-a's portraits.
          if name <> "cpu-a" then
              for file in Directory.GetFiles(first, "*.png", SearchOption.AllDirectories) do
                  let copy = Path.Combine(home, "portraits", Path.GetRelativePath(first, file))
                  Directory.CreateDirectory(Path.GetDirectoryName copy |> Option.ofObj |> Option.get) |> ignore
                  File.Copy(file, copy)

          for number in numbers do
              if not stopping.IsCancellationRequested then
                  if number = List.last numbers then
                      let hero = (Illustrate.worldAt story.Pages number).Party.Head
                      File.Delete(Path.Combine(home, (Portraits.at story.Pages number |> Map.find hero |> fst)))

                  encodings.Clear()
                  peak.Value <- 0
                  let made =
                      try
                          Illustrate.page client gpuUsed root story number stopping.Token |> get
                      with error ->
                          Error error.Message
                  let mine = encodings |> Seq.toList

                  let shown =
                      match made with
                      | Ok made ->
                          { Arm = name; Scenario = scenario; Page = number; References = made.Cast.Length; Seconds = made.Timings["page"]
                            Portraits = made.Timings |> Map.toList |> List.filter (fun (key, _) -> key.StartsWith "portrait-") |> List.map snd
                            Encoding = mine |> List.map (fun (seconds, _, _) -> seconds)
                            Reused = mine |> List.forall (fun (_, id, node) -> reused (id, node))
                            Peak = peak.Value; Image = Some(Path.Combine(name, story.Header.Id, made.Image).Replace('\\', '/'))
                            Error = match made.Freed with Ok _ -> None | Error error -> Some error }
                      | Error error ->
                          { Arm = name; Scenario = scenario; Page = number; References = 0; Seconds = 0.0; Portraits = []; Encoding = mine |> List.map (fun (seconds, _, _) -> seconds); Reused = false; Peak = peak.Value; Image = None; Error = Some error }

                  printfn "%s %s p%d: %d references, page %.1f s, portraits %A, encoding %A, reused %b, peak %d %s" name scenario number shown.References shown.Seconds (List.map (sprintf "%.1f") shown.Portraits) (List.map (sprintf "%.1f") shown.Encoding) shown.Reused shown.Peak (shown.Error |> Option.defaultValue "")
                  // One fault is enough: nothing more is loaded.
                  if shown.Error.IsSome then stopping.Cancel()
                  shown ]

let drawn =
    try
        // One picture first, not counted: it reads the models from the disk.
        if not rehearsing then
            let warm: Illustrate.Picture = { Prompt = "a stone bridge in the rain"; Seed = 34UL; Width = 1024; Height = 768; References = [] }
            Comfy.run plain (Illustrate.graph warm) stopping.Token |> get |> orStop "the first picture" |> ignore

        let onCpu =
            match earlier with
            | Some run ->
                Json.deserialize<Shown list> (File.ReadAllText(Path.Combine(run, "results.json")))
                |> orStop "the earlier run"
                |> List.filter (fun shown -> shown.Arm <> "gpu")
            | None -> arm "cpu-a" plain @ arm "cpu-b" (Comfy.client (new HttpClient(wire ())) Comfy.defaults)

        onCpu
        @ arm "gpu" (Comfy.client (new HttpClient(new EncodesFirst())) Comfy.defaults)
    finally
        // On its own token: a stopped probe still gives the memory back.
        Comfy.free plain CancellationToken.None |> get |> ignore
        printfn "after: %A" (settleTo (idle.Value + margin) CancellationToken.None |> get)
        watcher |> Option.iter (fun watcher -> watcher.EnableRaisingEvents <- false; watcher.Kill(); watcher.WaitForExit())

// ---------- What it shows ----------

let median (values: float list) = if values.IsEmpty then nan else (List.sort values)[values.Length / 2]
let ofArm name = drawn |> List.filter (fun shown -> shown.Arm = name && shown.Image.IsSome)
printfn "\n| Arm | Pages | Median page s | Portraits s | Highest peak MiB | Encoding reused |\n|---|---|---|---|---|---|"

for name in [ "cpu-a"; "cpu-b"; "gpu" ] do
    let mine = ofArm name
    if not mine.IsEmpty then
        printfn "| %s | %d | %.1f | %s | %d | %b |" name mine.Length (mine |> List.map _.Seconds |> median) (mine |> List.collect _.Portraits |> List.map (sprintf "%.1f") |> String.concat ", ") (mine |> List.map _.Peak |> List.max) (mine |> List.forall _.Reused)

let saved = [ for shown in ofArm "gpu" do for before in ofArm "cpu-b" do if (before.Scenario, before.Page) = (shown.Scenario, shown.Page) then before.Seconds - shown.Seconds ]
printfn "\nsaved on the median picture: %.1f s (mark: 5)" (median saved)
let whole = drawn.Length = 3 * (wanted |> List.sumBy (snd >> List.length)) && drawn |> List.forall _.Error.IsNone
printfn "peak at most %d on every picture: %b; every page drawn: %b" limit (drawn |> List.forall (fun shown -> shown.Peak <= limit)) whole

let cell (shown: Shown) =
    match shown.Image with
    | Some image -> $"""<td><img src="{image}" width="480"><br>{shown.Arm} {shown.Seconds:F1} s, peak {shown.Peak}</td>"""
    | None -> $"<td>{shown.Arm}: {shown.Error}</td>"

let rows =
    [ for scenario, numbers in wanted do
          for number in numbers do
              let cells = drawn |> List.filter (fun shown -> shown.Scenario = scenario && shown.Page = number) |> List.map cell |> String.concat ""
              $"<tr><th>{scenario}<br>p{number}</th>{cells}</tr>" ]

Directory.CreateDirectory folder |> ignore
File.WriteAllText(Path.Combine(folder, "sheet.html"), $"""<!doctype html><meta charset="utf-8"><title>Encoder probe</title><table>{String.concat "\n" rows}</table>""")
File.WriteAllText(Path.Combine(folder, "results.json"), Json.serialize drawn)
printfn "sheet: %s" (Path.Combine(folder, "sheet.html"))
if rehearsing then printfn "calls: %s" (String.Join(" ", calls))
exit (if whole then 0 else 1)
