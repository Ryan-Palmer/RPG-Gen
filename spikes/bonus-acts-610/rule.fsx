// #614: what BonusActs.add makes of each line of a beside set when Gemma gives one half alone: the act, or the spell. No model.
// dotnet fsi spikes/bonus-acts-610/rule.fsx <set file>
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let items = FightOrders.load fsi.CommandLineArgs[1]
let world = Fixtures.world "crypt-fight"
let isExtra = function FightOrders.Spell _ | FightOrders.NoBonusSpell _ | FightOrders.OnlySpell _ -> true | _ -> false
let check (item: FightOrders.Item) =
    let labels = item.Labels |> List.map (FightOrders.parse >> function Ok label -> label | Error why -> failwith why)
    let about = labels |> List.find isExtra |> FightOrders.memberOf
    let hero = CharacterId about
    let act kind = { Actor = hero; Intent = item.Input; Kind = kind }
    let target = labels |> List.tryPick (function FightOrders.Target(who, ids) when who = about -> Some(CharacterId(Seq.head ids)) | _ -> None)
    let wanted = labels |> List.tryPick (function FightOrders.Spell(_, cast) -> Some(cast.Split '@') | _ -> None)
    let weapon = Mechanics.weaponInHand world world.Characters[hero]
    let foe = target |> Option.orElse (wanted |> Option.map (fun parts -> CharacterId parts[1]) |> Option.filter (fun id -> not (List.contains id world.Party))) |> Option.defaultValue (CharacterId "bone-archer")
    let isOnly = labels |> List.exists _.IsOnlySpell
    let halves =
        [ if not isOnly then "act", act (if about = "vane" then Cast(SpellId "eldritch-blast", [ foe ]) else Attack(foe, weapon))
          match wanted with Some parts -> "spell", act (Cast(SpellId parts[0], [ CharacterId parts[1] ])) | None -> () ]
    for name, half in halves do
        let made = BonusActs.add world item.Input [ half ]
        let expected = wanted.IsSome && not isOnly
        let spellRight = wanted |> Option.forall (fun parts -> made |> List.exists (fun one -> one.Kind = Cast(SpellId parts[0], [ CharacterId parts[1] ])))
        let ok = made.Length = (if expected then 2 else 1) && (not expected || spellRight)
        let text = made |> List.map (fun one -> $"%A{one.Kind}".Replace("\n", " ")) |> String.concat " + "
        printfn "%s %-5s %s\n        %s" (if ok then "ok  " else "MISS") name item.Input text
items |> List.iter check
