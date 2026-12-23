// #337 belief run (marks: docs/design/belief.md section 9). For each frozen opening (page 0, act 1 detailed) both a half
// right and a mistaken belief are drafted, as the plot step drafts one. Then some openings are played with one of them: page 0
// is written again with the belief in its brief, and a cooperative player makes for the place the journal gives. A mistaken
// story stops two pages after the lead is due, a half right one the page after the turning point is due, both at six.
// Play itself never mistakes act 1: it stands in for the later acts here, since no saved story has enough of them.
// Page 1 of every story is played before any page 2. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/belief-build
//   dotnet fsi --lib:.run/belief-build -r:<each dll> spikes/belief-337/play.fsx <seen|blind> <out.jsonl> <cap minutes> [--dry]

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Start =
    { Run: string
      Scenario: string
      Seed: int
      Place: string
      Event: string }

let turns = 6
let args = fsi.CommandLineArgs |> Array.skip 1
let set = args[0]
let out = args[1]
let cap = TimeSpan.FromMinutes(float args[2])
let dry = Array.contains "--dry" args
let none = CancellationToken.None

/// The belief each opening is played with.
let played =
    match set with
    | "seen" -> [ 0, Mistaken; 1, HalfRight; 2, Mistaken ]
    | "blind" -> [ 0, Mistaken; 1, HalfRight; 2, Mistaken; 3, HalfRight; 4, Mistaken; 5, HalfRight; 6, Mistaken; 8, Mistaken ]
    | other -> failwith $"no set {other}"
    |> Map.ofList

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let starts =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"{set}.json")))

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

let persona =
    match scenarios["compass-cooperative"].Player with
    | Runner.Bot(persona, _) -> persona
    | Runner.Scripted _ -> failwith "no cooperative player"

let emit (row: obj) =
    File.AppendAllText(out, Json.serialize row + "\n")

let opening (start: Start) =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok found ->
        found
        |> Seq.pick (fun (name, seed, pages) ->
            if name = start.Scenario && seed = start.Seed then Some(Seq.head pages) else None)

type Story =
    { Index: int
      Start: Start
      Soundness: Soundness
      mutable Pages: Page list
      mutable ToldAt: int option
      mutable Dead: bool }

let private has (test: Event -> bool) (page: Page) =
    defaultArg page.Arced [] |> List.exists test

let private plot (story: Story) =
    task {
        let! plotted = PlotStep.plotStep (PlotStep.plotter engine) story.Pages none
        let arced = plotted.Arc @ plotted.Looks
        let last = List.last story.Pages

        story.Pages <-
            List.truncate (story.Pages.Length - 1) story.Pages
            @ [ { last with
                    Plotted = plotted.Notebook |> Option.orElse last.Plotted
                    Arced = if arced.IsEmpty then last.Arced else Some arced } ]
    }

let private wordsOf (world: World) =
    Beliefs.current world
    |> Option.map (Beliefs.words world >> fun (words, told) -> $"{words} {told}")
    |> Option.toObj

let private write (story: Story) (before: World) (number: int) (input: string) (broken: obj) =
    let world = Evolve.ofPages story.Pages
    let last = List.last story.Pages

    emit
        {| Start = story.Index
           Soundness = story.Soundness
           Turn = number
           Input = input
           Broken = broken
           Place = (world.Locations.TryFind world.PartyLocation |> Option.map _.Name |> Option.toObj)
           // What the storyteller had while this page was written, and what the journal says after it.
           Before = wordsOf before
           After = wordsOf world
           Truth = (Beliefs.truthWords world 1 |> Option.toObj)
           Due =
            [ for note in before.Notebook.Pending do
                  match note with
                  | Arrival(what, _) -> what
                  | _ -> () ]
           LeadTold = last |> has (fun event -> event.IsHappeningTold)
           TurnOpened = last |> has (fun event -> event.IsBeatOpened)
           Turned = last |> has (fun event -> event.IsBeliefTurned)
           Page = last |}

let private believedPlace (world: World) =
    Beliefs.current world
    |> Option.bind _.Place
    |> Option.bind (fun key -> world.Arc |> Option.bind (StoryArc.tryCast key))
    |> Option.map _.Name
    |> Option.defaultValue "somewhere new"

let private step (story: Story) (number: int) =
    task {
        try
            let before = Evolve.ofPages story.Pages
            let header = Runner.header None scenarios[story.Start.Scenario] story.Start.Seed

            let bot =
                Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot persona) 0.9f

            let! move, _, _ =
                Llm.runJson<Schema.PlayerMove>
                    bot
                    "playermove"
                    Schema.playerMove
                    (Runner.botPrompt story.Pages
                     + $"\n\nThe party means to get to {believedPlace before}: make your way there, and once there deal with what you find.")
                    none

            let said =
                match move with
                | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                | _ -> "We press on."

            let! outcome, _ = Runner.withRetry (fun () -> Pipeline.turn engine header story.Pages said ignore none)

            match outcome with
            | Error error ->
                story.Dead <- true
                emit {| Start = story.Index; Turn = number; Failed = error |}
            | Ok page ->
                story.Pages <- story.Pages @ [ page ]
                do! plot story

                let due (event: Event) =
                    match story.Soundness with
                    | Mistaken -> event.IsHappeningTold || event.IsBeatOpened
                    | _ -> event.IsBeatOpened

                if story.ToldAt.IsNone && has due (List.last story.Pages) then
                    story.ToldAt <- Some number

                write story before number said (box (Invariants.checkPage before (List.last story.Pages)))
        with error ->
            story.Dead <- true
            emit {| Start = story.Index; Turn = number; Failed = error.Message |}
    }

