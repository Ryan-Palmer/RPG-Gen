// #582 (docs/design/beat-after-log.md): the lines of lines.tsv as full turns, for four builds.
//   dotnet fsi --lib:<folder of a built RPGGen.Eval> spikes/beat-582/play.fsx <out folder> <arm> <head|anew|told> <minutes>
// head: plays and keeps every reply. anew: head once more, or the build whose ops come first: the interpreter and the dice from
// head's replies, all from the Resolver on live. told: a build that writes the beat again: head's replies up to that call, live
// from there. A line where a "told" build asks something else before that call is left out.
// Gemma, through gpu.sh. An arm that is stopped goes on where it was; no new line is begun after the minutes are over.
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
let minutes = float fsi.CommandLineArgs[4]
let file = Path.Combine(out, arm + ".jsonl")
let clock = Diagnostics.Stopwatch.StartNew()

type Told =
    { Id: string
      Kind: string
      Scene: string
      Input: string
      /// The beat that the storyteller was given.
      Beat: string
      /// The beat was written again.
      IsRetold: bool
      Seconds: float
      Page: Page }

/// Mutable by exception: a request handler, one for each line.
type Tape(folder: string, stop: CancellationTokenSource) =
    inherit DelegatingHandler(new HttpClientHandler())
    let sent = Collections.Concurrent.ConcurrentDictionary<string, int>()
    member val IsAnswered = false with get, set
    member val IsRetold = false with get, set

    member private _.Live(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let key = Cassette.key (string request.RequestUri) body
            let path = Path.Combine(folder, Cassette.fileName key (sent.AddOrUpdate(key, 0, (fun _ count -> count + 1))))
            let isPage = body.Contains "\"stream\":true"
            let isNamed (schema: string) = body.Contains $"\"name\":\"{schema}\""
            if isNamed "Resolution" then this.IsAnswered <- true
            if isNamed "Retold" then this.IsRetold <- true

            let isKept =
                match way with
                | "anew" -> not this.IsAnswered
                | "told" -> not isPage && not this.IsRetold
                | _ -> false

            if isKept && File.Exists path then
                match Json.deserialize<Cassette.Entry> (File.ReadAllText path) with
                | Ok(entry: Cassette.Entry) ->
                    return
                        new HttpResponseMessage(
                            enum<HttpStatusCode> entry.Status,
                            Content = new StringContent(entry.Response, Encoding.UTF8, Headers.MediaTypeHeaderValue.Parse entry.ContentType)
                        )
                | Error error -> return failwith error
            elif isKept && way = "told" then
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

/// The scene with a secret and one clue to it, held by somebody by name or by the place ("here").
let withClue (at: string) (truth: string) (clue: string) (fixture: ExploitFixtures.Fixture) =
    if at = "" then
        fixture
    else
        let world = Evolve.ofPages [ fixture.Page ]

        let site =
            if at = "here" then
                AtPlace world.PartyLocation
            else
                world.Characters.Values |> Seq.find (fun person -> person.Name = at) |> _.Id |> WithPerson

        let secret =
            { Truth = truth
              Clues = [ { Text = clue; Site = site; FoundOn = None } ]
              EarnedOn = None
              ToldOn = None }

        { fixture with
            Page =
                { fixture.Page with
                    Events = fixture.Page.Events @ [ NotebookUpdated { DmNotebook.Empty with Secrets = [ secret ] } ] } }

let lines = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "lines.tsv"))

for line in lines do
    match line.Split '\t' with
    | [| id; kind; scene; input; at; truth; clue |] when not (ready.Contains id) && clock.Elapsed.TotalMinutes < minutes ->
        let fixture = MechanicsScenes.scene scene |> withClue at truth clue
        use stop = new CancellationTokenSource()
        use tape = new Tape(Path.Combine(out, "tape", id), stop)
        use http = new HttpClient(tape, Timeout = TimeSpan.FromMinutes 10.0)
        let engine = Shared.create http Llm.defaults

        let beat = ref ""
        let hear = function Shared.Resolved(told, _, _, _) -> beat.Value <- told | _ -> ()
        let began = clock.Elapsed.TotalSeconds

        try
            let turn = Pipeline.turn engine (ExploitFixtures.header fixture ("beat-" + id) 1) [ fixture.Page ] input hear stop.Token

            match turn.Result with
            | Ok page ->
                Jsonl.append
                    file
                    { Id = id
                      Kind = kind
                      Scene = scene
                      Input = input
                      Beat = beat.Value
                      IsRetold = tape.IsRetold
                      Seconds = clock.Elapsed.TotalSeconds - began
                      Page = page }

                printfn "%s written%s" id (if tape.IsRetold then ", retold" else "")
            | Error error -> printfn "%s NO PAGE: %A" id error
        with error ->
            printfn "%s FAILED: %s" id error.Message
    | _ -> ()

let written = if File.Exists file then File.ReadAllLines(file).Length else 0
printfn "%s: %d pages kept in all, %.1f minutes" arm written clock.Elapsed.TotalMinutes
