// Where #334 meets #444 (docs/design/jobs-in-play.md section 4v): somebody has a job on offer and hides something. Each line goes
// through the steps of a turn before the dice, and both questions are asked on the same reading: do the words go for what
// they hide, and does the job get told?
//   dotnet fsi spikes/side-jobs-334/join-444.fsx check [set]
//   dotnet fsi spikes/side-jobs-334/join-444.fsx <out.jsonl> [set]     (Gemma, through gpu.sh; stops by itself at 130 seconds)
// It reads the build in .run/eval-join (a copy of src/RPGGen.Eval/bin/Debug/net11.0).
#r "../../.run/eval-join/FSharp.SystemTextJson.dll"
#r "../../.run/eval-join/RPGGen.Core.dll"
#r "../../.run/eval-join/RPGGen.Engine.dll"
#r "../../.run/eval-join/RPGGen.Eval.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Key: string
      Trial: string
      Hides: string
      Line: string
      Presses: bool }

let sets = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "side-quests")
let out = fsi.CommandLineArgs[1]

// join-444 is the first set, join-444-2 the second.
let set = if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "join-444"

let items =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set + ".json"))
    |> Json.deserialize<Item list>
    |> Result.defaultWith failwith

let jobs =
    let situations =
        [ "situations"; "situations-blind"; "situations-blind2"; "situations-play"; "situations-play2" ]
        |> List.collect (fun name -> SideQuestSet.load (Path.Combine(sets, name + ".json")))

    JobTrials.jobs situations (JobTrials.load (Path.Combine(sets, "trials.json")))

let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

/// The town, with the job on offer and nobody told of it; whoever has it stands there and hides something.
let pageOf (item: Item) =
    let _, job = jobs |> List.find (fun (trial, _) -> trial.Key = item.Trial)
    let opening = JobSamples.opening template job.Situation job.Roll
    let name = job.Roll.Asker

    let events =
        opening.Events
        |> List.filter (fun event -> not (event.IsQuestStarted || event.IsHookTaken || event.IsItemTransferred))
        |> List.map (function
            | CharacterCreated person when person.Name = name ->
                CharacterCreated
                    { person with
                        Concept = $"{person.Concept}; hides that this person {item.Hides}" }
            | event -> event)

    { opening with
        Number = 0
        Events = events
        Summary = $"The party came to {job.Situation.Place.Name} and met {name}."
        Narration =
            $"{job.Situation.Place.Description} {name}, {job.Roll.Trouble.Asker.Look}, stands near them and nods to them." },
    name

if out = "check" then
    for item in items do
        let page, name = pageOf item
        let world = Evolve.ofPages [ page ]
        let company = Asked.company (PlayersView.world [ page ] world)
        let asker = company |> List.tryFind (fun person -> person.Name = name)
        let offers = JobOffer.untold world 1

        printfn
            "%s here %b mayTell %b offers %d concept %b company %d"
            item.Key
            asker.IsSome
            (Truths.mayTell [ page ] (Option.toList asker) |> List.isEmpty |> not)
            offers.Length
            (asker |> Option.exists (fun person -> person.Concept.Contains "hides"))
            company.Length
else
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let ct = CancellationToken.None
    let clock = Diagnostics.Stopwatch.StartNew()

    for repeat in 1..3 do
        for item in items do
            if clock.Elapsed.TotalSeconds < 130.0 then
                let page, _ = pageOf item
                let pages = [ page ]
                let world = Evolve.ofPages pages

                match (Interpret.interpret engine world (Interpret.view world pages) item.Line ct).Result with
                | Ok(planned, _), _, _ ->
                    let joining = (JoinStep.ofWords engine world pages (Shared.PlayerTurn.first item.Line) planned ct).Result
                    let actions = Helping.joined world joining.Actions

                    let pressed, asked =
                        (TruthStep.goesFor
                            (Shared.askSecretOdds engine)
                            world
                            pages
                            joining.Asked.Answer
                            actions
                            item.Line
                            ct)
                            .Result

                    let telling = (JobTelling.find engine world pages item.Line actions joining.Asked.Answer ct).Result

                    File.AppendAllText(
                        out,
                        Json.serialize
                            {| Key = item.Key
                               Repeat = repeat
                               Presses = item.Presses
                               IsNobody = joining.Asking.IsNobody
                               GoesFor = pressed.IsSome
                               IsAsked = asked |> List.exists (fun call -> call.Agent = "hidesasked")
                               // The Interpreter planned a roll to get an answer out of them.
                               IsRolling =
                                Truths.pressed world (Asked.company (PlayersView.world pages world)) actions
                                |> List.isEmpty
                                |> not
                               Told = telling.Offer.IsSome
                               Rolls = actions |> List.filter (fun action -> not action.Kind.IsNoRoll) |> List.length |}
                        + "\n"
                    )
                | Error error, _, _ -> printfn "%s: %A" item.Key error

    printfn "%.0f s" clock.Elapsed.TotalSeconds
