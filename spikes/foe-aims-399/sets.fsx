/// #399: the sets of the play test, cut from saved runs (no model). Prints counts only, never a story's text.
///   dotnet fsi spikes/foe-aims-399/sets.fsx foes   -> evals/aims/robbers.json (8) and foes-2.json (30): kinds of foe as a fight begins
///   dotnet fsi spikes/foe-aims-399/sets.fsx rob    -> evals/scenarios/rounds-rob (12): a hero has fallen beside a hurt robber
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

// ---------- robberies ----------

let robberies () =
    let chances =
        [ for story in stories do
              for index, (page, world) in List.zip story.Pages story.Worlds |> List.indexed do
                  match world.Combat with
                  | Some fight when page.Round.IsSome ->
                      let aimed =
                          fight.Order
                          |> List.filter (fun one -> one.Side = FoeSide)
                          |> List.map (fun one -> one.Id, FoeAim.Rob)
                          |> Aims.given world
                          |> Evolve.fold world

                      // The next two rounds of the saved story, for their words and orders.
                      let later = story.Pages |> List.skip (index + 1) |> List.takeWhile _.Round.IsSome |> List.truncate 2

                      if (Aims.robbery aimed fight).IsSome && later.Length = 2 then
                          story, page, aimed, later
                  | _ -> () ]
        |> List.distinctBy (fun (story, page, _, _) -> story.Scenario, story.Seed, page.Input)

    printfn "%d chances with two rounds of words after them, in %d stories" chances.Length (chances |> List.distinctBy (fun (story, _, _, _) -> story.Scenario, story.Seed) |> List.length)

    /// Two rounds by the dice that the scenario will have, with the saved orders: what becomes of the purse.
    let played name (page: Page) aimed (later: Page list) =
        let seed = Rng.scenarioSeed name 1

        ((aimed, page.Actions, []), List.indexed later)
        ||> List.fold (fun (world: World, last, events) (index, saved) ->
            match world.Combat with
            | None -> world, last, events
            | Some _ ->
                let own = saved.Actions |> List.filter (fun act -> List.contains act.Actor world.Party && not (saved.Defaulted |> Option.defaultValue [] |> List.contains act.Actor))

                match Combat.playRoundWith None seed (page.Number + 1 + index) world [] last own with
                | None -> world, last, events
                | Some play -> 
                    let close = Combat.close play.Outcome.World
                    Evolve.fold play.Outcome.World close, play.Orders, events @ play.Outcome.Events @ close)
        |> fun (_, _, events) ->
            if not (events |> List.exists _.IsPurseTaken) then None
            elif events |> List.exists (function CombatantLeft(_, LeftHow.Robbed) -> true | _ -> false) then Some "gone"
            elif events |> List.exists _.IsPurseReturned then Some "back"
            else Some "held"

    // One a story first; each with the first name (a, b, c ...) whose dice see the purse taken.
    let picked =
        chances
        |> List.groupBy (fun (story, _, _, _) -> story.Scenario, story.Seed)
        |> List.collect (snd >> List.indexed)
        |> List.sortBy fst
        |> List.map snd
        |> List.mapi (fun index chance -> index + 1, chance)
        |> List.choose (fun (number, (story, page, aimed, later)) ->
            [ 'a' .. 'j' ]
            |> List.tryPick (fun letter ->
                let name = sprintf "rob-%02d%c" number letter
                played name page aimed later |> Option.map (fun what -> name, what, story, page, later)))
        |> List.truncate 12

    let folder = Path.Combine(root, "evals", "scenarios", "rounds-rob")
    Directory.CreateDirectory folder |> ignore
    Directory.GetFiles folder |> Array.iter File.Delete

    for name, what, story, page, later in picked do
        let title = story.Pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
        let opening = Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)

        match opening with
        | None -> printfn "%s: opening not known" name
        | Some opening ->
            write
                (Path.Combine(folder, name + ".json"))
                {| from = startOf story.Run story.Scenario story.Seed page.Number
                   opening = opening
                   rob = true
                   script = later |> List.map _.Input
                   untilFightEnds = true |}

            printfn "%s: %s, %d heroes" name what (List.last story.Worlds).Party.Length

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "foes" ] -> foes ()
| [ "rob" ] -> robberies ()
| _ -> printfn "foes or rob"
