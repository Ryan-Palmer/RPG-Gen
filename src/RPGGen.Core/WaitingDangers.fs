/// A danger that neither comes nor goes (#383, docs/design/waiting-dangers.md section 7). When a hero deals with one that
/// the last two pages left hanging, and the act comes out, the Resolver must say what becomes of it (`DangerEnd`), and
/// code does what that says. Nothing here counts pages for the player: with no act about it, nothing happens.
/// Pure: `WaitingStep` asks, `Resolve` applies.
module RPGGen.Core.WaitingDangers

/// The danger the notebook holds as settled at the party's place.
let settledHere (world: World) =
    world.Notebook.Settled |> Option.filter (fun settled -> settled.Place = world.PartyLocation)

/// The acts of heroes that came out: a roll won, none needed, or a blow at nobody.
let private cameOut (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    let isOut actor =
        rolls
        |> List.exists (function
            | Checked(who, _, _, _, won)
            | Contested(who, _, _, _, won) -> won && who = actor
            | Unrolled who -> who = actor
            | Refused(who, why) -> who = actor && why.Contains AttackChoice.nobodyHere
            | _ -> false)

    actions |> List.filter (fun action -> List.contains action.Actor world.Party && isOut action.Actor)

/// The acts to ask about on the page after `pages`; empty when there is nothing to ask. `world`: after the page's dice.
let asked (pages: Page list) (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    match List.rev pages with
    | last :: earlier :: _ when
        world.Combat.IsNone
        && last.Round.IsNone
        && earlier.Round.IsNone
        && world.Notebook.Settled |> Option.forall (fun settled -> settled.On < earlier.Number)
        && (Dangers.live pages world).IsNone
        && not (rolls |> List.exists _.IsAttacked)
        ->
        cameOut world actions rolls
    | _ -> []

/// Those the state already holds who may be the danger: Hostile, here or next door, or a creature here that is no friend.
let known (world: World) =
    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (fun place -> place.Exits |> List.map _.To)
        |> Option.defaultValue []

    world.Characters.Values
    |> Seq.filter (fun person ->
        let isHere = person.Location = world.PartyLocation

        person.Kind = NonPlayer
        && person.Life = Alive
        && not (person.Tags.Contains "fled")
        && (person.Attitude = Hostile && (isHere || List.contains person.Location nextDoor)
            || isHere && person.Attitude <> Friendly && not (Creatures.isPersonsBlock person.StatBlock)))
    |> Seq.toList

/// The choices that are not offered: nobody new comes out where a foe is known, and the story's own people do not go.
let withheld (world: World) =
    let foes = known world

    [ if not foes.IsEmpty then
          "InTheOpen"
      if foes |> List.exists (fun foe -> Dangers.isCast world foe.Id) then
          "Gone" ]

/// The sentence of an ending.
let what (ending: DangerEnd) =
    match ending with
    | InTheOpen(_, what)
    | Gone what
    | Waits what -> what.Trim()

/// The answer with its ending carried out: who comes out is made here, the sentence stands in the beat and the summary,
/// and nobody of the party is hurt on this page.
let carriedOut (world: World) (resolution: Resolution) =
    match resolution.Ending with
    | None -> resolution
    | Some ending ->
        let told (text: string) = if text.Contains(what ending) then text else $"{text} {what ending}".Trim()

        let ops =
            resolution.Ops
            |> List.filter (function
                | Damage(who, _, _, _) -> not (List.contains who world.Party)
                | _ -> true)

        let ops =
            match ending with
            | InTheOpen(who, _) ->
                CreateCharacter { who with Place = Place "here" }
                :: (ops
                    |> List.filter (function
                        | CreateCharacter other ->
                            other.Name.Trim().ToLowerInvariant() <> who.Name.Trim().ToLowerInvariant()
                        | _ -> true))
            | Gone _
            | Waits _ -> ops

        { resolution with
            Beat = told resolution.Beat
            Summary = told resolution.Summary
            Ops = ops }

/// What the page's ending leaves in the state. `before`: the world before the Resolver's ops; `events`: what they did.
/// Somebody the rules did not let in has not come out: the danger waits.
let settled (number: int) (before: World) (events: Event list) (ending: DangerEnd) : Event list =
    let after = Evolve.fold before events

    let isMade =
        events
        |> List.exists (function
            | CharacterCreated person -> person.Location = before.PartyLocation
            | _ -> false)

    let how =
        match ending with
        | InTheOpen _ when isMade -> SettledHow.Shown
        | InTheOpen _
        | Waits _ -> SettledHow.Waiting
        | Gone _ -> SettledHow.Left

    let way =
        after.Locations.TryFind after.PartyLocation
        |> Option.bind (fun place -> place.Exits |> List.tryLast)

    [ if how = SettledHow.Left then
          for foe in known before do
              match way with
              | Some way when foe.Location = after.PartyLocation -> CharacterMoved(foe.Id, way.To)
              | _ -> ()

              TagSet(EntityRef.Character foe.Id, "fled")
      DangerSettled
          { On = number
            Place = before.PartyLocation
            How = how
            What = what ending } ]
