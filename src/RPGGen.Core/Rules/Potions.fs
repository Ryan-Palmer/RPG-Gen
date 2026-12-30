/// Healing potions, and the one a `Heal` was poured from (#530): the Resolver writes the `Heal` and often leaves the potion
/// whole, so it would heal for ever.
module RPGGen.Core.Potions

open System.Text.RegularExpressions

/// What the words of an act call a potion.
let words = [ @"potions?"; @"vials?"; @"flasks?"; @"draughts?"; @"elixirs?"; @"tonics?" ]

/// The SRD healing a potion's name gives: Light for a Potion of Healing (2d4+2), Greater for a Potion of Greater
/// Healing (4d4+4) (Srd.healDice). None for anything else, the Superior and Supreme potions included (no dice for them
/// in Srd.healDice yet).
let healing (item: Item) =
    let name = item.Name.ToLowerInvariant()

    if not (name.Contains "potion" && name.Contains "heal") then None
    elif name.Contains "superior" || name.Contains "supreme" then None
    elif name.Contains "greater" then Some Greater
    else Some Light

/// The SRD healing potions the actor holds, each with its size. One of a stack can be used up (`QuantitySet`).
let heldBy (world: World) (actor: CharacterId) =
    world.Items.Values
    |> Seq.filter (fun item -> item.Holder = HeldBy actor && not (item.Tags.Contains "destroyed") && item.Quantity > 0)
    |> Seq.choose (fun item -> healing item |> Option.map (fun size -> item, size))
    |> Seq.toList

/// One potion gone: of a stack one, else the thing itself.
let useUp (world: World) (item: Item) reason =
    if item.Quantity > 1 then
        [ QuantitySet(item.Id, item.Quantity - 1) ]
    else
        Lookup.spilled world item @ [ ItemDestroyed(item.Id, reason) ]

/// The reason on the ItemDestroyed of a potion that a `Heal` was poured from.
let pouredReason = "poured"

let private potionWord = Cues.wholeWords [ @"potions?" ]

/// A potion in the act's words; not "a vial of holy water" or "a flask of brandy".
let private potion =
    let named = String.concat "|" words
    $@"(?:{named})\b(?!\s+of\s+(?!(?:\w+\s+)?heal))"

let private tellsOf (pattern: string) (text: string) =
    Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The words tell of a potion.
let isTold = tellsOf $@"\b{potion}"

/// The player's words give a potion to somebody (#588): "pours the potion between his lips", "tends him with a draught", "takes
/// out the vial and gives it to him". Not when they keep it: "saves his last potion and binds the wound", "not the potion".
let isGiven (text: string) =
    let few = @"\s+(?:[\w'’]+\s+){0,5}"

    let gives =
        @"(?:giv(?:e|es|ing)|gave|hand(?:s|ing)?|feed(?:s|ing)?|pour(?:s|ing)?|tip(?:s|ping)?|trickl(?:e|es|ing)|drip(?:s|ping)?|us(?:e|es|ing)|administer(?:s|ing)?|press(?:es|ing)?|shar(?:e|es|ing)|offer(?:s|ing)?|empt(?:y|ies|ying)|with)"

    let keeps =
        @"(?:not|never|no|without|sav(?:e|es|ing)|keep(?:s|ing)?|spar(?:e|es|ing)|leav(?:e|es|ing)|stow(?:s|ing)?|pocket(?:s|ing)?|instead\s+of|rather\s+than|hold(?:s|ing)?\s+(?:back|on\s+to)|\w+n['’]t)\s+(?:(?!with\b|by\b|using\b)[\w'’]+\s+){0,3}"

    let isPassed =
        $@"\b{potion}[^.;!?]*\b(?:giv(?:e|es|ing)|pour(?:s|ing)?|tip(?:s|ping)?|lips|mouth|throat)\b"

    (tellsOf $@"\b{gives}{few}{potion}" text || tellsOf isPassed text)
    && not (tellsOf $@"\b{keeps}{potion}" text)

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

    if not (potionWord.IsMatch reason) || Spellcasting.namesHealing reason || isAnothers then
        None
    else
        let wantsGreater = reason.ToLowerInvariant().Contains "greater"

        let isNamed who =
            world.Characters.TryFind who
            |> Option.exists (fun hero -> who <> patient && Cues.namesSomeone hero.Name (Id.character who) reason)

        // The answer often hands the potion over as well: that one first, then the giver's, then the patient's own.
        let changedHands (item: Item) =
            before.Items.TryFind item.Id |> Option.exists (fun was -> was.Holder <> item.Holder)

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
            | ItemDestroyed(id, _) when after.Items.TryFind id |> Option.bind healing |> Option.isSome -> 1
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
