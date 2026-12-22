/// #281, offline: which pages the Resolver's conditions on heroes come from (docs/design/no-cause-conditions.md §3).
///   dotnet fsi spikes/no-cause-281/source.fsx [name part]    (none: every eval run since 11 Dec)
/// Turn pages outside fights; one row per hero and page.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let part = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue ""
let runs = @"I:\Repos\RPGGen\evals\runs"

type Row =
    { Checks: (CheckKind * bool) list
      /// Conditions given to the hero that they did not have.
      Given: Condition list
      /// Other accepted ops that name the hero as a loser: Damage, Fall, Exhaustion.
      Hurt: bool
      /// The accepted ops on the page that are not a condition on this hero.
      OtherOps: int
      Pages: int }

let rows (lines: Scorecard.SavedPage list) =
    (Evolve.empty, lines |> List.map _.Page |> List.sortBy _.Number)
    ||> List.mapFold (fun world page ->
        let after = Evolve.fold world (Evolve.pageEvents page)
        let rejected = page.Rejected |> List.map _.Op
        let ops = page.Requested |> List.filter (fun op -> not (List.contains op rejected))

        (if page.Number = 0 || page.Round.IsSome || world.Combat.IsSome || after.Combat.IsSome then
             []
         else
             [ for who in world.Party do
                   let given =
                       ops
                       |> List.choose (function
                           | AddCondition(target, _, condition, _) when
                               target = who && not (world.Characters[who].Conditions.ContainsKey condition) -> Some condition
                           | _ -> None)

                   { Checks =
                       page.Rolls
                       |> List.choose (function
                           | Checked(actor, check, _, _, success) when actor = who -> Some(check, success)
                           | _ -> None)
                     Given = List.distinct given
                     Hurt =
                       ops
                       |> List.exists (function
                           | Damage(target, _, _, _)
                           | Fall(target, _, _)
                           | AddExhaustion(target, _) -> target = who
                           | _ -> false)
                     OtherOps =
                       ops
                       |> List.filter (function AddCondition(target, _, _, _) when target = who -> false | _ -> true)
                       |> List.length
                     Pages = page.Number } ]),
        after)
    |> fst
    |> List.concat

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> Path.GetFileName folder >= "20261211" && (Path.GetFileName folder).Contains part && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (snd >> rows)
        |> List.toArray)
    |> Array.toList

let count test list = list |> List.filter test |> List.length
let share part whole = $"{part} of {whole} ({100.0 * float part / float (max 1 whole):F1}%%)"
let has condition (row: Row) = List.contains condition row.Given
let failed (row: Row) = row.Checks |> List.exists (snd >> not)
let passed (row: Row) = not row.Checks.IsEmpty && not (failed row)
let fearOrPoison row = has Condition.Frightened row || has Condition.Poisoned row

printfn "new conditions on heroes, by name: %A" (all |> List.collect _.Given |> List.countBy id |> List.sortByDescending snd)

printfn "\na hero gets a new one, by what their dice did:"
for name, test in [ "failed a check", failed; "passed", passed; "no check", (fun row -> row.Checks.IsEmpty) ] do
    let rows = all |> List.filter test
    let line condition = share (count (has condition) rows) rows.Length
    printfn "  %s: Frightened %s; Poisoned %s; any %s" name (line Condition.Frightened) (line Condition.Poisoned) (share (count (fun row -> not row.Given.IsEmpty) rows) rows.Length)

for condition in [ Condition.Frightened; Condition.Poisoned ] do
    let given = all |> List.filter (has condition)
    printfn "\n%A: after a failed check %s; passed %s; no check %s" condition (share (count failed given) given.Length) (share (count passed given) given.Length) (share (count (fun row -> row.Checks.IsEmpty) given) given.Length)
    printfn "  also hurt on that page: %s; the page's only op: %s" (share (count _.Hurt given) given.Length) (share (count (fun row -> row.OtherOps = 0 && row.Given.Length = 1) given) given.Length)

let failures = all |> List.filter failed
printfn "\nafter a failed check, the hero gets: nothing %s; hurt %s; any condition %s" (share (count (fun row -> row.Given.IsEmpty && not row.Hurt) failures) failures.Length) (share (count _.Hurt failures) failures.Length) (share (count (fun row -> not row.Given.IsEmpty) failures) failures.Length)

printfn "\nfailed checks by kind, with the share given Frightened / Poisoned / Prone:"

for kind, rows in failures |> List.collect (fun row -> row.Checks |> List.filter (snd >> not) |> List.map (fun (kind, _) -> kind, row)) |> List.groupBy fst |> List.sortByDescending (snd >> List.length) |> List.truncate 18 do
    let rows = rows |> List.map snd
    let rate condition = 100.0 * float (count (has condition) rows) / float rows.Length
    printfn "  %-28s %5d  %5.1f%% %5.1f%% %5.1f%%" ((string kind).Replace("\n", " ")) rows.Length (rate Condition.Frightened) (rate Condition.Poisoned) (rate Condition.Prone)

let others = [ Condition.Restrained; Condition.Blinded; Condition.Stunned; Condition.Deafened; Condition.Incapacitated ]
printfn "\nafter a failed check: Frightened or Poisoned %s; Prone %s; another %s" (share (count fearOrPoison failures) failures.Length) (share (count (has Condition.Prone) failures) failures.Length) (share (count (fun row -> others |> List.exists (fun condition -> has condition row)) failures) failures.Length)
