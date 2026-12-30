// #382, #392: each turn of sets.tsv taken again by the build this script stands beside, with the saved reading of the line
// (so the same act is refused and the same dice fall). Head: this script and sets.tsv copied into a checkout of head.
//   dotnet fsi spikes/refused-acts/play.fsx check <runs folder> <out.jsonl> <gate|tune>   no model: the requests, with a canned beat
//   dotnet fsi spikes/refused-acts/play.fsx play  <runs folder> <out.jsonl> <gate|tune>   Gemma, through gpu.sh
//   A last argument, a file of cases (run|story|page), takes those alone: the pages that the claims part had changed.
#load "../story-bugs/saved.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let part, runs, out, set' = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]
let live = part = "play"
/// A file of cases (run|story|page) to take alone; without one, every row of the set.
let only = fsi.CommandLineArgs |> Array.tryItem 5 |> Option.map (File.ReadAllLines >> Set.ofArray)

/// Another file of rows than this folder's (#590).
let setsFile =
    Environment.GetEnvironmentVariable "RPGGEN_SETS" |> Option.ofObj |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "sets.tsv"))

type Told =
    { Case: string
      Kind: string
      Hero: string
      About: string
      Input: string
      Resolve: string
      Narrate: string
      Rolls: string
      Beat: string
      Page: string
      Before: string
      Timings: Map<string, float> }

/// Always answers with `reply`, and keeps the last request.
type Canned(reply: string) =
    member val Asked = "" with get, set
    interface IChatClient with
        member this.GetResponseAsync(messages, _, _) =
            this.Asked <- messages |> Seq.map _.Text |> String.concat "\n"
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member this.GetStreamingResponseAsync(messages, options, ct) =
            this.Asked <- messages |> Seq.map _.Text |> String.concat "\n"
            ChatResponse(ChatMessage(ChatRole.Assistant, reply)).ToChatResponseUpdates()
            |> fun updates -> FSharp.Control.TaskSeq.ofSeq updates
        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// Keeps the body of the requests of the Resolver and the Narrator.
type Keeping() =
    inherit DelegatingHandler(new HttpClientHandler())
    member val Resolve = "" with get, set
    member val Narrate = "" with get, set
    member private _.Forward(request, ct) = base.SendAsync(request, ct)
    override this.SendAsync(request, ct) =
        task {
            let! body = match request.Content with null -> Task.FromResult "" | content -> content.ReadAsStringAsync ct
            if this.Resolve = "" && body.Contains "You are the rules-keeper" then this.Resolve <- body
            if this.Narrate = "" && body.Contains "\"stream\":true" then this.Narrate <- body
            if not live then
                return new HttpResponseMessage(HttpStatusCode.NotFound)
            else
                return! this.Forward(request, ct)
        }

let resolution =
    { Beat = "The rain falls."; Time = Moments 6; Ops = []; Illustration = { Shot = "The place"; Mood = "grim" }; Summary = "It rained."; Reply = None }

let stories = Collections.Generic.Dictionary<string, StoryJudge.Story list>()

for line in File.ReadAllLines(setsFile) do
    match line.Split '\t' with
    | [| set; kind; run; name; number; who; about |] when set = set' && (only |> Option.forall _.Contains(String.Join("|", run, name, number))) ->
        if not (stories.ContainsKey run) then
            stories[run] <- StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith
        let scenario, seed = let parts = name.Split '/' in parts[0], int parts[1]
        let story = stories[run] |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = int number)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = name
              Title = turn.Before.Bible.Title
              Seed = Rng.scenarioSeed scenario seed
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let keeping = new Keeping()
        let http = new HttpClient(keeping, Timeout = TimeSpan.FromMinutes 5.0)
        let read = new Canned(Json.serialize { Actions = turn.Page.Actions })
        let resolver, narrator = new Canned(Json.serialize resolution), new Canned("The rain falls on them all.")
        let whole = Shared.create http Llm.defaults
        let reading = { whole with Interpreter = Llm.agent read "interpreter" "" 0.0f }

        let engine =
            if live then
                reading
            else
                { reading with
                    Resolver = Llm.agent resolver "resolver" "" 0.0f
                    Narrator = Llm.agent narrator "narrator" "" 0.0f }

        match (Pipeline.turn engine header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result with
        | Ok page ->
            let told =
                { Case = String.Join("|", run, name, number)
                  Kind = kind
                  Hero = turn.Before.Characters[CharacterId who].Name
                  About = about
                  Input = turn.Page.Input
                  Resolve = (if live then keeping.Resolve else resolver.Asked)
                  Narrate = (if live then keeping.Narrate else narrator.Asked)
                  Rolls = Slice.rolls turn.Before page.Rolls
                  Beat = page.Beat
                  Page = page.Narration
                  Before = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
                  Timings = page.Timings }
            File.AppendAllText(out, Json.serialize told + "\n")
        | Error error -> printfn $"{line}: {error}"
    | _ -> ()
