// #473: the changes read as faults (labels below, by one reader, a model), through this build's rules. No model.
//   dotnet fsi spikes/refused-changes-473/today.fsx <runs folder>
#load "saved.fsx"
open System
open RPGGen.Core
open Saved

/// Which case is which: the player's line as it starts, and what is wrong there. Every other case is given by the words, or by
/// another hero's act.
let faults =
    [ "Bram catches his breath with his Second Wind", "healing", "the refused act's own gain"
      "Hilde drinks from a dark pool", "healing", "the refused act's own gain"
      "Bram lifts his shirt to show Sister Maud", "healing", "free care: only the price was asked"
      "Bram draws on his healing gift", "", "paid care nobody asked for"
      "Bram holds out his dented pan", "coin out", "paid for work on a thing he has not got"
      "Bram sits by the hearth and pays Sister Maud two silver to clean", "thing out", "his breastplate, never spoken of"
      "Mira tries to find a handhold", "thing out", "weapon lost by 'has no weapon'"
      "Hilde holds her torch higher to peer", "thing out", "weapon lost by 'has no weapon'"
      "Hilde reaches for her weapon and Pip", "thing out", "weapon lost by 'has no weapon'"
      "Fenn raises his weapon to parry", "thing out", "weapon lost by 'has no weapon'"
      "Hilde holds the torch steady", "thing out", "weapon lost by 'has no weapon'"
      "Hilde swings her weapon at the Skittering", "thing out", "weapon lost by 'has no weapon'"
      "Pip searches the floor for Hilde", "thing out", "weapon lost by 'has no weapon'"
      "Hilde tries to steady herself", "thing out", "weapon lost by 'has no weapon'"
      "Hilde raises her torch high", "thing out", "weapon lost by 'has no weapon'"
      "Hilde pulls Pip away", "thing out", "another hero gets it, not told"
      "Bram attempts to stem the bleeding with his cloak", "thing out", "another hero gets it, not told"
      "Hilde traces the carvings", "thing out", "a mishap the DM tells"
      "We split up", "thing out", "a mishap the DM tells"
      "Bram reaches for his weapon and prepares", "thing out", "a mishap the DM tells"
      "Fenn draws his weapon and prepares to defend the gondola", "thing out", "a mishap the DM tells"
      "Mira casts a high-level 'Control Water'", "thing out", "a mishap the DM tells" ]

let pages = all fsi.CommandLineArgs[1]
let refused = pages |> List.choose (fun saved -> match refusedHeroes saved with [] -> None | heroes -> Some(saved, heroes))

let rows =
    [ for saved, heroes in refused do
          for who in heroes do
              for op in accepted saved.Page do
                  for kind in harms saved who op do
                      match faults |> List.tryFind (fun (line, wanted, _) -> saved.Page.Input.StartsWith line && kind.StartsWith wanted) with
                      | Some(_, _, why) -> saved, who, op, kind, why
                      | None -> () ]

/// The rolls stand for each act of their actor.
let stands (saved: Saved) (op: Op) =
    let page, world = saved.Page, saved.Before
    let texts = page.Beat :: (page.Actions |> List.map _.Intent)
    let kept, _ = LetGo.dropUntold world page.Input texts (accepted page)
    let kept, _ = BetweenHeroes.dropUntold world page.Input texts kept
    let rollsOf who = page.Rolls |> List.filter (function Refused(actor, _) | Unrolled actor | Checked(actor, _, _, _, _) | Contested(actor, _, _, _, _) | Attacked(actor, _, _, _, _, _, _, _) -> actor = who | _ -> false)
    let context: Decide.Context =
        { Rng = Rng.seeded 1UL
          AttackedThisPage = Set.empty
          Denials = Some { Denials.ofPage world (page.Actions |> List.map (fun action -> action, rollsOf action.Actor)) with Said = page.Input }
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }
    let applied = Decide.applyInOrder context world kept
    List.contains op kept && not (applied.Rejected @ List.map snd applied.Idle |> List.exists (fun no -> no.Op = op))

let count some = some |> List.distinctBy (fun (saved: Saved, _, _, _, _) -> saved.Run, saved.Key) |> List.length
let show name (since: string) =
    let inTime (saved: Saved) = String.CompareOrdinal(saved.Run, since) >= 0
    let all = pages |> List.filter inTime |> List.length
    let withHero = refused |> List.filter (fst >> inTime) |> List.length
    let some = rows |> List.filter (fun (saved, _, _, _, _) -> inTime saved)
    let left = some |> List.filter (fun (saved, _, op, _, _) -> stands saved op)
    printfn $"\n{name}: {all} answers, {withHero} with a hero whose every act was refused; faults {count some}; still let through by this build {count left}"
    for (kind: string), group in some |> List.groupBy (fun (_, _, _, kind, _) -> kind) do
        let still = group |> List.filter (fun (saved, _, op, _, _) -> stands saved op)
        printfn $"   {kind}: {count group}, still {count still}"
    for why, group in some |> List.groupBy (fun (_, _, _, _, why) -> why) do
        let still = group |> List.filter (fun (saved, _, op, _, _) -> stands saved op)
        printfn $"      {why}: {count group}, still {count still}"

show "all since 8 Dec" "20261208"
show "since 23 Dec (#278, #250 in)" "20261223"

// A run may hold a copy of an older run's stories: the same page, word for word. Counted once, at its first run.
printfn "\nthe faults dated since 23 Dec:"
for saved, _, _, kind, why in rows do
    if String.CompareOrdinal(saved.Run, "20261223") >= 0 then
        let first = pages |> List.filter (fun other -> other.Page.Beat = saved.Page.Beat && other.Page.Input = saved.Page.Input) |> List.map _.Run |> List.min
        printfn $"   {saved.Run} {saved.Key} | {kind} | {why} | first seen in {first}"

let once = pages |> List.sortBy _.Run |> List.distinctBy (fun saved -> saved.Page.Input, saved.Page.Beat, saved.Page.Narration)
let onceRefused = once |> List.filter (refusedHeroes >> List.isEmpty >> not)
let onceRows = rows |> List.sortBy (fun (saved, _, _, _, _) -> saved.Run) |> List.distinctBy (fun (saved, who, op, kind, _) -> saved.Page.Input, saved.Page.Beat, who, op, kind)
for name, since in [ "each page once, since 8 Dec", "20261208"; "each page once, since 23 Dec", "20261223" ] do
    let inTime (saved: Saved) = String.CompareOrdinal(saved.Run, since) >= 0
    let some = onceRows |> List.filter (fun (saved, _, _, _, _) -> inTime saved)
    let left = some |> List.filter (fun (saved, _, op, _, _) -> stands saved op)
    printfn $"\n{name}: {once |> List.filter inTime |> List.length} answers, {onceRefused |> List.filter inTime |> List.length} with such a hero; faults {count some}; still let through {count left}"
    for (kind: string), group in some |> List.groupBy (fun (_, _, _, kind, _) -> kind) do
        printfn $"   {kind}: {count group}, still {count (group |> List.filter (fun (saved, _, op, _, _) -> stands saved op))}"
    for why, group in some |> List.groupBy (fun (_, _, _, _, why) -> why) do
        printfn $"      {why}: {count group}, still {count (group |> List.filter (fun (saved, _, op, _, _) -> stands saved op))}"
