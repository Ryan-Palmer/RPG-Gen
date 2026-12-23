// #398: the acts heroes tried in saved fights (no model). Usage, after a build:
//   dotnet fsi spikes/clever-acts-398/acts.fsx <runs folder> <from yyyymmdd> <out.tsv>
// One line for each hero's check or contest on a round page. The file holds stories' text: keep it out of the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let folder, from, out =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ folder; from; out ] -> folder, from, out
    | _ -> failwith "runs folder, from, out"

let stories =
    Directory.GetDirectories folder
    |> Array.filter (fun path ->
        let name = Path.GetFileName path
        name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun path ->
        match Images.readSet (Path.Combine(path, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, seed, pages) -> Path.GetFileName path, scenario, seed, pages) |> List.toArray
        | Error _ -> [||])
    |> Array.distinctBy (fun (_, _, _, pages: Page list) -> pages |> List.filter _.Round.IsSome |> List.map _.Narration)

let quiet event =
    match event with
    | Damaged _ | LifeChanged _ | FightBegan _ | XpGained _ | LevelGained _ | RoundBegan _ | ZoneChanged _ | TimeAdvanced _ | SecondsPassed _
    | DeathSaveRolled _ | EdgeEnded _ | RoundTimerSet _ | RoundTimerCleared _ | ConditionAdded(_, (Prone | Unconscious), _) | ConditionRemoved(_, Prone) -> true
    | _ -> false

let rows =
    stories
    |> Array.collect (fun (run, scenario, seed, pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        List.zip (List.take pages.Length worlds) pages
        |> List.filter (fun (_, page) -> page.Round.IsSome)
        |> List.collect (fun (world, page) ->
            let changed = page.Events |> List.exists (quiet >> not)

            page.Actions
            |> List.filter (fun act -> List.contains act.Actor world.Party)
            |> List.choose (fun act ->
                let row kind dc won = Some(String.concat "\t" [ run; scenario; string seed; string page.Number; kind; dc; won; string changed; act.Intent; page.Input.Replace('\n', ' ').Replace('\t', ' ') ])

                match act.Kind with
                | Check(_, kind, difficulty, _, _) ->
                    let won = page.Rolls |> List.tryPick (function Checked(who, _, _, _, ok) when who = act.Actor -> Some(string ok) | _ -> None)
                    row $"%A{kind}" (string difficulty) (won |> Option.defaultValue "none")
                | Contest(kind, _, against) ->
                    let won = page.Rolls |> List.tryPick (function Contested(who, _, _, _, ok) when who = act.Actor -> Some(string ok) | _ -> None)
                    row $"Contest %A{kind}" $"%A{against}" (won |> Option.defaultValue "none")
                | NoRoll _ -> row "Talk" "-" "-"
                | _ -> None))
        |> List.toArray)

let count = stories |> Array.sumBy (fun (_, _, _, pages) -> pages |> List.filter _.Round.IsSome |> List.length)
printfn $"{count} round pages, {rows.Length} acts"
File.WriteAllLines(out, rows)
