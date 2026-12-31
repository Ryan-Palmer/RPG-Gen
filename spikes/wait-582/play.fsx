/// #582: a companion told to wait, played for four turns in saved starts by this build (Gemma, through gpu.sh). Somebody at the
/// party's place joins in the start's last page. Marks: docs/design/companions-wait.md section 4.
///   dotnet fsi spikes/wait-582/play.fsx <runs folder> <out.jsonl> <how many starts> <seconds at most, 0: only list the starts>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let runs, out, count, limit =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3], float fsi.CommandLineArgs[4]

let context: Decide.Context =
    { Rng = Rng.fixedRolls [ 10 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty; RoundPage = false; Budget = Decide.Budget.Unchecked }

/// The start with somebody of the place in the party, who they are, and a place a few steps away.
let withCompanion (before: World) (pages: Page list) =
    let near = before.Locations[before.PartyLocation].Exits |> List.map _.To |> List.filter (fun place -> Road.isNear pages before place && not (Road.asksForRoll pages before place))

    let person =
        before.Characters.Values
        |> Seq.filter (fun person -> person.Kind = NonPlayer && person.Location = before.PartyLocation && person.Pronouns.IsSome && not (person.Name.StartsWith "The ") && person.Attitude <> Hostile)
        |> Seq.tryHead

    match near, person with
    | place :: _, Some person when before.Combat.IsNone && (StoryArc.atParty before).IsEmpty ->
        match Decide.applyOps context before [ JoinParty(person.Id, "fighter") ] with
        | _, events, [] ->
            let last = List.last pages
            Some(List.truncate (pages.Length - 1) pages @ [ { last with Events = Evolve.pageEvents last @ events; Plotted = None; Arced = None } ], person, place)
        | _ -> None
    | _ -> None

let starts =
    File.ReadAllLines "spikes/walk-and-act-574/starts.tsv"
    |> Array.filter ((<>) "")
    |> Array.map (fun line -> let row = line.Split '\t' in row[1], row[2])
    |> Array.distinct
    |> Seq.choose (fun (run, name) ->
        let scenario, seed = let parts = name.Split '/' in parts[0], int parts[1]
        match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
        | Error _ -> None
        | Ok stories ->
            stories
            |> List.tryFind (fun story -> story.Scenario = scenario && story.Seed = seed)
            |> Option.bind (fun story ->
                Saved.turns (run, story)
                |> List.tryPick (fun turn -> withCompanion turn.Before turn.Earlier |> Option.map (fun start -> run, name, turn.Page.Number, start))))
    |> Seq.distinctBy (fun (_, name, _, _) -> name)
    |> Seq.truncate count
    |> Seq.toList

let clock = Diagnostics.Stopwatch.StartNew()

for index, (run, name, number, (pages, person, place)) in List.indexed starts do
    let world = Evolve.ofPages pages
    let there, here = World.placeName world place, World.placeName world world.PartyLocation
    printfn $"{index} {name} page {number}: {person.Name}, from {here} to {there}"

    if limit > 0.0 then
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion; Id = $"wait-{index}"; Title = world.Bible.Title; Seed = Rng.scenarioSeed name number
              Created = DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None }

        let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

        let lines =
            [ $"{person.Name}, wait here for us. We go to {there}."
              "We look around for anything out of the ordinary."
              $"We go back to {here}."
              $"{person.Name}, come along. We go to {there}." ]

        lines
        |> List.fold
            (fun pages line ->
                if clock.Elapsed.TotalSeconds > limit then
                    pages
                else
                    match (Pipeline.turn engine header pages line ignore CancellationToken.None).Result with
                    | Error error ->
                        printfn $"  FAILED {line}: {error}"
                        pages
                    | Ok page ->
                        let pages = pages @ [ page ]
                        let after = Evolve.ofPages pages
                        let isWith = List.contains person.Id after.Party
                        let faults = Invariants.check (Evolve.ofPages (List.truncate (pages.Length - 1) pages)) after

                        File.AppendAllText(
                            out,
                            Json.serialize
                                {| Story = index; Who = person.Name; Input = line; At = World.placeName after after.PartyLocation; With = isWith
                                   WaitsAt = after.Waiting.TryFind person.Id |> Option.map (World.placeName after); Fight = after.Combat.IsSome
                                   Rejected = page.Rejected |> List.collect _.Errors; Faults = faults; Beat = page.Beat; Page = page.Narration |}
                            + "\n"
                        )

                        printfn $"  {line} -> at {World.placeName after after.PartyLocation}, with them: {isWith} {faults} ({clock.Elapsed.TotalSeconds:F0} s)"
                        pages)
            pages
        |> ignore
