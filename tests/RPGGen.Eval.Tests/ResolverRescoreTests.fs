/// `resolver-rescore` (#133): a saved Resolver answer scored again with this build's rules and drops.
module RPGGen.Eval.Tests.ResolverRescoreTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items =
    lazy (ResolverSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "resolver.json")))

/// The set's first item: Mira opens the iron chest with a forced 18, labelled create:item.
let private opened () = items.Value |> List.find (fun item -> item.Labels = [ "create:item" ] && item.Dice = [ 18 ])

let private silverware =
    Destination "iron-chest"
    |> fun destination ->
        CreateItem
            { Name = "Silverware"
              Description = "Tarnished silver spoons."
              Category = ItemCategory.Treasure
              SrdKey = None
              ValueCp = Some 50
              Destination = destination
              Quantity = 1 }

let private saved (item: ResolverSet.Item) (ops: Op list) (error: string option) : ResolverSet.Outcome =
    { Item = item
      Repeat = 1
      Beat = "Mira works the lock."
      Ops = ops
      FirstOps = []
      SlipDropped = []
      Rejected = 0
      Results = item.Labels |> List.map (fun label -> label, false)
      Seconds = 2.0
      MoveChecks = None
      MoveMade = None
      Error = error }

[<Tests>]
let tests =
    testList
        "resolver rescore"
        [ test "the tracked set's first item is the opened chest" {
              Expect.equal (opened ()).Fixture "compass-beach" "fixture"
          }

          test "a saved answer that creates the treasure scores create:item again" {
              let rescored = ResolverSet.rescore [ saved (opened ()) [ silverware ] None ]
              Expect.equal rescored.Head.Results [ "create:item", true ] "created"
              Expect.equal rescored.Head.Rejected 0 "nothing rejected"
          }

          test "a saved answer with no ops fails create:item" {
              let rescored = ResolverSet.rescore [ saved (opened ()) [] None ]
              Expect.equal rescored.Head.Results [ "create:item", false ] "nothing created"
          }

          test "an op the rules refuse is counted as rejected" {
              let hurtNobody = Damage(CharacterId "nobody", "a cut", Nuisance, Slashing)
              let rescored = ResolverSet.rescore [ saved (opened ()) [ silverware; hurtNobody ] None ]
              Expect.equal rescored.Head.Rejected 1 "no such character"
              Expect.equal rescored.Head.Results [ "create:item", true ] "the rest still applies"
          }

          test "an outcome with an error is kept as it was" {
              let failed = saved (opened ()) [ silverware ] (Some "timeout")
              Expect.equal (ResolverSet.rescore [ failed ]) [ failed ] "unchanged"
          }

          test "ablate (#260): the first answer replayed with fixPrices on and off shows what the net changed" {
              let torches =
                  CreateItem
                      { Name = "Torches"
                        Description = "A bundle of six torches."
                        Category = ItemCategory.Gear
                        SrdKey = Some "torch"
                        ValueCp = None
                        Destination = Destination "mira"
                        Quantity = 6 }

              let charged = ChangeGold(CharacterId "mira", -60)

              let outcome =
                  { saved (opened ()) [] None with
                      FirstOps = [ torches; charged ] }

              match ResolverSet.ablate ResolverSet.FixPrices [ outcome ] with
              | [ ablated ] ->
                  Expect.isTrue ablated.Fired "the net changed the answer"
                  Expect.equal ablated.Changed ([ ChangeGold(CharacterId "mira", -6) ], [ charged ]) "6 cp, not 60"
                  Expect.equal ablated.On ablated.Off "no label reads the price"
              | other -> failtest $"one answer expected, got {other.Length}"

              match ResolverSet.ablate (ResolverSet.Denial Denials.CoinGain) [ outcome ] with
              | [ ablated ] -> Expect.isFalse ablated.Fired "no refusal on the page: the coin branch does nothing"
              | other -> failtest $"one answer expected, got {other.Length}"
          } ]

/// Run an Eval command line as `main` would, with its output captured.
let private command (args: string list) =
    match Cli.plan args with
    | Ok work -> Capture.output work
    | Error failure -> failwith failure.Problem

/// A temp run folder holding these outcomes.
let private runFolder (lines: string list) =
    let folder = Capture.tempFolder "rescore-run"
    File.WriteAllLines(Path.Combine(folder, "outcomes.jsonl"), lines @ [ "" ])
    folder

[<Tests>]
let commandTests =
    testSequenced
    <| testList
        "rescore commands"
        [ test "resolver-rescore prints the saved and rescored accuracy and every label that flips" {
              let folder = runFolder [ Json.serialize (saved (opened ()) [ silverware ] None) ]
              let code, out, _ = command [ "resolver-rescore"; folder ]
              Expect.equal code 0 "exit 0"
              Expect.stringContains out ": 1 outcomes" "counted"
              Expect.stringContains out "accuracy 0/1 -> 1/1; rejected ops 0 -> 0" "accuracy"
              Expect.stringContains out "flip r1 create:item" "the flip"
          }

          test "labelled-rescore writes and prints the report, with the outcomes whose score changed" {
              let item: Labelled.Item =
                  { Fixture = "greyhollow-gate"
                    Input = "Pip teleports past the door."
                    Label = "refuse" }

              let outcome: Labelled.Outcome =
                  { Item = item
                    Repeat = 1
                    Actions =
                      [ { Actor = CharacterId "pip"
                          Intent = "Pip teleports"
                          Kind = Impossible "Pip cannot teleport" } ]
                    Rolls = []
                    Correct = false
                    Seconds = 1.0
                    Error = None }

              let folder = runFolder [ Json.serialize outcome ]
              let code, out, _ = command [ "labelled-rescore"; folder ]
              Expect.equal code 0 "exit 0"
              let written = File.ReadAllText(Path.Combine(folder, "rescore-labelled.json"))
              Expect.equal (out.Trim()) (written.Trim()) "printed as written"
              use document = System.Text.Json.JsonDocument.Parse written
              let changed = document.RootElement.GetProperty "Changed"
              Expect.equal (changed.GetArrayLength()) 1 "one outcome changed"
              Expect.isTrue (changed[0].GetProperty("Now").GetBoolean()) "the refusal now scores right"
          } ]
