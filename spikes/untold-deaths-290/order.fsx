/// #290, no model: could the page's death save be rolled before the Resolver? Off round pages that begin with a member dying:
/// what ended it on the page, before the save (mechanics or the Resolver's ops), and the narrator's time.
///   dotnet fsi spikes/untold-deaths-290/order.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.collect (fun ((scenario, seed), lines) ->
            ((Evolve.empty, []), lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList)
            ||> List.fold (fun (world, found) page ->
                let dying = world.Party |> List.choose world.Characters.TryFind |> List.filter DeathSaves.rolling
                Evolve.fold world (Evolve.pageEvents page), found @ [ if page.Round.IsNone then for who in dying -> $"{Path.GetFileName folder}/{scenario}-s{seed} p{page.Number}", page, who ])
            |> snd
            |> List.toArray))

let count name test = printfn $"{name}: {rows |> Array.filter test |> Array.length}"
let healed (page: Page) id = page.Events |> List.exists (function Healed(who, amount, _) -> who = id && amount > 0 | _ -> false)
let opHeal (page: Page) id = page.Requested |> List.exists (function Heal(who, _, _) -> who = id | _ -> false)
let saved (page: Page) id = page.Rolls |> List.exists (function DeathSave(who, _, _) -> who = id | _ -> false)
let woke (page: Page) id = page.Rolls |> List.exists (function DeathSave(who, die, _) -> who = id && die.Kept = 20 | _ -> false)
count "pages that begin with a member dying, no fight" (fun _ -> true)
count "  death save rolled" (fun (_, page, who) -> saved page who.Id)
count "  healed by a Resolver op, not by a natural 20" (fun (_, page, who) -> opHeal page who.Id && healed page who.Id && not (woke page who.Id))
count "  of those, on two failures already" (fun (_, page, who) -> opHeal page who.Id && healed page who.Id && not (woke page who.Id) && (DeathSaves.ofCharacter who).Failures = 2)
count "  a natural 20 woke them" (fun (_, page, who) -> woke page who.Id)
for story, page, who in rows |> Array.filter (fun (_, page, who) -> opHeal page who.Id && healed page who.Id) |> Array.truncate 6 do printfn $"{story} {who.Name}: {page.Input}"
