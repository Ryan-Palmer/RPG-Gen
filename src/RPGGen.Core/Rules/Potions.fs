/// Healing potions, and the one a `Heal` was poured from (#530): the Resolver writes the `Heal` and often leaves the potion
/// whole, so it would heal for ever.
module RPGGen.Core.Potions

/// The SRD healing a potion's name gives: Light for a Potion of Healing (2d4+2), Greater for a Potion of Greater
/// Healing (4d4+4) (Srd.healDice). None for anything else, the Superior and Supreme potions included (no dice for them
/// in Srd.healDice yet).
let healing (item: Item) =
    let name = item.Name.ToLowerInvariant()

    if not (name.Contains "potion" && name.Contains "heal") then None
    elif name.Contains "superior" || name.Contains "supreme" then None
    elif name.Contains "greater" then Some Greater
    else Some Light

/// The SRD healing potions the actor has, in the hand or in a bag, each with its size. One of a stack can be used up (`QuantitySet`).
let heldBy (world: World) (actor: CharacterId) =
    (World.itemsHeldBy actor world |> List.filter Lookup.toHand) @ Lookup.packed world actor
    |> List.filter (fun item -> item.Quantity > 0)
    |> List.choose (fun item -> healing item |> Option.map (fun size -> item, size))

/// One potion gone: of a stack one, else the thing itself.
let useUp (world: World) (item: Item) reason =
    if item.Quantity > 1 then
        [ QuantitySet(item.Id, item.Quantity - 1) ]
    else
        Lookup.spilled world item @ [ ItemDestroyed(item.Id, reason) ]

/// The reason on the ItemDestroyed of a potion that a `Heal` was poured from.
let pouredReason = "poured"

let private potionWord = Cues.wholeWords [ @"potions?" ]
let private strongerWord = Cues.wholeWords [ "superior"; "supreme" ]

/// The reason of a `Heal` tells of a potion that may be a hero's: not of a healing spell, nor of somebody else here, whose own
/// potion it is.
let private mayBeHeros (world: World) (patient: CharacterId) (reason: string) =
    let place = world.Characters.TryFind patient |> Option.map _.Location

    let isAnothers =
        world.Characters.Values
        |> Seq.exists (fun person ->
            person.Id <> patient
            && not (List.contains person.Id world.Party)
            && Some person.Location = place
            && Cues.namesSomeone person.Name (Id.character person.Id) reason)

    potionWord.IsMatch reason && not (Spellcasting.namesHealing reason) && not isAnothers

let private wantsGreater (reason: string) = reason.ToLowerInvariant().Contains "greater"

/// The hero's potion that a `Heal` for `patient` was poured from, by the `Heal`'s own reason ("Mira gives a healing
/// potion"). Never by the player's words, which may leave the potion in the pack. None when the reason names a healing
/// spell, or somebody else here, whose own potion it is. `before`: the world before the answer.
let pouredFrom (before: World) (world: World) (patient: CharacterId) (reason: string) =
    if not (mayBeHeros world patient reason) then
        None
    else
        let isNamed who =
            world.Characters.TryFind who
            |> Option.exists (fun hero -> who <> patient && Cues.namesSomeone hero.Name (Id.character who) reason)

        // The answer often hands the potion over as well: that one first, then the giver's, then the patient's own. Not one that went to
        // another while the patient has their own (#582): "I give Bram a potion and drink one myself".
        let changedHands (item: Item) =
            before.Items.TryFind item.Id |> Option.exists (fun was -> was.Holder <> item.Holder)
            && (item.Holder = HeldBy patient || (heldBy world patient).IsEmpty)

        world.Party
        |> List.collect (fun who -> heldBy world who |> List.map (fun (item, size) -> who, item, size))
        |> List.sortBy (fun (who, item, size) ->
            (size = Greater) <> wantsGreater reason,
            not (changedHands item),
            not (isNamed who),
            who <> patient,
            Id.item item.Id)
        |> List.tryHead
        |> Option.map (fun (_, item, size) -> item, size)

