/// A melee blow meant to spare a foe (#546, SRD 5.2.1 "Knocking Out a Creature", docs/design/spare-a-foe.md): what the player
/// is asked about, and what the foe has in place of death.
module RPGGen.Core.Spare


/// The answers of the question whether the player wants this foe left alive.
let words = [ "YES"; "NO" ]

/// Both orders say YES. In doubt it is a blow like any other, and the foe dies.
let isSure (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 words "YES" odds

/// Whether this order strikes with a weapon in hand or the body: not a shot, a throw or a spell.
let isMelee (world: World) (order: PlannedAction) =
    match order.Kind with
    | Attack(_, weapon) ->
        world.Characters.TryFind order.Actor
        |> Option.exists (fun actor -> not (Throws.lineOf world actor (Throws.blowOf world order weapon)).Ranged)
    | UseFeature(feature, _) -> feature = FeatureId "flurry-of-blows"
    | _ -> false

/// The end of the intent that code writes for a typed `/spare`.
let private typedMark = ", to leave them alive"

/// The blow of a typed `/spare` (#546): refused when it would be a shot, a throw or a spell, which cannot spare.
let typed (world: World) (order: PlannedAction) =
    if isMelee world order then
        Ok
            { order with
                Intent = order.Intent + typedMark }
    else
        Error
            "only a blow in melee can leave a foe alive; name a weapon to strike with, such as /spare <target> with <weapon>"

/// The answers with the foes of the typed `/spare` orders left alive, with no question asked. For a command's orders alone:
/// their intents are written by code.
let withTyped (orders: PlannedAction list) (answers: RulingAnswers) =
    orders
    |> List.fold
        (fun (answers: RulingAnswers) order ->
            match order.Kind with
            | Attack(foe, _) when order.Intent.EndsWith typedMark ->
                answers.Add((order.Actor, order.Intent), SpareAnswer [ foe ])
            | _ -> answers)
        answers

/// Somebody outside the party who lies knocked out and is nobody's enemy now.
let isKnockedOut (world: World) (id: CharacterId) =
    world.Characters.TryFind id
    |> Option.exists (fun one ->
        one.Kind = NonPlayer
        && one.Life = Alive
        && one.Attitude <> Hostile
        && one.Conditions.ContainsKey Unconscious)

/// Everybody whom the player wants left alive on this page, whoever strikes them.
let wanted (answers: RulingAnswers) =
    answers.Values
    |> Seq.collect (function
        | SpareAnswer foes -> foes
        | _ -> [])
    |> Set.ofSeq

/// How long they lie there: the Short Rest of the rule.
let private minutes = 60

/// The events of a blow that felled `foe`, with the foe left at 1 hit point, Unconscious for an hour and out of the fight.
/// `before`: the world before them.
let spared (before: World) (foe: CharacterId) (events: Event list) =
    let isDeath event = event = LifeChanged(foe, Dead)

    match List.tryFindIndex isDeath events with
    | None -> events
    | Some index ->
        let hurt =
            events
            |> List.take index
            |> List.map (function
                | Damaged(who, amount, damageType, reason, hp) when who = foe && hp.Current = 0 ->
                    Damaged(who, amount, damageType, reason, { hp with Current = 1 })
                | event -> event)

        let world = Evolve.fold before hurt

        hurt
        @ [ AttitudeChanged(foe, Indifferent) ]
        @ Clock.addCondition world world.Characters[foe] Unconscious (Some minutes)
        @ (events |> List.skip (index + 1) |> List.filter ((<>) (AttitudeChanged(foe, Hostile))))
