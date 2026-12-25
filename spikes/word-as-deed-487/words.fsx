// #487: the words-only question alone, on acts that saved runs or a set give it. The question and the verdict are play's own.
//   dotnet fsi spikes/word-as-deed-487/words.fsx gather <out.jsonl>        every different act of the saved story runs that play would ask about; no model
//   dotnet fsi spikes/word-as-deed-487/words.fsx ask <set.jsonl> <part>/<parts> <label>
//   dotnet fsi spikes/word-as-deed-487/words.fsx plans <lines.json> <part>/<parts> <repeats> <label>   the plan of each line with the question (its answer) and before it
//   dotnet fsi spikes/word-as-deed-487/words.fsx pages <lines.json> <plans run>,<plans run>... <label>   mark 4: full turns of up to 25 lines whose plan was corrected
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let repo = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let runs = RunsRoot.folder repo

/// `Want`: says or does in a set with labels, "" for the saved acts.
type Act =
    { Id: string
      Want: string
      Input: string
      Actor: string
      Intent: string }

type Asked =
    { Id: string
      Want: string
      Input: string
      Actor: string
      Intent: string
      OnlySaid: bool
      Odds: Map<string, float> option list
      Seconds: float list }

let kindOf (action: PlannedAction) =
    use document = JsonDocument.Parse(Json.serialize action.Kind)

    if document.RootElement.ValueKind = JsonValueKind.Object then
        (Seq.head (document.RootElement.EnumerateObject())).Name
    else
        document.RootElement.ToString()

let gather (out: string) =
    let mutable unread = 0 // a count for the console only
    let plans = Collections.Generic.HashSet<string>()

    let acts =
        [ for folder in Directory.GetDirectories runs |> Array.sort do
              if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                  match StoryJudge.readStories folder with
                  | Error _ -> unread <- unread + 1
                  | Ok stories ->
                      for story in stories do
                          let worlds =
                              story.Pages
                              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                          for before, page in List.zip (List.truncate story.Pages.Length worlds) story.Pages do
                              match page.Interpreted with
                              | Some trace when page.Round.IsNone && before.Combat.IsNone ->
                                  plans.Add(page.Input + Json.serialize trace.Answer) |> ignore

                                  for action in trace.Answer do
                                      if WordsOnly.asks before page.Input action then
                                          page.Input, before.Characters[action.Actor].Name, action.Intent
                              | _ -> () ]
        |> List.distinct

    File.WriteAllLines(
        out,
        acts
        |> List.mapi (fun index (input, actor, intent) ->
            Json.serialize
                { Id = $"s{index + 1:D4}"
                  Want = ""
                  Input = input
                  Actor = actor
                  Intent = intent })
    )

    printfn $"{acts.Length} acts of {plans.Count} different plans; {unread} runs unread"

let started (label: string) =
    let folder = Directory.CreateDirectory(Path.Combine(runs, RunsRoot.runId label)).FullName
    folder, (ModelGuard.detect "before the run").Result

let own (part: string) (items: 'item list) =
    let numbers = part.Split '/' |> Array.map int

    items
    |> List.indexed
    |> List.filter (fun (index, _) -> index % numbers[1] = numbers[0] - 1)
    |> List.map snd

let ask (set: string) (part: string) (label: string) =
    task {
        let folder, mode = started label
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let clock = Diagnostics.Stopwatch.StartNew()

        for act in Jsonl.read<Act> set |> orFail |> own part do
            let! answers =
                SideQuestions.wordsOnlyOdds
                    engine
                    (QuestionPrompts.wordsOnlyQuestion act.Input act.Actor act.Intent)
                    CancellationToken.None

            Jsonl.append
                (Path.Combine(folder, "asked.jsonl"))
                { Id = act.Id
                  Want = act.Want
                  Input = act.Input
                  Actor = act.Actor
                  Intent = act.Intent
                  OnlySaid = WordsOnly.onlySaid (answers |> List.map fst)
                  Odds = answers |> List.map fst
                  Seconds = answers |> List.map (snd >> _.Seconds) }

        let asked = Jsonl.read<Asked>(Path.Combine(folder, "asked.jsonl")) |> orFail
        do! ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)"
        printfn $"{asked.Length} asked in {clock.Elapsed.TotalMinutes:F1} minutes; {folder}"

        for want, same in asked |> List.groupBy _.Want do
            let flagged = same |> List.filter _.OnlySaid
            let unsure = same |> List.filter (fun act -> act.Odds |> List.exists Option.isNone)
            printfn $"want '{want}': only said {flagged.Length} of {same.Length}; no odds {unsure.Length}"

        printfn $"seconds an act, median: {asked |> List.map (_.Seconds >> List.sum) |> Stats.median}"

        for act in asked do
            if (act.Want = "says" && not act.OnlySaid) || (act.Want <> "says" && act.OnlySaid) then
                printfn $"{act.Id} {act.Want}: {act.Input} => {act.Actor}: {act.Intent}: {Json.serialize act.Odds}"
    }

