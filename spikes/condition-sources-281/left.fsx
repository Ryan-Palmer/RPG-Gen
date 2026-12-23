/// Reported counts, no model: failed-check pages with no op before and after the drop, and what else such a page keeps.
///   dotnet fsi spikes/condition-sources-281/left.fsx 20261218 dev
#load "pages.fsx"

open RPGGen.Core
open Pages

let since, part = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let turns = load (fun name -> name >= since && name.Contains part) |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)

let failed (turn: Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Checked(who, _, _, _, false) -> isHero turn who
        | _ -> false)

let failures = turns |> List.filter failed
let left (turn: Turn) = Rulings.dropHeroConditions turn.Before turn.Accepted |> fst
let count test = failures |> List.filter test |> List.length
printfn "%s since %s: %d calm pages, %d with a failed check; no op %d -> %d" part since turns.Length failures.Length (count (_.Accepted >> List.isEmpty)) (count (left >> List.isEmpty))
let atDisadvantage (turn: Turn) = turn.Before.Party |> List.exists (fun who -> let had = turn.Before.Characters[who].Conditions in had.ContainsKey Poisoned || had.ContainsKey Frightened)
printfn "calm pages that begin with a hero Poisoned or Frightened: %d of %d" (turns |> List.filter atDisadvantage).Length turns.Length