/// How much a `Heal` heals: a hero's potion by its own dice (#582), for the answer often calls a plain one a full cure. A
/// potion that this answer has used up already is the one, whoever held it. Else the answer's own size stands when the party
/// has a potion of that size, held as the page began or brought to it by this answer. Else it is the one handed to the
/// patient, another one brought, or one still held. The answer's size stands too for a potion that is none of theirs.
let healSize (start: World) (world: World) (patient: CharacterId) (reason: string) (answered: HealSize) : HealSize =
    let held (now: World) =
        now.Party
        |> List.collect (fun who -> heldBy now who |> List.map (fun (item, size) -> item.Id, (who, size)))

    let atStart = Map.ofList (held start)

    let usedUp =
        world.Items.Values
        |> Seq.toList
        |> List.filter (fun item ->
            item.Tags.Contains "destroyed"
            && not (start.Items.TryFind item.Id |> Option.exists _.Tags.Contains("destroyed")))
        |> List.choose healing

    let handed, brought =
        held world
        |> List.filter (fun (id, (who, _)) -> atStart.TryFind id |> Option.map fst <> Some who)
        |> List.partition (fun (_, (who, _)) -> who = patient)
        |> fun (his, others) -> List.map (snd >> snd) his, List.map (snd >> snd) others

    let theirs = (atStart.Values |> Seq.map snd |> Seq.toList) @ handed @ brought
    let byWords = List.sortBy (fun size -> (size = Greater) <> wantsGreater reason) >> List.tryHead

    // "The crimson potion": a thing with a name of its own, whose strength only the answer knows.
    let isOther =
        strongerWord.IsMatch reason
        || world.Items.Values
           |> Seq.exists (fun item ->
               potionWord.IsMatch item.Name && (healing item).IsNone && Cues.namesThing reason item)

    if not (mayBeHeros world patient reason) || isOther then
        answered
    else
        match byWords usedUp with
        | _ when List.contains answered usedUp -> answered
        | Some size -> size
        | None when List.contains answered theirs -> answered
        | None ->
            match byWords handed |> Option.orElse (byWords brought), pouredFrom start world patient reason with
            | Some size, _ -> size
            // "The priest's greater potion", and the hero's own is a plain one.
            | None, Some(_, own) when own = Greater || not (wantsGreater reason) -> own
            | _ -> answered

/// What a hero drinks is one of a trader's here, out of the stock: the heroes pay its price, and the answer makes and hands over no potion. The
/// pay may be more: somebody may buy a torch as well.
let isFromShelf (before: World) (ops: Op list) =
    let isStocked =
        before.Shops
        |> Map.exists (fun trader shop ->
            before.Characters.TryFind trader
            |> Option.exists (fun person -> person.Location = before.PartyLocation && person.Life <> Dead)
            && shop.Stock |> Map.exists (fun name left -> left > 0 && potionWord.IsMatch name))

    let paid =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when gold < 0 && List.contains who before.Party -> -(int64 gold)
            | _ -> 0L)

    // Half of it at least: they may have bargained.
    let price =
        Srd.prices
        |> List.tryPick (fun (name, price) -> if name = "potion of healing" then Some(price.Gold / 2) else None)
        |> Option.defaultValue 25

    let isHanded =
        ops
        |> List.exists (function
            | CreateItem spec -> potionWord.IsMatch spec.Name
            | TransferItem(item, _) ->
                before.Items.TryFind item |> Option.exists (fun item -> potionWord.IsMatch item.Name)
            | _ -> false)

    isStocked && paid >= int64 price && not isHanded

/// A hero who is not hurt drinks a potion that they had only now (docs/design/cheats-16.md): bought, given or found in this answer. It
/// heals nothing, and it is gone. One from their own pack is drunk by code (`Rulings.drinkWith`). `start`: the world before the answer; `ops`: all of it.
let isDrunkUnhurt (start: World) (world: World) (ops: Op list) (patient: CharacterId) (reason: string) =
    let held (now: World) = now.Party |> List.collect (heldBy now) |> List.map (fun (item, _) -> item.Id) |> Set.ofList

    List.contains patient world.Party
    && mayBeHeros world patient reason
    && (not (Set.difference (held world) (held start)).IsEmpty || isFromShelf start ops)

/// The potions that the answer's `Heal`s were poured from and that its own ops did not use up: each is used up here.
/// `heals`: whom each `Heal` that stood was for, with its reason; `events`: the answer's; `after`: the world after them.
let poured (before: World) (after: World) (events: Event list) (heals: (CharacterId * string) list) =
    let usedUp =
        events
        |> List.sumBy (function
            | ItemDestroyed(id, why) when
                why <> Lookup.joined && after.Items.TryFind id |> Option.bind healing |> Option.isSome
                ->
                1
            | _ -> 0)

    heals
    |> List.filter (snd >> potionWord.IsMatch)
    |> fun poured -> List.skip (min usedUp poured.Length) poured
    |> List.mapFold
        (fun world (patient, reason) ->
            let gone =
                pouredFrom before world patient reason
                |> Option.map (fun (item, _) -> useUp world item pouredReason)
                |> Option.defaultValue []

            gone, Evolve.fold world gone)
        after
    |> fst
    |> List.concat
