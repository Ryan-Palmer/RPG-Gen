/// A thing goes from one person who is no hero to another only when the page's plan says so (#618, docs/design/care-again.md). Told of a
/// thing that nobody has ("Hilde puts Osric's longsword back on the cart"), the Resolver moves the one it can find: the sword of a
/// robber who gave up. What people give a hero or lay down is not looked at: a page seldom names those things.
module RPGGen.Core.OthersThings

/// The one who holds the thing and is no hero, the thing, and the other it goes to, who is none either.
let private handedOver (world: World) (op: Op) =
    let other who = if List.contains who world.Party then None else world.Characters.TryFind who

    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, other (CharacterId target) with
        | Some({ Holder = HeldBy holder } as item), Some taker when holder <> taker.Id ->
            other holder |> Option.map (fun giver -> giver, item, taker)
        | _ -> None
    | _ -> None

/// The ware of this person's shop that the words name and no hero holds, by that name or as a weapon or armour of that kind.
let private unheld (world: World) (input: string) (keeper: CharacterId) =
    match Trade.shopOf world keeper with
    | Error _ -> None
    | Ok(_, shop) ->
        let isHeld name (ware: Item) =
            world.Items.Values
            |> Seq.exists (fun item ->
                (Cues.namesThing name item
                 || Cues.namesThing item.Name ware
                 || ((ware.Kind.IsWeapon || ware.Kind.IsArmor) && item.Kind = ware.Kind))
                && (Denials.holderOf world Set.empty (Id.item item.Id)
                    |> Option.exists (fun holder -> List.contains holder world.Party)))

        Trade.stock shop
        |> List.tryPick (fun (name, good) ->
            if Cues.namesThing input good.Item && not (isHeld name good.Item) then Some name else None)

/// Part of something larger in this answer, which goes or stays whole: the giver is paid or gets another thing for it, or the thing passes
/// through other hands too (a hero takes it and hands it on).
let private isDealt (ops: Op list) (giver: Character) (item: Item) (taker: Character) =
    ops
    |> List.exists (function
        | ChangeGold(who, gold) -> who = giver.Id && gold > 0
        | TransferItem(id, Destination target) ->
            CharacterId target = giver.Id || (id = item.Id && CharacterId target <> taker.Id)
        | _ -> false)

/// The ops that nobody told of, each with its reason, the others, and the line that tells the page what is so when the words name a
/// ware that no hero has. `plan`: the acts and the plan of the page, never its prose; `input`: the player's words. A thing is told of by its
/// own name, or loosely ("the robbers' weapons"): the player's loose words are enough, the plan's need its holder's name or death. Words
/// that may mean the thing without a name ("hand it back") leave everything as it is.
let dropUntold (world: World) (input: string) (plan: string list) (ops: Op list) =
    let isTold (giver: Character) (item: Item) =
        input :: plan |> List.exists (fun text -> Cues.namesThing text item)
        || LetGo.tells [ input ] item
        || ((giver.Life = Dead
             || input :: plan |> List.exists (Cues.namesSomeone giver.Name (Id.character giver.Id)))
            && LetGo.tells plan item)

    let untold op =
        match handedOver world op with
        | Some(giver, item, taker) when
            not (BetweenHeroes.mayMeanIt input) && not (isTold giver item) && not (isDealt ops giver item taker)
            ->
            Some(op, giver, item, taker)
        | _ -> None

    let left = ops |> List.choose untold

    let refused =
        left
        |> List.map (fun (op, giver, item, taker) ->
            { Op = op
              Errors =
                [ $"nothing on this page says that {giver.Name} gave {item.Name} to {taker.Name}; it stays with {giver.Name}" ] })

    // A hero who gets something in this answer may have bought the ware by it.
    let isGiven =
        ops
        |> List.exists (function
            | TransferItem(_, Destination target)
            | CreateItem { Destination = Destination target } -> List.contains (CharacterId target) world.Party
            | _ -> false)

    let told =
        if isGiven then
            ""
        else
            left
            |> List.tryPick (fun (_, _, _, taker) -> unheld world input taker.Id)
            |> Option.map (fun ware -> $"But no hero has the {ware}, so none is handed over.")
            |> Option.defaultValue ""

    ops |> List.filter (untold >> Option.isNone), refused, told
