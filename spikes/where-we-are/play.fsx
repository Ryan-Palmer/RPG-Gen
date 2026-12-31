/// #502, #589, #493 on today's build: each scene of scenes.tsv as one full turn from its saved start, three plays, other dice.
///   dotnet fsi spikes/where-we-are/play.fsx check <runs>                       no model: every start is there
///   dotnet fsi spikes/where-we-are/play.fsx play <runs> <half 0|1> <out.jsonl>  NEEDS THE GPU: only through .run/gpu.sh
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs
let mode, runs = args[1], args[2]
/// The scenes and how many plays of each: `scenes.tsv` 3, or the last two arguments.
let file, times = if args.Length > 6 then args[5], int args[6] else "scenes.tsv", 3

type Scene =
    { Id: string; Ticket: string; Group: string; Place: string; Fault: string
      Scenario: string; Seed: int; Turn: Saved.Turn; Input: string; Toward: LocationId option }

let scenes =
    [ for row in File.ReadAllLines $"spikes/where-we-are/{file}" |> Array.map (_.Split('\t')) do
          let scenario, seed = let parts = row[4].Split '/' in parts[0], parts[1]
          let story: RPGGen.Eval.StoryJudge.Story =
              // A folder of the app's own stories: "stories:<folder>".
              if row[3].StartsWith "stories:" then
                  let saved =
                      Store.load (Store.StoriesRoot(row[3].Substring 8)) scenario |> Result.defaultWith failwith
                  { Scenario = scenario; Seed = int seed; Pages = saved.Pages }
              else
                  RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[3]))
                  |> Result.defaultWith (fun error -> failwith $"{row[0]}: {error}")
                  |> List.find (fun story -> story.Scenario = scenario && string story.Seed = seed)
          let turn =
              Saved.turns (row[3], story)
              |> List.tryFind (fun turn -> turn.Page.Number = int row[5])
              |> Option.defaultWith (fun () -> failwith $"{row[0]}: no page {row[5]}")
          // "hard": the last way to the place is a climb that nobody has won (walks.tsv).
          let turn =
              if row[2] <> "hard" then turn
              else
                  let goal = (PartyMove.walkFor turn.Earlier turn.Before row[6]).Value
                  let path = (Road.walkTo turn.Earlier turn.Before goal).Value
                  let from = path[path.Length - 2]
                  let climb = DcSet { Against = Obstacles.way from goal; Check = SkillCheck Athletics; Difficulty = Medium }
                  let last = List.last turn.Earlier
                  let earlier = List.take (turn.Earlier.Length - 1) turn.Earlier @ [ { last with Events = last.Events @ [ climb ] } ]
                  { turn with Earlier = earlier; Before = Evolve.fold turn.Before [ climb ] }
          let input = if row[6] = "" then turn.Page.Input else row[6]
          // The map's button writes exactly this line.
          let toward =
              turn.Before.Locations.Values
              |> Seq.tryFind (fun place -> row[6] = "" && input = $"We go to {place.Name}.")
              |> Option.map _.Id
          { Id = row[0]; Ticket = row[1]; Group = row[2]; Place = row[7]; Fault = row[8]
            Scenario = scenario; Seed = story.Seed; Turn = turn; Input = input; Toward = toward } ]

type Person = { Name: string; Party: bool; At: string; Life: string }

type Told =
    { Id: string; Play: int; Ticket: string; Group: string; Fault: string; Input: string; Pressed: bool; Asked: string
      Here: string; Ended: string; Known: string list; PeopleBefore: Person list; PeopleAfter: Person list
      Plan: string; Rolls: string; Beat: string; Page: string; Before: string; Ops: string
      Repaired: bool; Fight: bool; Seconds: float; Marks: string }

let people (world: World) =
    [ for person in world.Characters.Values do
          { Name = person.Name; Party = List.contains person.Id world.Party
            At = World.placeName world person.Location; Life = string person.Life } ]

if mode = "check" then
    for scene in scenes do
        let before = scene.Turn.Before
        PartyMove.walkFor scene.Turn.Earlier before scene.Input
        |> Option.iter (fun goal -> printfn "%A" (snd (PartyMove.walk scene.Turn.Earlier before scene.Input goal)))
        printfn $"{scene.Id} [{scene.Group}] {World.placeName before before.PartyLocation} fight {before.Combat.IsSome} press {scene.Toward.IsSome}: {scene.Input}"
else
    let half, out = int args[3], args[4]
    // The first play of every scene, then the second, then the third: a run that is cut short stays even.
    let plays = [ for play in 0 .. times - 1 do for scene in scenes -> play, scene ] |> List.indexed |> List.filter (fun (index, _) -> index % 2 = half) |> List.map snd

    // 15 GPU minutes were given: nothing new is begun after 14.
    let begun = Diagnostics.Stopwatch.StartNew()

    for play, scene in plays |> Seq.takeWhile (fun _ -> begun.Elapsed.TotalMinutes < (if file = "scenes.tsv" then 14.0 elif file = "walks.tsv" then 7.0 elif file.Contains "places-2" then 4.5 else 2.5)) do
        let turn = scene.Turn
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion; Id = scene.Id; Title = turn.Before.Bible.Title
              Seed = Rng.scenarioSeed scene.Scenario (scene.Seed + 1000 * play)
              Created = DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None }
        let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
        let sent = { Shared.PlayerTurn.first scene.Input with Toward = scene.Toward }
        let clock = Diagnostics.Stopwatch.StartNew()
        let result =
            try
                match (Pipeline.turnOrAsk engine header turn.Earlier sent ignore CancellationToken.None).Result with
                | Ok(Shared.Written page) -> Ok page
                | Ok(Shared.DmAsks(question, invites)) -> Error $"THE DM ASKS: {question} {invites}"
                | Error error -> Error error
            with error -> Error(string error)
        match result with
        | Error error -> printfn $"FAILED {scene.Id}.{play}: {error.Substring(0, min 300 error.Length)}"
        | Ok page ->
            let after = Evolve.fold turn.Before (Evolve.pageEvents page)
            let told =
                { Id = scene.Id; Play = play; Ticket = scene.Ticket; Group = scene.Group; Fault = scene.Fault; Input = scene.Input
                  Pressed = scene.Toward.IsSome; Asked = scene.Place
                  Here = World.placeName turn.Before turn.Before.PartyLocation; Ended = World.placeName after after.PartyLocation
                  Known = [ for place in after.Locations.Values -> place.Name ]
                  PeopleBefore = people turn.Before; PeopleAfter = people after
                  Plan = page.Actions |> List.map (fun act -> $"{act.Intent} [%A{act.Kind}]") |> String.concat " / "
                  Rolls = Slice.rolls turn.Before page.Rolls; Beat = page.Beat; Page = page.Narration
                  Before = (List.last turn.Earlier).Narration; Ops = Json.serialize page.Requested
                  Repaired = page.Repaired; Fight = after.Combat.IsSome; Seconds = clock.Elapsed.TotalSeconds
                  Marks = page.Timings |> Map.filter (fun name _ -> name.StartsWith "place" || name = "stayedhere" || name = "walkedfirst") |> Json.serialize }
            File.AppendAllText(out, Json.serialize told + "\n")
            printfn $"{scene.Id}.{play} {told.Here} -> {told.Ended} ({told.Seconds:F1} s) {told.Marks}"
