/// Paid care (#250, docs/design/paid-care.md): someone outside the party tends a member's wound for coin, and code gives
/// back a little (`Srd.careDice`). Ryan, 22 Dec: "Yes, a little". Payment and care are one op, `TendWound`.
module RPGGen.Core.Care

/// The party members whose wounds could be tended: here, hurt and not dead. One who is down comes round.
let patients (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun member' ->
        member'.Location = world.PartyLocation
        && member'.Life <> Dead
        && member'.Hp.Current < member'.Hp.Max)

/// Who could tend them: the party's company (`Asked.company`) who are not Hostile. None in a fight, or with nobody hurt.
let healers (world: World) =
    if world.Combat.IsSome || (patients world).IsEmpty then
        []
    else
        Asked.company world |> List.filter (fun person -> person.Attitude <> Hostile)

/// Did the player's words ask for the care, or agree to it (#585)? The Resolver has a healer here take a gold for it unasked.
let answers = [ "YES"; "NO" ]

/// NO in every order, by at least this much: on 12 lines that ask for care NO never had more than 0.19
/// (docs/design/unasked.md). Missing odds are no answer, and the care stands.
let isUnasked (odds: Map<string, float> option list) = Odds.allAtLeast 0.6 answers "NO" odds

/// This person tended this patient for coin on one of the last two pages (#617). The page may still tell of it.
let isRecent (pages: Page list) (healer: CharacterId) (patient: CharacterId) =
    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.exists (fun page ->
        page.Requested
        |> List.exists (fun op ->
            match op with
            | TendWound(who, whose, _, _) when Id.ofHealer who = healer && whose = patient ->
                not (page.Rejected |> List.exists (fun refused -> refused.Op = op))
            | _ -> false))

/// The answer without coin that writes the care's price a second time, exactly: the payer's charge and the healer's gain.
/// The op moves the coin, or moves none when the care is refused. A charge that pays somebody else the same sum stays.
let once (ops: Op list) : Op list =
    let tends =
        ops
        |> List.choose (function
            | TendWound(healer, patient, payer, price) ->
                Some
                    {| Healer = Id.ofHealer healer
                       Patient = patient
                       Payer = payer
                       Price = price |}
            | _ -> None)

    let isTheirs who = tends |> List.exists (fun tend -> List.contains who [ tend.Healer; tend.Patient; tend.Payer ])

    /// How many of the payer's charges of this sum are somebody else's: the gains that no other charge pays.
    let kept payer price =
        let count test = ops |> List.filter test |> List.length

        count (function
            | ChangeGold(who, gold) -> gold = price && not (isTheirs who)
            | _ -> false)
        - count (function
            | ChangeGold(who, gold) -> gold = -price && who <> payer
            | _ -> false)

    ops
    |> List.indexed
    |> List.filter (fun (index, op) ->
        match op with
        | ChangeGold(who, gold) ->
            let isPaid = tends |> List.exists (fun tend -> tend.Healer = who && tend.Price = gold)
            let isCharged = tends |> List.exists (fun tend -> tend.Payer = who && tend.Price = -gold)
            let after = ops |> List.skip (index + 1) |> List.filter ((=) op) |> List.length
            not isPaid && (not isCharged || after < kept who -gold)
        | _ -> true)
    |> List.map snd
