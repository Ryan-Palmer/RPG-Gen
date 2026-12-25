/// What a hero has from a won act in a fight that did nothing to a foe (#400, docs/design/won-tries.md): one of a short
/// list, and only what the state allows. It changes no dice; a weapon taken in hand is ready from then on (`events`).
module RPGGen.Core.WonTries

type Gain =
    /// Knows how it stands with this foe: how badly it is hurt.
    | Sees of CharacterId
    /// Their own breath, calm or focus is back.
    | Breath
    /// This one's wound is bound, their own or a friend's; no hit points.
    | Bound of CharacterId
    /// Up, or on firm or safe ground.
    | Footing
    /// At this friend's side.
    | Beside of CharacterId
    /// Their own thing is in their hand.
    | InHand of ItemId

/// The answer word for none of the list.
let none = "OTHER"

/// Those of `all` that the words name; all of them when the words name none.
let private saidOrAll (nameOf: 'one -> string) (intent: string) (all: 'one list) =
    match all |> List.filter (fun one -> Cues.namesSomeone (nameOf one) (nameOf one) intent) with
    | [] -> all
    | said -> said

/// The foe that a hero watches as the turn began: the one that the act's words say the most of (`Edges.aimedAt`), None
/// when that one stood no more, or the first of those standing when the words name none.
let watched (began: World) (action: PlannedAction) =
    began.Combat
    |> Option.bind (fun fight ->
        let standing = Edges.foes began fight

        let all =
            standing
            @ (fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id)
            @ Option.defaultValue [] fight.Fled
            |> List.distinct

        let isNamed =
            all
            |> List.choose began.Characters.TryFind
            |> List.exists (fun foe -> Cues.namesSomeone foe.Name (Id.character foe.Id) action.Intent)

        if isNamed then
            Edges.aimedAt began all action |> Option.filter (fun foe -> List.contains foe standing)
        else
            Edges.aimedAt began standing action)

/// What this act can have given its hero, as `world` stands when the turn is over. `foe`: whom the act is aimed at, if
/// one still stands. A friend must be alive in the party, a wounded one hurt and on their feet, and a thing whole and in the
/// hero's keeping, no armour or shield, which has rules of its own: those the words name, else their first two weapons.
let possible (world: World) (foe: CharacterId option) (action: PlannedAction) : Gain list =
    match world.Characters.TryFind action.Actor with
    | None -> []
    | Some actor ->
        let party = world.Party |> List.choose world.Characters.TryFind
        let isHurt (one: Character) = one.Life = Alive && one.Hp.Current < one.Hp.Max

        let friends =
            party
            |> List.filter (fun one -> one.Id <> actor.Id && one.Life <> Dead)
            |> saidOrAll _.Name action.Intent

        let kept =
            world.Items.Values
            |> Seq.filter (fun item ->
                item.Holder = HeldBy actor.Id && not item.Kind.IsArmor && not (item.Tags.Contains "destroyed"))
            |> Seq.toList

        let named = kept |> List.filter (Cues.namesThing action.Intent)

        let things = (if named.IsEmpty then kept |> List.filter _.Kind.IsWeapon else named) |> List.truncate 2

        [ yield! foe |> Option.map Sees |> Option.toList
          Breath
          if not (Sheet.held actor) then
              Footing
          yield! things |> List.map (fun item -> InHand item.Id)
          yield! party |> List.filter isHurt |> List.map (fun one -> Bound one.Id)
          yield! friends |> List.map (fun one -> Beside one.Id) ]

/// The gains that the question offers: the first nine of `possible`, for the answers are digits.
let offered world foe action = possible world foe action |> List.truncate 9

/// Each gain with its answer word, a digit (`Rulings.tendWords` says why not names).
let words (gains: Gain list) = gains |> List.mapi (fun index gain -> string (index + 1), gain)

/// The gain, when every order is sure that there is one: OTHER holds at most 0.3 of the odds in each. Two gains may both be
/// right ("grabs the sword and stands up") and share the odds, so the one whose lowest share is highest is taken, if every
/// order gives it a tenth. None for OTHER, for unclear odds and for a failed call.
let verdict (gains: Gain list) (odds: Map<string, float> option list) =
    let words = words gains

    Odds.sharesInEveryOrder (List.map fst words @ [ none ]) odds
    |> Option.filter (List.forall (fun order -> order none <= 1.0 - Rulings.answerThreshold))
    |> Option.bind (fun orders ->
        words
        |> List.map (fun (word, gain) -> orders |> List.map (fun order -> order word) |> List.min, gain)
        |> List.filter (fun (share, _) -> share >= 0.1)
        |> function
            | [] -> None
            | shares -> shares |> List.maxBy fst |> snd |> Some)

/// What a gain changes in the state: a weapon taken in hand is ready, and the hero's others are put away, so that the
/// next blow is struck with it. No other gain changes anything.
let events (world: World) (actor: CharacterId) (gain: Gain) =
    match gain, world.Characters.TryFind actor with
    | InHand thing, Some hero when world.Items[thing].Kind.IsWeapon && not (hero.Equipped.Contains thing) ->
        [ for item in hero.Equipped do
              if world.Items.TryFind item |> Option.exists _.Kind.IsWeapon then
                  Unequipped(actor, item)
          Equipped(actor, thing) ]
    | _ -> []
