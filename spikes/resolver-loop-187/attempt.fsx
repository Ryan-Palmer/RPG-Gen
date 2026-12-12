// #187, offline: the saved looping Resolver answers (tests/RPGGen.Engine.Tests/loops), salvaged (Llm.salvageLoop) and
// put through the app's own Pipeline.attempt on the world of a saved dev run before compass-trouble seed 2 page 9,
// with no dice (the failed turn's rolls were not saved). Prints the ops kept, dropped and rejected, and whether the
// party-move question (#182) would be asked. No model.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/resolver-loop-187/attempt.fsx <dev run folder> <loop json> [<loop json> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let run, loops = List.head args, List.tail args

let pages =
    File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
    |> Array.filter (fun line -> line.Contains "\"Scenario\":\"compass-trouble\",\"Seed\":2")
    |> Array.map (fun line ->
        use document = System.Text.Json.JsonDocument.Parse line
        Json.deserialize<Page> (document.RootElement.GetProperty("Page").GetRawText()) |> Result.defaultWith failwith)
    |> Array.filter (fun page -> page.Number < 9)
    |> Array.toList

let world = Evolve.ofPages pages
let kindOf who = world.Characters.TryFind(CharacterId who) |> Option.map (fun character -> character.Kind)
printfn "pages 0-%d folded; party at %A; bram %A; mira %A" (pages.Length - 1) world.PartyLocation (kindOf "bram") (kindOf "mira")

let context: Decide.Ctx =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty
      Budget = Decide.Budget.Unchecked }

let mechanics: Mechanics.Outcome =
    { World = world
      Rolls = []
      Events = []
      Attacked = Set.empty
      Rested = false }

for loop in loops do
    let salvaged = File.ReadAllText loop |> Llm.salvageLoop |> Option.get
    let answer = Json.deserialize<Resolution> salvaged |> Result.defaultWith failwith
    let attempt = Pipeline.attempt context world mechanics "We try to climb the cliff without the rope." answer
    printfn "\n%s: %d ops after salvage" (Path.GetFileName loop) answer.Ops.Length
    printfn "  kept:     %A" attempt.Resolution.Ops
    printfn "  shape-dropped: %A" attempt.ShapeDropped
    printfn "  rule-dropped:  %A" attempt.RuleDropped
    printfn "  rejected: %A" (attempt.Rejected |> List.map (fun rejected -> rejected.Op, rejected.Errors))
    printfn "  party-move question: %A" (PartyMove.question world answer.Ops)
