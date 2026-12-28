// #568, from spikes/exploring-500/play.fsx: each turn of a set taken again by the build this script stands beside, with the saved reading of the line, so the same dice fall.
// A sixth column in the set is a seed of its own for the dice (#499).
// Head: this folder copied into a checkout of head.
//   dotnet fsi spikes/lost-look-568/play.fsx check|play <runs folder> <out.jsonl> <set> <minutes, a cap>   (play: Gemma, through gpu.sh)
// With `kinds.tsv` as a sixth argument the set's pages with nothing won are played alone, and the question about a lost look is
// answered from that file (case, act, answer) and not by the model (section 11).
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

let live, runs, out, set', cap =
    fsi.CommandLineArgs[1] = "play", fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4], float fsi.CommandLineArgs[5]

let kinds =
    if fsi.CommandLineArgs.Length > 6 then
        File.ReadAllLines fsi.CommandLineArgs[6] |> Array.map (fun line -> let row = line.Split '\t' in row[0], (row[1], row[2])) |> List.ofArray
    else []

/// The reply a model that is sure of `word` would send.
let sure (word: string) =
    let text = $"""{{"choices":[{{"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}]}}}}]}}"""
    new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(text, Text.Encoding.UTF8, "application/json"))

type Told = { Case: string; Kind: string; Input: string; Note: string; Rolls: string; Beat: string; Ops: string; Page: string; Saved: string; Before: string list; Seconds: float }

/// Always answers with `reply`.
type Canned(reply: string) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member _.GetStreamingResponseAsync(_, _, _) =
            ChatResponse(ChatMessage(ChatRole.Assistant, reply)).ToChatResponseUpdates() |> FSharp.Control.TaskSeq.ofSeq
        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// Keeps the note as the Resolver's request has it.
type Keeping() =
    inherit DelegatingHandler(new HttpClientHandler())
    member val Note = "" with get, set
    member val Kinds: (string * string) list = [] with get, set
    member private _.Forward(request, ct) = base.SendAsync(request, ct)
    override this.SendAsync(request, ct) =
        task {
            let! body = match request.Content with null -> Task.FromResult "" | content -> content.ReadAsStringAsync ct
            let start = body.IndexOf "WHAT CAME OF IT"
            if this.Note = "" && start >= 0 then this.Note <- body.Substring(start, min 2500 (body.Length - start))
            if not this.Kinds.IsEmpty && body.Contains "What would serve this look better?" then
                let escaped (text: string) = (Text.Json.JsonSerializer.Serialize text).Trim '"'
                return this.Kinds |> List.find (fun (act, _) -> body.Contains(": " + escaped act + "\\n")) |> snd |> sure
            elif live then return! this.Forward(request, ct) else return new HttpResponseMessage(HttpStatusCode.NotFound)
        }

let clock = Diagnostics.Stopwatch.StartNew()
let stories = Collections.Generic.Dictionary<string, StoryJudge.Story list>()

for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "sets.tsv")) do
    match line.Split '\t' |> List.ofArray with
    | set :: kind :: run :: name :: number :: dice when set = set' && clock.Elapsed.TotalMinutes < cap && (fsi.CommandLineArgs.Length <= 6 || kind = "lost") ->
        if not (stories.ContainsKey run) then
            stories[run] <- StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith
        let scenario, seed = let parts = name.Split '/' in parts[0], int parts[1]
        let story = stories[run] |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = int number)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = name
              Title = turn.Before.Bible.Title
              Seed = (match dice with own :: _ -> uint64 own | [] -> Rng.scenarioSeed scenario seed)
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let case = String.Join("|", run, name, number)
        let keeping = new Keeping(Kinds = (kinds |> List.filter (fst >> (=) case) |> List.map snd))
        let whole = Shared.create (new HttpClient(keeping, Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
        let reading = { whole with Interpreter = Llm.agent (new Canned(Json.serialize { Actions = turn.Page.Actions })) "interpreter" "" 0.0f }
        let begun = clock.Elapsed.TotalSeconds

        let save (page: Page option) =
            let told =
                { Case = case
                  Kind = kind
                  Input = turn.Page.Input
                  Note = keeping.Note
                  Rolls = page |> Option.map (fun page -> Slice.rolls turn.Before page.Rolls) |> Option.defaultValue ""
                  Beat = page |> Option.map _.Beat |> Option.defaultValue ""
                  Ops = page |> Option.map (fun page -> Json.serialize page.Events) |> Option.defaultValue ""
                  Page = page |> Option.map _.Narration |> Option.defaultValue ""
                  Saved = turn.Page.Narration
                  Before = turn.Earlier |> List.map _.Narration
                  Seconds = clock.Elapsed.TotalSeconds - begun }
            File.AppendAllText(out, Json.serialize told + "\n")

        // Without the model the turn stops at its first call; the request has been kept by then.
        let result =
            try
                (Pipeline.turn reading header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result |> Result.mapError string
            with error -> Error(if live then string error else "")

        match result with
        | Ok page -> save (Some page)
        | Error error -> if live then printfn $"{line}: {error}" else save None
    | _ -> ()

printfn $"{clock.Elapsed.TotalMinutes:F1} minutes"
