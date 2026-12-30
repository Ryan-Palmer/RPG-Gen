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

/// The hero's potion that a `Heal` for `patient` was poured from, by the `Heal`'s own reason ("Mira gives a healing
/// potion"). Never by the player's words, which may leave the potion in the pack. None when the reason names a healing
/// spell, or somebody else here, whose own potion it is. `before`: the world before the answer.
let pouredFrom (before: World) (world: World) (patient: CharacterId) (reason: string) =
    let place = world.Characters.TryFind patient |> Option.map _.Location

    let isAnothers =
        world.Characters.Values
        |> Seq.exists (fun person ->
            person.Id <> patient
            && not (List.contains person.Id world.Party)
            && Some person.Location = place
            && Cues.namesSomeone person.Name (Id.character person.Id) reason)

    // No hero's potion here is a stronger one than Greater (`healing`).
    let isStronger = strongerWord.IsMatch reason

    if not (potionWord.IsMatch reason) || isStronger || Spellcasting.namesHealing reason || isAnothers then
        None
    else
        let wantsGreater = reason.ToLowerInvariant().Contains "greater"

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
            (size = Greater) <> wantsGreater,
            not (changedHands item),
            not (isNamed who),
            who <> patient,
            Id.item item.Id)
        |> List.tryHead
        |> Option.map (fun (_, item, size) -> item, size)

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
