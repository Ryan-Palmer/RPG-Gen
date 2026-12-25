// Saved pages with an accepted Heal while a hero holds a healing potion, or whose words name a potion: what became of it.
#load "saved.fsx"
open RPGGen.Core
open Saved
let root = @"I:\Repos\RPGGen\evals\runs"
let held (world: World) = world.Items.Values |> Seq.filter (fun item -> (match item.Holder with HeldBy who -> List.contains who world.Party | _ -> false) && not (item.Tags.Contains "destroyed") && (Heals.potionHealing item).IsSome) |> Seq.toList
let all = runs root
printfn $"{all.Length} pages"
let says (text: string) = text.ToLowerInvariant().Contains "potion"
let mutable n = 0
for saved in all do
    for op in accepted saved.Page do
        match op with
        | Heal(who, reason, size) ->
            let after = Evolve.fold saved.Before (Evolve.pageEvents saved.Page)
            let potions = held saved.Before
            if not potions.IsEmpty || not (held after).IsEmpty || says reason || says saved.Page.Input then
                n <- n + 1
                let used = saved.Page.Events |> List.choose (function ItemDestroyed(i, r) -> Some $"destroyed {Id.item i} ({r})" | QuantitySet(i, q) -> Some $"{Id.item i} -> {q}" | _ -> None)
                printfn "%s | %s | %s party %b | held %A after %A | reason %b input %b | used %A" saved.Run saved.Key (Id.character who) (List.contains who saved.Before.Party) (potions |> List.map (fun i -> Id.item i.Id, i.Quantity)) ((held after) |> List.map (fun i -> Id.item i.Id, i.Quantity)) (says reason) (says saved.Page.Input) used
                printfn "    R: %s | IN: %s" reason (saved.Page.Input.Substring(0, min 230 saved.Page.Input.Length))
        | _ -> ()
printfn $"{n}"
