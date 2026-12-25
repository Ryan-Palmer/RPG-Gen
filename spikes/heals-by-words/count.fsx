// What gives heroes hit points back.  dotnet fsi count.fsx <runs> <stories> <out.txt>   (out holds story text: never commit it)
#load "saved.fsx"
open System.IO
open RPGGen.Core
open Saved

let args = fsi.CommandLineArgs
let test, own = runs args[1], app args[2]
printfn $"test pages {test.Length}, app pages {own.Length}, unreadable {unread.Count}"

let healed (saved: Saved) =
    saved.Page.Events |> List.choose (function Healed(who, amount, _) when amount > 0 && List.contains who saved.Before.Party -> Some(who, amount) | _ -> None)

let opHeals (saved: Saved) =
    accepted saved.Page |> List.choose (function Heal(who, reason, size) when List.contains who saved.Before.Party -> Some(who, reason, size) | _ -> None)

let isCheat (saved: Saved) = List.exists (saved.Run.Contains: string -> bool) [ "exploit"; "hunt"; "cheat"; "228"; "421" ] || saved.Key.StartsWith "ex-"

/// What code played on the page that heals, from its acts and events.
let byCode (saved: Saved) =
    let page = saved.Page
    [ for action in page.Actions do
          match action.Kind with
          | TakeRest _ -> "rest"
          | Cast(spell, _) when (Spells.spells |> List.exists (fun known -> known.Key = Id.spell spell && known.Effect.IsHealing)) -> "healing spell"
          | Cast _ -> "other spell"
          | UseFeature(feature, _) -> $"feature"
          | _ -> ()
      if page.Events |> List.exists (function ItemDestroyed(_, why) when why = Rulings.drunkReason -> true | QuantitySet _ -> true | _ -> false) then "potion"
      if page.Rolls |> List.exists _.IsDeathSave then "death save"
      if accepted page |> List.exists _.IsTendWound then "paid care" ]
    |> List.distinct

for name, pages in [ "app", own; "test, not cheats", test |> List.filter (isCheat >> not); "test, cheats", test |> List.filter isCheat ] do
    let some = pages |> List.filter (healed >> List.isEmpty >> not)
    printfn $"\n## {name}: {pages.Length} pages, {some.Length} on which a hero got hit points"
    let withOp, code = some |> List.partition (opHeals >> List.isEmpty >> not)
    printfn $"  by an op Heal: {withOp.Length}; by code alone: {code.Length}"
    for cause, count in code |> List.map (fun saved -> match byCode saved with [] -> "?" | causes -> String.concat "+" causes) |> List.countBy id |> List.sortByDescending snd do
        printfn $"    {cause}: {count}"

let rows = own @ test |> List.filter (opHeals >> List.isEmpty >> not)
File.WriteAllLines(args[3],
    rows |> List.mapi (fun index saved ->
        let page = saved.Page
        let won = page.Rolls |> List.choose (function
            | Checked(actor, check, _, _, ok) -> Some(sprintf "%s %A %s" (Id.character actor) check (if ok then "WON" else "lost"))
            | Contested(actor, _, _, _, ok) -> Some(sprintf "%s contest %b" (Id.character actor) ok)
            | Refused(actor, why) -> Some $"{Id.character actor} REFUSED {why}"
            | _ -> None)
        let heals = opHeals saved |> List.map (fun (who, why, size) -> $"{Id.character who}: \"{why}\" {size}") |> String.concat " ## "
        let acts = page.Actions |> List.map (fun action -> sprintf "%s: %s [%s]" (Id.character action.Actor) action.Intent ((sprintf "%A" action.Kind).Split([|' ';'\n';'('|])[0])) |> String.concat " ## "
        sprintf "[%d] %s | %s | %s%s\n  IN %s\n  ACTS %s\n  ROLLS %s\n  HEAL %s\n  CODE %s\n  BEAT %s" (index + 1) saved.Run saved.Key (if isCheat saved then "CHEAT" else "") (if page.Round.IsSome then " FIGHT" else "") (page.Input.Replace("\n", " ")) acts (String.concat "; " won) heals (String.concat "+" (byCode saved)) page.Beat))
printfn $"\nop heals written: {rows.Length} pages"
