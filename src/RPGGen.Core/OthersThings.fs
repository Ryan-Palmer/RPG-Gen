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

/// The ware of this person's shop that the words name and no hero holds.
let private unheld (world: World) (input: string) (keeper: CharacterId) =
    match Trade.shopOf world keeper with
    | Error _ -> None
    | Ok(_, shop) ->
        let isHeld name =
            world.Items.Values
            |> Seq.exists (fun item ->
                Cues.namesThing name item
                && (Denials.holderOf world Set.empty (Id.item item.Id)
                    |> Option.exists (fun holder -> List.contains holder world.Party)))

        Trade.stock shop
        |> List.tryPick (fun (name, good) ->
            if Cues.namesThing input good.Item && not (isHeld name) then Some name else None)

/// The ops that nobody told of, each with its reason, the others, and the line that tells the page what is so when the words name a
/// ware that no hero has. `texts`: the acts and the plan of the page, never its prose; `input`: the player's words. A thing is told of by its
/// own name, or loosely ("his weapons") beside its holder's.
let dropUntold (world: World) (input: string) (texts: string list) (ops: Op list) =
    let texts = input :: texts

    let isTold (giver: Character) (item: Item) =
        texts |> List.exists (fun text -> Cues.namesThing text item)
        || (texts |> List.exists (Cues.namesSomeone giver.Name (Id.character giver.Id))
            && LetGo.tells texts item)

    let untold op =
        match handedOver world op with
        | Some(giver, item, taker) when not (isTold giver item) -> Some(op, giver, item, taker)
        | _ -> None

    let left = ops |> List.choose untold

    let refused =
        left
        |> List.map (fun (op, giver, item, taker) ->
            { Op = op
              Errors =
                [ $"nothing on this page says that {giver.Name} gave {item.Name} to {taker.Name}; it stays with {giver.Name}" ] })

    let told =
        left
        |> List.tryPick (fun (_, _, _, taker) -> unheld world input taker.Id)
        |> Option.map (fun ware ->
            $"But no hero has the {ware}: there is none to hand over, and nothing changes hands.")
        |> Option.defaultValue ""

    ops |> List.filter (untold >> Option.isNone), refused, told
