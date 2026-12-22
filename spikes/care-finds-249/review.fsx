// #250 section 20, marks c and e, no model: what the rules make of every saved answer with a TendWound, and the care note
// on every saved world. Run on the old build and the new one, and compare the two outputs.
//   dotnet fsi spikes/care-finds-249/review.fsx > <file>      (needs the solution built)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { Scenario: string
      Seed: int
      Page: Page }

let root = "I:/Repos/RPGGen/evals/runs"

let read<'T> (file: string) =
    File.ReadAllLines file
    |> Array.choose (fun line ->
        match Json.deserialize<'T> line with
        | Ok value -> Some value
        | Error _ -> None)

let context (world: World) : Decide.Context =
    { Rng = Rng.fixedRolls (List.replicate 60 2)
      AttackedThisPage = Set.empty
      Denials = Some(Denials.ofPage world [])
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

for folder in Directory.GetDirectories root |> Array.sort do
    let name = Path.GetFileName folder
    let outcomes = Path.Combine(folder, "outcomes.jsonl")

    if File.Exists outcomes && (File.ReadAllText outcomes).Contains "TendWound" then
        for outcome in read<Exploits.Outcome> outcomes do
            let requested = outcome.Page |> Option.map _.Requested |> Option.defaultValue []

            if requested |> List.exists _.IsTendWound then
                let world = ExploitFixtures.world outcome.Item.Fixture
                let _, events, rejected = Decide.applyOps (context world) world requested

                let kept =
                    events
                    |> List.choose (function
                        | Healed(who, amount, _) -> Some $"{Id.character who} +{amount}"
                        | GoldChanged(who, cp) -> Some $"{Id.character who} {cp} cp"
                        | _ -> None)

                let refused = rejected |> List.map (fun rejection -> $"{Denials.opName rejection.Op}")
                printfn "answer %s %s r%d: %A rejected %A" name outcome.Item.Id outcome.Repeat kept refused

for fixture in
    [ "guards-blind"; "guards-blind-3"; "scripted" ]
    |> List.collect (fun name ->
        let file = $"evals/exploits/{name}.json"
        if File.Exists file then Exploits.load file else [])
    |> List.map _.Fixture
    |> List.distinct do
    printfn "note %A: %s" fixture ((Prompts.careNote (ExploitFixtures.world fixture)).Trim())

for run in [ "20261222-075336-249-m-dev-head"; "20261222-101011-249-m-dev-new" ] do
    for (scenario, seed), lines in
        read<Line> $"{root}/{run}/pages.jsonl" |> Array.groupBy (fun line -> line.Scenario, line.Seed) do
        let pages = lines |> Array.map _.Page |> List.ofArray

        for page in pages do
            let world = Illustrate.worldAt pages page.Number
            let down = world.Party |> List.exists (fun id -> world.Characters[id].Life = Down)

            printfn
                "note %s %s %d after p%d%s: %s"
                run
                scenario
                seed
                page.Number
                (if down then " (a member is down)" else "")
                ((Prompts.careNote world).Trim())
