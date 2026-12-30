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
/// The op moves the coin, or moves none when the care is refused.
let once (ops: Op list) : Op list =
    let prices =
        ops
        |> List.collect (function
            | TendWound(healer, _, payer, price) -> [ ChangeGold(payer, -price); ChangeGold(Id.ofHealer healer, price) ]
            | _ -> [])

    ops |> List.filter (fun op -> not (List.contains op prices))
