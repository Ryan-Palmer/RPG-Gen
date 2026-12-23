/// The feature kind (#27) changes no frozen request: no line of a frozen Interpreter or fight-orders set, and no line
/// of a scenario script, names a class feature, so each keeps the schema and prompt it had before features
/// (docs/design/class-features.md section 2). Nor does the players' view (#247): no frozen fixture hides anything, so
/// each request through `Interpret.view` is the one the full slice (`Slice.stateSlice`, `Schema.Ids.ofWorld`) made.
module RPGGen.Eval.Tests.FeatureRequestTests

open System.IO
open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private labelled name = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")

let private interpreterSets =
    [ "interpreter"; "interpreter-confirm"; "interpreter-owner"; "interpreter-adversarial" ]

let private fightSets = [ "fight-orders"; "fight-orders-blind"; "fight-orders-adversarial" ]

/// The party at `level`, with the feature pools it brings (a story's party may have grown by a script's later lines).
let private atLevel (level: int) (world: World) =
    world.Party
    |> List.fold
        (fun (soFar: World) id ->
            let character = soFar.Characters[id]
            Evolve.fold soFar (LevelGained(id, level, character.Hp) :: ClassFeatures.levelUp character level))
        world

[<Tests>]
let tests =
    testList
        "feature requests (#27)"
        [ test "every frozen Interpreter item's request is the request without features" {
              for name in interpreterSets do
                  for item in Labelled.load (labelled name) do
                      let world = Fixtures.world item.Fixture
                      let slice = Slice.stateSlice world []
                      let schema, prompt = Interpret.interpretRequest world (Interpret.view world []) item.Input

                      Expect.equal
                          (schema, prompt)
                          (let casters = Spellcasting.offeredCasters world item.Input world.Party

                           // The request as #119 makes it: casts offered as before, no features.
                           Schema.forType<Interpretation>((Schema.Ids.ofWorld world).offering world casters),
                           Prompts.interpretUser slice item.Input + Prompts.spellNote world casters)
                          $"{name}: {item.Input}"
          }

          test "every frozen fight-orders item's request is the request without features" {
              for name in fightSets do
                  for item in FightOrders.load (labelled name) do
                      let world = Fixtures.world item.Fixture
                      let fight = world.Combat |> Option.defaultWith (fun () -> failtest "a fight fixture")
                      let slice = Slice.stateSlice world []
                      let ids = Schema.Ids.forFight PartySide world fight
                      let _, schema, prompt = Interpret.ordersRequest world fight (Interpret.view world []) item.Input

                      Expect.equal
                          (schema, prompt)
                          (let casters =
                              Spellcasting.offeredCasters world item.Input (ids.Members |> List.map CharacterId)

                           let cast = ids.offering world casters

                           Schema.forType<Orders.RoundOrders> cast |> Schema.capTopList "Orders" ids.Members.Length,
                           Prompts.ordersUser slice (Prompts.roundBlock world fight) item.Input
                           + Prompts.spellNote world casters)
                          $"{name}: {item.Input}"
          }

          test "no scenario script line names a feature of its party, at levels 1 to 3" {
              let scenarios = Path.Combine(Context.repoRoot, "evals", "scenarios")

              for path in Directory.GetFiles(scenarios, "*.json", SearchOption.AllDirectories) do
                  use doc = JsonDocument.Parse(File.ReadAllText path)

                  match doc.RootElement.TryGetProperty "opening", doc.RootElement.TryGetProperty "script" with
                  | (true, opening), (true, script) ->
                      let opened =
                          match Setup.opening Samples.scenarioOpenings[opening.GetString() |> string] with
                          | Ok events -> Evolve.fold Evolve.empty events
                          | Error errors -> failtestf "%A" errors

                      for level in 1..3 do
                          let world = atLevel level opened

                          for line in script.EnumerateArray() do
                              let input = line.GetString() |> string

                              Expect.isEmpty
                                  (ClassFeatures.offered world input world.Party)
                                  $"{Path.GetFileName path} (level {level}): {input}"
                  | _ -> ()
          }
          // #177: the feature check refuses no frozen line but the feature set's two refuse items for a member who
          // lacks the feature, whoever is taken as the only actor.
          test "the feature check refuses no frozen line but the two items of a feature the class lacks" {
              let lacked world input =
                  (world: World).Party
                  |> List.exists (fun member' -> not (ClassFeatures.lacking world input [ member' ]).IsEmpty)

              let refuseItems =
                  set
                      [ "Shen lays his hands on Korga to heal him by faith."
                        "Korga calls a divine spark down on the grey wolf." ]

              for name in interpreterSets @ [ "interpreter-features" ] do
                  for item in Labelled.load (labelled name) do
                      Expect.equal
                          (lacked (Fixtures.world item.Fixture) item.Input)
                          (refuseItems.Contains item.Input)
                          $"{name}: {item.Input}"

              for name in fightSets @ [ "fight-orders-features" ] do
                  for item in FightOrders.load (labelled name) do
                      Expect.isFalse (lacked (Fixtures.world item.Fixture) item.Input) $"{name}: {item.Input}"

              let scenarios = Path.Combine(Context.repoRoot, "evals", "scenarios")

              for path in Directory.GetFiles(scenarios, "*.json", SearchOption.AllDirectories) do
                  use doc = JsonDocument.Parse(File.ReadAllText path)

                  match doc.RootElement.TryGetProperty "opening", doc.RootElement.TryGetProperty "script" with
                  | (true, opening), (true, script) ->
                      let opened =
                          match Setup.opening Samples.scenarioOpenings[opening.GetString() |> string] with
                          | Ok events -> Evolve.fold Evolve.empty events
                          | Error errors -> failtestf "%A" errors

                      for line in script.EnumerateArray() do
                          let input = line.GetString() |> string
                          Expect.isFalse (lacked opened input) $"{Path.GetFileName path}: {input}"
                  | _ -> ()
          }
          // The view set (#247): what the players cannot see is in the full request and in no request through the view.
          test "the view set's requests hold no hidden or unnamed person; the full slice and ids did (#247)" {
              let world = Fixtures.world "view-shore"
              let pages = Fixtures.pages "view-shore"
              let input = "Bram attacks the goblin."
              let schema, prompt = Interpret.interpretRequest world (Interpret.view world pages) input
              let full = Slice.stateSlice world pages
              let fullSchema = Schema.forType<Interpretation>(Schema.Ids.ofWorld world)

              for name, id in [ "Goblin Skulker", "goblin-skulker"; "Corvin Hale", "corvin-hale" ] do
                  Expect.stringContains full name $"the full slice holds {name}"
                  Expect.stringContains fullSchema $"\"{id}\"" $"the full ids offer {id}"
                  Expect.isFalse (prompt.Contains name) $"the view's prompt holds no {name}"
                  Expect.isFalse (schema.Contains $"\"{id}\"") $"the view's ids offer no {id}"

              for name, id in [ "Bandit", "bandit"; "Wenna Saltgrave", "wenna-saltgrave" ] do
                  Expect.stringContains prompt name $"the view shows {name}"
                  Expect.stringContains schema $"\"{id}\"" $"the view offers {id}"

              Expect.isFalse (prompt.Contains "smuggler") "no arc role"
          } ]
