/// Paid care (#250, docs/design/paid-care-and-finds.md section 8): someone outside the party tends a member's wound for
/// coin, and code gives back a little (`Srd.careDice`). Ryan, 22 Dec: "Yes, a little".
module RPGGen.Core.Care

let private here (world: World) (character: Character) =
    character.Location = world.PartyLocation && character.Life = Alive

/// The party members whose wounds could be tended: here, awake and hurt.
let patients (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun member' -> here world member' && member'.Hp.Current < member'.Hp.Max)

/// Who could tend them: the people here outside the party who can act and are not Hostile. None in a fight, or with
/// nobody hurt.
let healers (world: World) =
    if world.Combat.IsSome || (patients world).IsEmpty then
        []
    else
        world.Characters.Values
        |> Seq.filter (fun person ->
            not (world.Party |> List.contains person.Id)
            && here world person
            && Sheet.canAct person
            && person.Attitude <> Hostile)
        |> Seq.toList

/// The `TendWound` ops of an answer that care does not cover, by position, each with its reason. `accepted`: the ops
/// the rules accepted, each with its position and the world it was decided against, so a payment the payer cannot
/// afford pays for nothing. Care needs a member's payment, before or after it, and a wound is tended once an answer.
let uncovered (accepted: (int * Op * World) list) =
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

    if paid then
        tended
        |> List.groupBy snd
        |> List.collect (snd >> List.tail)
        |> List.map (fun (index, _) ->
            index, "this wound is already tended in this answer; leave the second TendWound out")
    else
        tended
        |> List.map (fun (index, _) ->
            index, "no party member pays for the care with a ChangeGold in this answer; leave the TendWound out")