type Line =
    { Id: string
      Kind: string
      From: Runner.SavedStart
      Input: string }

type Planned =
    {
        Id: string
        Kind: string
        Repeat: int
        Input: string
        /// Actor, kind and intent of each act before the question, and after it.
        Before: string list
        After: string list
        Asked: int
        Seconds: float
    }

let plans (set: string) (part: string) (repeats: int) (label: string) =
    task {
        let folder, mode = started label
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let clock = Diagnostics.Stopwatch.StartNew()
        let lines = File.ReadAllText set |> Json.deserialize<Line list> |> orFail

        for repeat, line in List.allPairs [ 1..repeats ] (own part lines) do
            let pages =
                Runner.startPages
                    repo
                    { Name = line.From.Scenario
                      Opening = ""
                      Setup = []
                      Player = Runner.Scripted []
                      From = Some line.From }

            let world = Evolve.ofPages pages
            let view = Interpret.view world pages
            let schema, prompt = Interpret.interpretRequest world view line.Input

            let! result, _, _ =
                Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt CancellationToken.None

            match result with
            | Error error -> printfn $"{line.Id} {repeat}: {error}"
            | Ok read ->
                let before = Interpret.answerChecks world view line.Input read.Actions

                let! after, calls =
                    SideQuestions.askWordsOnly
                        (SideQuestions.wordsOnlyOdds engine)
                        world
                        line.Input
                        before
                        CancellationToken.None

                let shown =
                    List.map (fun (action: PlannedAction) ->
                        $"{Id.character action.Actor} [{kindOf action}] {action.Intent}")

                Jsonl.append
                    (Path.Combine(folder, "plans.jsonl"))
                    { Id = line.Id
                      Kind = line.Kind
                      Repeat = repeat
                      Input = line.Input
                      Before = shown before
                      After = shown after
                      Asked = calls |> List.filter (fun call -> call.Agent = "wordsasked") |> List.length
                      Seconds = calls |> List.sumBy _.Seconds }

        do! ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)"
        printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {folder}"
    }

type Written =
    {
        Id: string
        Input: string
        /// The question changed this turn's plan: only these pages count for mark 4.
        Corrected: bool
        Plan: string list
        Beat: string
        Text: string
    }

/// Full turns, as play writes them, of 25 of the corrected talk plans (drawn by a fixed seed).
let pages (set: string) (from: string list) (label: string) =
    task {
        let lines =
            File.ReadAllText set
            |> Json.deserialize<Line list>
            |> orFail
            |> List.map (fun line -> line.Id, line)
            |> Map.ofList

        let corrected =
            [ for run in from do
                  for plan in Jsonl.read<Planned>(Path.Combine(runs, run, "plans.jsonl")) |> orFail do
                      if plan.Kind = "talk" && plan.Before <> plan.After then
                          plan.Id, plan.Repeat ]
            |> List.sort
            |> List.randomShuffleWith (Random 487)
            |> List.truncate 25

        let folder, mode = started label
        use http = Cassette.httpClient Cassette.Live

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false }

        let clock = Diagnostics.Stopwatch.StartNew()

        for id, repeat in corrected do
            let line = lines[id]

            let start =
                Runner.startPages
                    repo
                    { Name = line.From.Scenario
                      Opening = ""
                      Setup = []
                      Player = Runner.Scripted []
                      From = Some line.From }

            let header: StoryHeader =
                { LogVersion = Store.currentLogVersion
                  Id = $"{id}-{repeat}"
                  Title = ""
                  Seed = Rng.scenarioSeed id repeat
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            match! Pipeline.turn engine header start line.Input ignore CancellationToken.None with
            | Error error -> printfn $"{id} {repeat}: no page: {error}"
            | Ok page ->
                Jsonl.append
                    (Path.Combine(folder, "written.jsonl"))
                    { Id = id
                      Input = line.Input
                      Corrected = page.Timings |> Map.tryFind "wordsonly" |> Option.exists (fun count -> count > 0.0)
                      Plan =
                        page.Actions
                        |> List.map (fun action -> $"{Id.character action.Actor} [{kindOf action}] {action.Intent}")
                      Beat = page.Beat
                      Text = page.Narration }

        do! ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)"
        printfn $"{corrected.Length} turns in {clock.Elapsed.TotalMinutes:F1} minutes; {folder}"
    }

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "gather"; out ] -> gather out
| [ "ask"; set; part; label ] -> (ask set part label).Wait()
| [ "plans"; set; part; repeats; label ] -> (plans set part (int repeats) label).Wait()
| [ "pages"; set; from; label ] -> (pages set (List.ofArray (from.Split ',')) label).Wait()
| other -> failwith $"unknown: {other}"
