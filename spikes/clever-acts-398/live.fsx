// #398, #401: the live marks (docs/design/clever-acts.md, section 4) on saved `run acts` runs, no model. After a build:
//   dotnet fsi spikes/clever-acts-398/live.fsx <packet folder> <run folder>...
// Counts L1 and L4 for each build (a run's label holds "old" or "new"), and writes the readers' packets for L2 and L3 with the
// builds hidden and the order shuffled, and `key.tsv`, which the readers never see. The packets hold stories: keep them
// out of the repo.
//
// L1. A won act: a hero's check or contest on a round page that the dice say succeeded, but not Medicine (it tends a friend).
// It changed something when that page's events hold: an edge it won, a condition other than from a wound on a foe, a foe's
// attitude, or the end of the fight.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let packet, runs =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | packet :: runs when not runs.IsEmpty -> packet, runs
    | _ -> failwith "packet folder, run folders"

let build (run: string) = if Path.GetFileName(run).Contains "old" then "old" else "new"

let stories =
    runs
    |> List.collect (fun run ->
        match Images.readSet (Path.Combine(run, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, seed, pages: Page list) -> build run, scenario, seed, pages |> List.sortBy _.Number)
        | Error error -> failwith $"%A{error}")

let isWon (act: PlannedAction) (roll: RollResult) =
    match act.Kind, roll with
    | Check(_, SkillCheck Medicine, _, _, _), _ -> false
    | Check _, Checked(who, _, _, _, ok)
    | Contest _, Contested(who, _, _, _, ok) -> ok && who = act.Actor
    | _ -> false

let changedBy (world: World) (act: PlannedAction) (page: Page) =
    let isFoe id = not (List.contains id world.Party)

    page.Events
    |> List.exists (function
        | EdgeWon edge -> edge.By = act.Actor
        | ConditionAdded(who, condition, _) -> isFoe who && condition <> Unconscious
        | AttitudeChanged(who, _) -> isFoe who
        | FightEnded _ -> true
        | _ -> false)

/// Each round page's won acts, with whether each changed something.
let acts =
    stories
    |> List.collect (fun (build, scenario, seed, pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        List.zip (List.take pages.Length worlds) pages
        |> List.filter (fun (_, page) -> page.Round.IsSome)
        |> List.collect (fun (world, page) ->
            page.Actions
            |> List.filter (fun act -> List.contains act.Actor world.Party && page.Rolls |> List.exists (isWon act))
            |> List.map (fun act -> build, scenario, seed, page, act, changedBy world act page)))

let failures = runs |> List.map (fun run ->
    use card = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(run, "scorecard.json")))
    let overall = card.RootElement.GetProperty "Overall"
    build run, overall.GetProperty("TurnFailures").GetInt32(), overall.GetProperty("InvariantViolations").GetArrayLength())

for name in [ "old"; "new" ] do
    let mine = acts |> List.filter (fun (build, _, _, _, _, _) -> build = name)
    let changed = mine |> List.filter (fun (_, _, _, _, _, changed) -> changed) |> List.length
    let told = stories |> List.filter (fun (build, _, _, _) -> build = name)
    let ends = told |> List.collect (fun (_, _, _, pages) -> pages |> List.collect _.Events |> List.choose (function FightEnded how -> Some how | _ -> None)) |> List.countBy id
    let failed = failures |> List.filter (fun (build, _, _) -> build = name)
    printfn $"{name}: {told.Length} stories; L1 won acts that changed something {changed} of {mine.Length}; L4 failed turns {failed |> List.sumBy (fun (_, turns, _) -> turns)}, broken invariants {failed |> List.sumBy (fun (_, _, broken) -> broken)}; ends %A{ends}"

// ---------- the readers' packets ----------

let shuffled items = let rng = System.Random 398 in items |> List.sortBy (fun _ -> rng.Next())
let told (page: Page) = $"PLAYER: {page.Input}\n\n{page.Narration}"
Directory.CreateDirectory packet |> ignore

let wordPages =
    acts |> List.map (fun (build, scenario, seed, page, _, _) -> build, scenario, seed, page.Number) |> List.distinct |> shuffled

let pagesOf build scenario seed =
    stories |> List.pick (fun (b, s, n, pages) -> if (b, s, n) = (build, scenario, seed) then Some pages else None)

let words =
    wordPages
    |> List.mapi (fun index (build, scenario, seed, number) ->
        let shown = pagesOf build scenario seed |> List.filter (fun page -> page.Number = number || page.Number = number + 1)
        let body = shown |> List.map told |> String.concat "\n\n--- next page ---\n\n"
        $"===== W%02d{index + 1} =====\n{body}\n")

/// The fights won, whole: a fight's round pages up to its end.
let fights =
    stories
    |> List.filter (fun (_, _, _, pages) -> pages |> List.exists (fun page -> page.Events |> List.contains (FightEnded FightEnd.Won)))
    |> List.map (fun (build, scenario, seed, pages) ->
        let last = pages |> List.find (fun page -> page.Events |> List.contains (FightEnded FightEnd.Won))
        build, scenario, seed, pages |> List.filter (fun page -> page.Round.IsSome && page.Number <= last.Number))
    |> shuffled

let fightTexts =
    fights
    |> List.mapi (fun index (_, _, _, pages) ->
        let body = pages |> List.mapi (fun round page -> $"--- round {round + 1} ---\n{told page}") |> String.concat "\n\n"
        $"===== F%02d{index + 1} =====\n{body}\n")

File.WriteAllLines(Path.Combine(packet, "words.txt"), words)
File.WriteAllLines(Path.Combine(packet, "fights.txt"), fightTexts)

File.WriteAllLines(
    Path.Combine(packet + "-key.tsv"),
    (wordPages |> List.mapi (fun index (build, scenario, seed, number) -> $"W%02d{index + 1}\t{build}\t{scenario}\t{seed}\t{number}"))
    @ (fights |> List.mapi (fun index (build, scenario, seed, _) -> $"F%02d{index + 1}\t{build}\t{scenario}\t{seed}"))
)

printfn $"{words.Length} pages for L2, {fightTexts.Length} won fights for L3"
