// #338 offline (no model). Saved stories to sleep in: a turn page of act 1 or later with an arc, no fight, danger
// or event pending, everyone alive, a long rest allowed and a dark hour within it. One for each scenario and arc, in an
// order fixed by the seed.
// Later files name places taken before: none of their arcs, nor a story of theirs, is chosen again.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/night-338/pick.fsx <out.json> <how many> [taken.json ...]
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let suits (page: Page) (world: World) =
    let hour = World.minutes world.Clock % 1440 / 60

    page.Number >= 4
    && page.Round.IsNone
    && world.Combat.IsNone
    && world.Notebook.Danger |> Option.forall _.Stage.IsOver
    && not (world.Notebook.Pending |> List.exists _.IsComplication)
    && not (StoryArc.nextTurn world |> Option.exists _.Turn)
    && world.Party |> List.forall (fun id -> world.Characters[id].Life = Alive)
    && (Rest.restRefusal world LongRest).IsNone
    && (hour >= 15 || hour < 4)
    && (Night.unwritten world).IsSome

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      let pages = List.ofSeq pages

                      if not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome then
                          match
                              List.zip pages (Pacing.worldsOf pages)
                              |> List.filter (fun (page, world) -> suits page world)
                              |> List.tryLast
                          with
                          | Some(page, world) ->
                              {| Run = Path.GetFileName folder
                                 Scenario = name
                                 Seed = seed
                                 Page = page.Number
                                 Arc = world.Arc.Value.Throughline |}
                          | None -> () ]

type Taken =
    { Arc: string
      Scenario: string
      Seed: int
      Run: string }

let taken =
    [ for before in Array.skip 3 fsi.CommandLineArgs do
          yield! JsonSerializer.Deserialize<Taken list>(File.ReadAllText before) ]

/// Only stories of this checkout's scenarios: the run needs their opening and player.
let known =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          for scenario in Runner.loadScenarios folder do
              scenario.Name ]
    |> Set.ofList

let random = Random 338

let chosen =
    found
    // Old runs' words still hold arc keys, which the build of today replaces by names.
    |> List.filter (fun one -> not (one.Arc.Contains "["))
    |> List.filter (fun one -> known.Contains one.Scenario)
    |> List.filter (fun one ->
        not (taken |> List.exists (fun before -> before.Arc = one.Arc || (before.Run, before.Scenario, before.Seed) = (one.Run, one.Scenario, one.Seed))))
    |> List.sortBy (fun _ -> random.Next())
    |> List.distinctBy _.Arc
    // As few of one scenario as will do.
    |> List.groupBy _.Scenario
    |> List.collect (snd >> List.indexed)
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate (int fsi.CommandLineArgs[2])

printfn "%d saved places to sleep, %d chosen" found.Length chosen.Length
File.WriteAllText(fsi.CommandLineArgs[1], JsonSerializer.Serialize(chosen, JsonSerializerOptions(WriteIndented = true)) + "\n")

for one in chosen do
    printfn "%s %d p%d %s" one.Scenario one.Seed one.Page one.Run