let private drafted (index: int) (page: Page) (soundness: Soundness) =
    task {
        let world = Evolve.fold Evolve.empty page.Events
        let refusals = ConcurrentQueue<string>()
        let calls = ConcurrentQueue<ArcDraft.Belief option>()
        let real = ArcStep.writer engine

        let writer =
            { real with
                Noted = refusals.Enqueue
                Belief =
                    fun soundness tellers prompt ct ->
                        task {
                            let! reply = real.Belief soundness tellers prompt ct
                            calls.Enqueue(Result.toOption reply)
                            return reply
                        } }

        let clock = Stopwatch.StartNew()
        let! formed = ArcStep.believing None writer world [ page ] 1 0 soundness none
        let seconds = clock.Elapsed.TotalSeconds
        let after = Evolve.fold world formed

        emit
            {| Start = index
               Draft = soundness
               Seconds = seconds
               Kept = after.BeliefPlans |> List.exists (fun plan -> plan.Soundness = soundness)
               Calls = List.ofSeq calls
               Refused = List.ofSeq refusals
               Believed = wordsOf after
               Truth = (Beliefs.truthWords after 1 |> Option.toObj)
               Lead = (after.BeliefPlans |> List.tryLast |> Option.bind _.Lead |> Option.toObj)
               TurningPoint = (after.Arc |> Option.bind (StoryArc.turnOf 1) |> Option.map _.What |> Option.toObj)
               TruePlace =
                (after.Arc
                 |> Option.bind (fun arc -> StoryArc.turnOf 1 arc |> Option.bind (StoryArc.placeOf arc))
                 |> Option.map _.Name
                 |> Option.toObj)
               Throughline = (after.Arc |> Option.map _.Throughline |> Option.toObj)
               Opening = page.Narration
               Cast =
                [ for entry in (after.Arc |> Option.map _.Cast |> Option.defaultValue []) -> $"{entry.Name}: {entry.Role}" ] |}

        return formed
    }

/// Page 0 with a belief in its brief, written as `Pipeline.opening` writes it.
let private told (page: Page) (formed: Event list) =
    task {
        let page =
            { page with
                Events = page.Events @ formed
                Plotted = None
                Arced = None }

        let world = Evolve.ofPages [ page ]
        let arc = world.Arc.Value

        let names =
            arc.Opening.Present |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.map _.Name

        let seen = PlayersView.seen [ { page with Narration = "" } ] (String.concat "\n" names) world
        let prompt = Prompts.openingUser (Slice.narratorsState seen []) + ArcPrompts.openingBrief world

        if dry then
            printfn "%s\n----" (ArcPrompts.openingBrief world)
            return page
        else
            let! parts =
                Llm.stream engine.Narrator prompt none
                |> TaskSeq.choose (fun item ->
                    match item with
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> TaskSeq.toListAsync

            return
                { page with
                    Narration = (String.Concat parts).Trim() }
    }

let clock = Stopwatch.StartNew()

(task {
    if dry then
        for index, start in List.indexed starts do
            let page = opening start
            let world = Evolve.fold Evolve.empty page.Events
            let arc = world.Arc.Value
            let act = arc.Acts.Head
            let tellers = Beliefs.tellers world [ page ] arc |> List.map _.Name
            scenarios[start.Scenario] |> ignore
            printfn "== %d %s, tellers: %A" index start.Scenario tellers

            if index = 0 then
                printfn "%s" (ArcPrompts.beliefUser None world [ page ] arc act Mistaken tellers)

            let formed =
                Beliefs.plain 0 1 arc
                |> Option.map (fun (plan, first) -> BeliefFormed(plan, first, []))
                |> Option.toList

            let! _ = told page formed
            ()
    else
        let! mode = ModelGuard.detect "before the run"

        let stories = ResizeArray<Story>()

        for index, start in List.indexed starts do
            do! ModelGuard.ensure (ModelGuard.live mode) "before a draft"
            let page = opening start
            let! half = drafted index page HalfRight
            let! mistaken = drafted index page Mistaken

            match played.TryFind index with
            | Some soundness ->
                let! page = told page (if soundness = Mistaken then mistaken else half)

                let story =
                    { Index = index
                      Start = start
                      Soundness = soundness
                      Pages = [ page ]
                      ToldAt = None
                      Dead = false }

                do! plot story
                write story (Evolve.ofPages [ page ]) 0 "" (box [])
                stories.Add story
            | None -> ()

            printfn "opening %d done at %.1f min" index clock.Elapsed.TotalMinutes

        for number in 1..turns do
            for story in stories do
                let last = if story.Soundness = Mistaken then 2 else 1

                if
                    not story.Dead
                    && clock.Elapsed < cap
                    && (story.ToldAt |> Option.forall (fun told -> number <= told + last))
                then
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                    do! step story number

            printfn "pages %d done at %.1f min" number clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
