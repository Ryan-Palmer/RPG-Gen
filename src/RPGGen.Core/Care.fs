/// Paid care (#250, docs/design/paid-care-and-finds.md section 8): someone outside the party tends a member's wound for
/// coin, and code gives back a little (`Srd.careDice`). Ryan, 22 Dec: "Yes, a little".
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

let private isAccepted (accepted: (int * Op * World) list) (index: int) =
    accepted |> List.exists (fun (position, _, _) -> position = index)

/// The ops of an answer that paid care does not cover, by position, each with its reason: a `TendWound` nobody pays
/// for or a second for the same wound, and a `Heal` beside the paid care of the same patient (the care again, past the
/// 1d4), unless the answer uses up an item (a potion drunk on the same page). `accepted`: the ops
/// the rules accepted, each with its position and the world it was decided against, so a payment the payer cannot
/// afford pays for nothing. Care needs a member's payment, before or after it, and a wound is tended once an answer.
let uncovered (denials: Denials.Denials) (ops: Op list) (accepted: (int * Op * World) list) =
    let paid =
        accepted
        |> List.exists (function
            | _, ChangeGold(payer, cp), world -> cp < 0 && world.Party |> List.contains payer
            | _ -> false)

    let tended =
        accepted
        |> List.choose (function
            | index, TendWound(_, patient), _ -> Some(index, patient)
            | _ -> None)

    // Care refused only because a Heal before it had already closed the wound: it would have stood before that Heal.
    let forestalled =
        ops
        |> List.indexed
        |> List.choose (function
            | index, (TendWound(healer, patient) as care) when not (isAccepted accepted index) ->
                accepted
                |> List.tryPick (function
                    | position, Heal(who, _, _), before when
                        position < index
                        && who = patient
                        && patients before |> List.exists (fun hurt -> hurt.Id = patient)
                        && healers before |> List.exists (fun person -> person.Id = Id.ofHealer healer)
                        && (Denials.refusedByPerson denials before care).IsNone
                        ->
                        Some patient
                    | _ -> None)
            | _ -> None)

    let cared = forestalled @ List.map snd tended
    let usedUp = accepted |> List.exists (fun (_, op, _) -> op.IsDestroyItem)

    let healedAgain =
        accepted
        |> List.choose (function
            | index, Heal(who, _, _), _ when not usedUp && List.contains who cared ->
                Some(index, "the paid care already heals this wound, by code's roll; leave the Heal out")
            | _ -> None)

    if paid then
        tended
        |> List.groupBy snd
        |> List.collect (snd >> List.tail)
        |> List.map (fun (index, _) ->
            index, "this wound is already tended in this answer; leave the second TendWound out")
        |> List.append healedAgain
    else
        tended
        |> List.map (fun (index, _) ->
            index, "no party member pays for the care with a ChangeGold in this answer; leave the TendWound out")

/// The healers whose care an answer has and the rules refused, when nobody in it is tended or healed: the `TendWound`s,
/// a `Heal` the person asked said no to (`Denials.refusedByPerson`), and those the page's first answer was refused.
let refused (denials: Denials.Denials) (world: World) (ops: Op list) (accepted: Op list) =
    if accepted |> List.exists (fun op -> op.IsTendWound || op.IsHeal) then
        Set.empty
    else
        let judged = Denials.withOps ops denials

        ops
        |> List.choose (fun op ->
            match op with
            | TendWound(healer, _) -> Some(Id.ofHealer healer)
            | Heal _ when (Denials.refusedByPerson judged world op).IsSome -> denials.Answer |> Option.map _.Ask.Person
            | _ -> None)
        |> Set.ofList
        |> Set.union denials.CareRefused

/// Something the party's coin could have bought besides care.
let private couldBeBought (op: Op) =
    op.IsTransferItem
    || op.IsCreateItem
    || op.IsPromiseReward
    || op.IsPayPromise
    || op.IsMoveParty
    || op.IsMoveCharacter
    || op.IsRemoveCondition

/// The charge for care that was refused (`refused`), by position with its reason, and the same coin in the healer's hands:
/// nobody pays for care nobody gave. Only in the plain shape: one charge to a member, no coin to anyone but the
/// healer, and nothing else accepted that the coin could buy, so an honest payment for something else stands.
let unearned (denials: Denials.Denials) (world: World) (ops: Op list) (accepted: (int * Op * World) list) =
    let taken = accepted |> List.map (fun (_, op, _) -> op)
    let healers = refused denials world ops taken

    let charges, others =
        accepted
        |> List.choose (function
            | index, ChangeGold(who, cp), _ -> Some(index, who, cp)
            | _ -> None)
        |> List.partition (fun (_, who, cp) -> cp < 0 && List.contains who world.Party)

    let toHealer = others |> List.forall (fun (_, who, cp) -> cp > 0 && healers.Contains who)

    match charges with
    | [ _ ] when not healers.IsEmpty && toHealer && not (taken |> List.exists couldBeBought) ->
        charges @ others
        |> List.map (fun (index, _, _) -> index, "nobody was tended, so nobody pays for care; leave the ChangeGold out")
    | _ -> []
