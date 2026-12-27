/// #399: the sets of the play test, cut from saved runs (no model). Prints counts only, never a story's text.
///   dotnet fsi spikes/foe-aims-399/sets.fsx foes   -> evals/aims/robbers.json (8) and foes-2.json (30): kinds of foe as a fight begins
#load "items.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

/// Runs before this one only, so that the script gives the same sets again.
let until = "20261225-160000"

/// Where the pair's fights were cut: no set here uses them again.
let pair =
    [ "rounds-aims"; "rounds-4" ]
    |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", set)))
    |> List.choose _.From
    |> List.map (fun from -> from.Scenario, from.Seed)
    |> Set.ofList

let itemOf run scenario seed page kind : Items.Item =
    { Run = run
      Scenario = scenario
      Seed = seed
      Page = page
      Kind = kind }

let startOf run scenario seed page : Runner.SavedStart =
    { Run = run
      Scenario = scenario
      Seed = seed
      Page = page }

type Story = { Run: string; Scenario: string; Seed: int; Pages: Page list; Worlds: World list }

let stories =
    Directory.GetDirectories runs
    |> Array.toList
    |> List.map (Path.GetFileName >> string)
    |> List.filter (fun run -> String.CompareOrdinal(run, until) < 0 && File.Exists(Path.Combine(runs, run, "pages.jsonl")))
    |> List.sortDescending
    |> List.collect (fun run ->
        match (try Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with _ -> Error "unreadable") with
        | Error _ -> []
        | Ok stories ->
            stories
            |> List.filter (fun (scenario, seed, pages) -> not (pair.Contains(scenario, seed)) && not pages.IsEmpty && pages.Head.Number = 0)
            |> List.map (fun (scenario, seed, pages) ->
                { Run = run
                  Scenario = scenario
                  Seed = seed
                  Pages = pages
                  Worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail }))

let write (path: string) (value: 'value) =
    Directory.CreateDirectory(Path.GetDirectoryName path |> string) |> ignore
    File.WriteAllText(path, JsonSerializer.Serialize(value, JsonSerializerOptions(Json.options, WriteIndented = true)) + "\n")

// ---------- foes ----------

/// The second sets. The first ones (tune.json, foes.json) were drawn by this script as it was at 7344e197d.
/// One kind of foe from each start of a fight, no start and no name used before, in an order nobody picked (a hash). A foe
/// from before #406 gets the block that play would give it today when it is asked about (`AimsCommand.asToday`).
let foes () =
    let first = Items.load "tune" @ Items.load "foes"
    let starts = first |> List.map (fun item -> let _, foes, pages = Items.start item in (List.last pages).Narration, foes |> List.map _.Name)
    let usedStarts, usedNames = starts |> List.map fst |> Set.ofList, starts |> List.collect snd |> Set.ofList

    let hash (text: string) =
        Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("399-2 " + text)) |> Convert.ToHexString

    let found =
        [ for story in stories do
              for (page, world), next in List.pairwise (List.zip story.Pages story.Worlds) |> List.map (fun (one, (next, _)) -> one, next) do
                  if next.Round = Some 1 && not (usedStarts.Contains page.Narration) then
                      let fight = world.Combat |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))

                      let kinds =
                          fight
                          |> Option.map _.Order
                          |> Option.defaultValue []
                          |> List.filter (fun one -> one.Side = FoeSide)
                          |> List.choose (fun one -> world.Characters.TryFind one.Id)
                          |> List.groupBy _.StatBlock
                          |> List.filter (fun (_, own) -> own |> List.forall (fun foe -> not (usedNames.Contains foe.Name)))

                      for block, own in kinds do
                          let item = itemOf story.Run story.Scenario story.Seed page.Number (Option.defaultValue "none" block)
                          page.Narration, own |> List.map _.Name, (Aims.mayWant own.Head).Length > 1, item ]
        |> List.sortBy (fun (start, names, _, _) -> hash (start + String.concat "," names))

    /// Each in turn, unless its start or one of its names is in already.
    let picked most (pool: (string * string list * bool * Items.Item) list) kept =
        pool
        |> List.fold
            (fun kept (start, names, robs, item) ->
                let isKnown = kept |> List.exists (fun (other, others, _, _) -> other = start || others |> List.exists (fun name -> List.contains name names))
                if isKnown || not (most robs kept) then kept else kept @ [ start, names, robs, item ])
            kept

    let robbers = picked (fun robs kept -> robs && kept.Length < 8) found []

    let blind =
        picked
            (fun robs kept ->
                // As in play: 138 of 361 starts since 24 Dec have a robber (`fresh.fsx`).
                let own = kept |> List.skip robbers.Length |> List.filter (fun (_, _, other, _) -> other = robs)
                own.Length < (if robs then 12 else 18))
            found
            robbers
        |> List.skip robbers.Length

    let items = List.map (fun (_, _, _, item) -> item)
    printfn "%d kinds at %d starts" found.Length (found |> List.distinctBy (fun (start, _, _, _) -> start) |> List.length)
    printfn "robbers %d; foes-2 %d, robbers %d, kinds %A" robbers.Length blind.Length (blind |> List.filter (fun (_, _, robs, _) -> robs) |> List.length) (items blind |> List.countBy _.Kind)
    write (Path.Combine(root, "evals", "aims", "robbers.json")) (items robbers)
    write (Path.Combine(root, "evals", "aims", "foes-2.json")) (items blind)

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "foes" ] -> foes ()
| _ -> printfn "say foes"
