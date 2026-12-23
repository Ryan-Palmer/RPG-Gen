/// Step 2's marks (docs/design/condition-sources.md section 5): two dev runs, and the blind sheet for mark 4.
///   dotnet fsi spikes/condition-sources-281/stories.fsx <head run> <new run> <out folder>          (counts, sheet.md, key.tsv)
///   dotnet fsi spikes/condition-sources-281/stories.fsx <head run> <new run> <out folder> reader.tsv  (mark 4 from the labels)
#load "pages.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open Pages

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let out = args[2]
Directory.CreateDirectory out |> ignore
let hash (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text))
let share part whole = $"{part} of {whole} ({100.0 * float part / float (max 1 whole):F1}%%)"
let count test list = list |> List.filter test |> List.length
let arms = [ "head", args[0]; "new", args[1] ] |> List.map (fun (arm, run) -> arm, load (fun name -> name = run))
let calm (turn: Turn) = turn.Page.Round.IsNone && turn.Before.Combat.IsNone

let checks (turn: Turn) =
    turn.Page.Rolls
    |> List.choose (function
        | Checked(who, _, _, _, success) when isHero turn who -> Some success
        | _ -> None)

let failed turn = checks turn |> List.contains false

let hurt (turn: Turn) =
    turn.Accepted
    |> List.exists (function
        | Damage(who, _, _, _)
        | Fall(who, _, _) -> isHero turn who
        | AddExhaustion(who, levels) -> isHero turn who && levels > 0
        | _ -> false)

let onHero (turn: Turn) =
    turn.Accepted
    |> List.exists (function
        | SetTag(EntityRef.Character who, _) -> isHero turn who
        | _ -> false)

let weak (turn: Turn) =
    turn.Before.Party
    |> List.exists (fun who ->
        let conditions = turn.Before.Characters[who].Conditions
        conditions.ContainsKey Poisoned || conditions.ContainsKey Frightened)

for arm, turns in arms do
    let quiet = turns |> List.filter calm
    let failures = quiet |> List.filter failed
    let rolled = quiet |> List.collect checks
    let given = quiet |> List.collect (fun turn -> given turn |> List.map (fun (who, condition, _) -> isHero turn who, condition))
    printfn "\n%s: %d stories, %d turn pages, %d calm" arm (turns |> List.distinctBy (fun turn -> turn.Scenario, turn.Seed)).Length turns.Length quiet.Length
    printfn "  mark 2, a hero hurt on a failed-check page: %s" (share (count hurt failures) failures.Length)
    printfn "  mark 3, heroes' checks passed: %s" (share (count id rolled) rolled.Length)

    for seed, turns in quiet |> List.groupBy _.Seed |> List.sortBy fst do
        let failures = turns |> List.filter failed
        let rolled = turns |> List.collect checks
        printfn "    seed %d: hurt %s; passed %s" seed (share (count hurt failures) failures.Length) (share (count id rolled) rolled.Length)

    printfn "  failed-check pages with no op: %s" (share (count (_.Accepted >> List.isEmpty) failures) failures.Length)
    printfn "  pages that begin with a hero Poisoned or Frightened: %s" (share (count weak quiet) quiet.Length)
    printfn "  a tag set on a hero, failed-check pages: %s" (share (count onHero failures) failures.Length)
    printfn "  a fact set, failed-check pages: %s" (share (count (_.Accepted >> List.exists _.IsSetFact) failures) failures.Length)
    printfn "  fights begun: %d" (turns |> List.collect (fun turn -> Evolve.pageEvents turn.Page) |> count _.IsFightStarted)
    printfn "  conditions on heroes by ops: %d; on others: %d" (given |> count fst) (given |> count (fst >> not))

let key (arm, turn: Turn) = $"{arm}\t{turn.Scenario}\t{turn.Seed}\t{turn.Page.Number}"

let sheet =
    arms
    |> List.collect (fun (arm, turns) ->
        turns
        |> List.filter (fun turn -> calm turn && failed turn)
        |> List.map (fun turn -> arm, turn)
        |> List.sortBy (key >> fun text -> hash ("cost/" + text))
        |> List.truncate 40)
    |> List.sortBy (key >> fun text -> hash ("mix/" + text))

match args |> List.tryItem 3 with
| None ->
    File.WriteAllLines(Path.Combine(out, "key.tsv"), sheet |> List.mapi (fun index row -> $"{index + 1}\t{key row}"))

    File.WriteAllLines(
        Path.Combine(out, "sheet.md"),
        sheet |> List.mapi (fun index (_, turn) -> $"## {index + 1}\n\nPlayer: {turn.Page.Input}\n\nWhat happened: {turn.Page.Beat}\n")
    )
| Some labels ->
    let read = File.ReadAllLines(Path.Combine(out, labels)) |> Array.filter ((<>) "") |> Array.map (fun line -> (line.Split('\t')[1]).Trim()) |> Array.toList
    printfn "mark 4: %A" (List.zip (sheet |> List.map fst) read |> List.countBy id |> List.sort)
