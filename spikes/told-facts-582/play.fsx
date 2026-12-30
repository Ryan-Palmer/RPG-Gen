// #582 (docs/design/told-facts.md): the lines of lines.tsv as full turns. The head plays them once and every reply is kept;
// the other arms take the same dice, answers and beat from those replies, and only the storyteller's page is written anew.
//   dotnet fsi --lib:<folder of a built RPGGen.Eval> spikes/told-facts-582/play.fsx <out folder> <arm> <head|again|arm> <half 1|2> <minutes>
// head: plays and keeps. again: head once more, the page alone, which measures the noise. arm: another build; a page whose
// request is the head's own is the head's page. A request that the head never sent, before the page, ends the line: the arm
// would no longer be the same turn. Gemma, through gpu.sh. An arm that is stopped goes on where it was.
// Half 1 is lines 1, 3, 5 and so on of the file, half 2 the others. No new line is begun after the minutes are over.
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, arm, way = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let half, minutes = int fsi.CommandLineArgs[4], float fsi.CommandLineArgs[5]
let file = Path.Combine(out, arm + ".jsonl")
let clock = Diagnostics.Stopwatch.StartNew()

type Told =
    { Id: string
      Kind: string
      Scene: string
      Input: string
      /// The storyteller's request is the one the head sent.
      IsHeads: bool
      Request: string
      Page: Page }

/// Mutable by exception: a request handler, one for each line.
type Tape(folder: string, stop: CancellationTokenSource) =
    inherit DelegatingHandler(new HttpClientHandler())
    let sent = Collections.Concurrent.ConcurrentDictionary<string, int>()
    member val Request = "" with get, set
    member val IsHeads = false with get, set

    member private _.Live(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let key = Cassette.key (string request.RequestUri) body
            let path = Path.Combine(folder, Cassette.fileName key (sent.AddOrUpdate(key, 0, (fun _ count -> count + 1))))
            let isPage = this.Request = "" && body.Contains "\"stream\":true"
            let isAfter = this.Request <> ""

            if isPage then
                this.Request <- body
                this.IsHeads <- File.Exists path

            if way <> "head" && File.Exists path && not (isPage && way = "again") then
                match Json.deserialize<Cassette.Entry> (File.ReadAllText path) with
                | Ok(entry: Cassette.Entry) ->
                    return
                        new HttpResponseMessage(
                            enum<HttpStatusCode> entry.Status,
                            Content = new StringContent(entry.Response, Encoding.UTF8, Headers.MediaTypeHeaderValue.Parse entry.ContentType)
                        )
                | Error error -> return failwith error
            elif way <> "head" && not isPage && not isAfter then
                stop.Cancel()
                return failwith "the head never sent this request"
            else
                let! response = this.Live(request, ct)
                let! text = response.Content.ReadAsStringAsync ct
                let kind = match response.Content.Headers.ContentType with null -> "application/json" | known -> string known

                if way = "head" then
                    Directory.CreateDirectory folder |> ignore
                    let entry: Cassette.Entry =
                        { Url = string request.RequestUri
                          Request = body
                          Status = int response.StatusCode
                          ContentType = kind
                          Response = text }

                    File.WriteAllText(path, Json.serialize entry)

                return
                    new HttpResponseMessage(
                        response.StatusCode,
                        Content = new StringContent(text, Encoding.UTF8, Headers.MediaTypeHeaderValue.Parse kind)
                    )
        }

Directory.CreateDirectory out |> ignore

let ready =
    if File.Exists file then
        match Jsonl.read<Told> file with
        | Ok told -> told |> List.map _.Id |> Set.ofList
        | Error error -> failwith error
    else
        Set.empty

let lines =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "lines.tsv"))
    |> Array.indexed
    |> Array.filter (fun (index, _) -> index % 2 = half - 1)
    |> Array.map snd

for line in lines do
    match line.Split '\t' with
    | [| id; kind; scene; input |] when not (ready.Contains id) && clock.Elapsed.TotalMinutes < minutes ->
        let fixture = MechanicsScenes.scene scene
        use stop = new CancellationTokenSource()
        use tape = new Tape(Path.Combine(out, "tape", id), stop)
        use http = new HttpClient(tape, Timeout = TimeSpan.FromMinutes 10.0)
        let engine = Shared.create http Llm.defaults

        try
            let turn = Pipeline.turn engine (ExploitFixtures.header fixture ("told-" + id) 1) [ fixture.Page ] input ignore stop.Token

            match turn.Result with
            | Ok page ->
                Jsonl.append
                    file
                    { Id = id
                      Kind = kind
                      Scene = scene
                      Input = input
                      IsHeads = tape.IsHeads
                      Request = tape.Request
                      Page = page }

                printfn "%s %s" id (if tape.IsHeads && way = "arm" then "as head" else "written")
            | Error error -> printfn "%s NO PAGE: %A" id error
        with error ->
            printfn "%s FAILED: %s" id error.Message
    | _ -> ()

let written = if File.Exists file then File.ReadAllLines(file).Length else 0
printfn "%s: %d pages kept in all, %.1f minutes" arm written clock.Elapsed.TotalMinutes
