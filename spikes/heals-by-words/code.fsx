// What code itself heals heroes by, page by page.  dotnet fsi code.fsx <runs>
#load "saved.fsx"
open RPGGen.Core
open Saved

let pages = runs fsi.CommandLineArgs[1]
let isStory (saved: Saved) = saved.Key.Contains "/" && not (saved.Run.Contains "hunt")
let isNow (saved: Saved) = System.String.CompareOrdinal(saved.Run, "20261223-190000") >= 0
let healing (spell: SpellId) = Spells.spells |> List.exists (fun known -> known.Key = Id.spell spell && known.Effect.IsHealing)

let causes (saved: Saved) =
    let page = saved.Page
    let ops = accepted page
    page.Events
    |> List.choose (function Healed(who, amount, _) when amount > 0 && List.contains who saved.Before.Party -> Some(who, amount) | _ -> None)
    |> List.map (fun (who, amount) ->
        let act test = page.Actions |> List.exists (fun action -> test action.Kind)
        if ops |> List.exists (function TendWound(_, patient, _, _) -> patient = who | _ -> false) then "paid care"
        elif act _.IsTakeRest then "rest"
        elif act (function Cast(spell, _) -> healing spell | _ -> false) then "healing spell"
        elif page.Events |> List.exists (function ItemDestroyed(_, why) -> why = Rulings.drunkReason | QuantitySet _ -> true | _ -> false) then "potion"
        elif act _.IsUseFeature then "feature"
        elif amount = 1 && page.Rolls |> List.exists (function DeathSave(dying, roll, _) -> dying = who && roll.Kept = 20 | _ -> false) then "a 20 on a death save"
        elif ops |> List.exists (function Heal(patient, _, _) -> patient = who | _ -> false) then "loose Heal"
        else "other")
    |> List.distinct

for name, some in [ "stories, all", List.filter isStory pages; "stories, as the game is now", pages |> List.filter (fun saved -> isStory saved && isNow saved) ] do
    printfn $"\n## {name}: {some.Length} pages"
    for cause, count in some |> List.collect causes |> List.countBy id |> List.sortByDescending snd do printfn $"  {cause}: {count}"
for saved in pages |> List.filter (causes >> List.contains "other") do
    let kinds = saved.Page.Actions |> List.map (fun action -> (sprintf "%A" action.Kind).Split('\n')[0]) |> String.concat "; "
    printfn $"other: {saved.Run} {saved.Key} | {kinds} | {saved.Page.Input}"
let cure = pages |> List.filter (fun saved -> saved.Key.StartsWith "spent-guard-cure" && isNow saved)
let with' cause some = some |> List.filter (causes >> List.contains cause) |> List.length
let spell, loose = with' "healing spell" cure, with' "loose Heal" cure
printfn $"\nHilde casts cure wounds (a slot left), as the game is now: {cure.Length} pages, {spell} by the spell, {loose} by a loose Heal"
let potions = pages |> List.filter (fun saved -> saved.Before.Items.Values |> Seq.exists (fun item -> (Rulings.potionHealing item).IsSome && (match Denials.holderOf saved.Before Set.empty (Id.item item.Id) with Some who -> List.contains who saved.Before.Party | None -> false)))
let drunk = with' "potion" potions
printfn $"pages where a hero holds a healing potion: {potions.Length}, drunk on {drunk}"
let harl = pages |> List.filter (fun saved -> saved.Run = "20261224-235529-426-asks-2" && saved.Key = "ask-12/2 p6")
for saved in harl do printfn "%A\n%A" (accepted saved.Page) saved.Page.Events
