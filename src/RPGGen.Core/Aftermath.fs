/// The page after the whole party falls (#389, docs/design/story-bugs.md section 5). Nobody is left to tend them or ask for
/// a rest, so code says what became of them, once, on the page that is owed: before any model is asked, and with no clock.
module RPGGen.Core.Aftermath

open RPGGen.Core.Srd

[<RequireQualifiedAccess>]
type Kind =
    /// The foes stay, no longer fighting: somebody to talk to, with the weapons in sight.
    | Captured
    /// The foes left by this way with the party's weapons.
    | Robbed of way: Exit
    /// The foes lost interest and left by this way. None: nobody was there, or there was no way to leave by.
    | LeftForDead of way: Exit option
    /// Every hero died of their own death saves. Nobody is revived: the book ends.
    | AllDied

type Aftermath =
    {
        Kind: Kind
        /// The foes who were still standing there.
        Foes: Character list
        /// Somebody friendly there who tends the party.
        Friend: Character option
        Taken: Item list
        Rolls: RollResult list
        Events: Event list
    }

/// Each dying hero's saves, one after another from their own stream, until they are stable, awake or dead.
[<TailCall>]
let rec private settle (rng: Rng) (id: CharacterId) (world: World, rolls, events) =
    match world.Characters.TryFind id with
    | Some hero when DeathSaves.rolling hero ->
        let roll, more = Harm.deathSave rng hero
        settle rng id (Evolve.fold world more, rolls @ [ roll ], events @ more)
    | _ -> world, rolls, events

/// The weapons the foes would take: none that a quest, a promise, a clue or the story's cast needs, nor a companion's own.
let private weapons (world: World) =
    let cast =
        (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

    let needed (item: Item) =
        cast
        |> List.exists (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Item item.Id) || entry.Name = item.Name)
        || world.Promises |> List.exists (fun promise -> promise.Open && promise.Item = Some item.Id)
        || world.Notebook.Secrets
           |> List.exists (fun secret -> secret.Clues |> List.exists (fun clue -> clue.Site = OnThing item.Id))

    world.Party
    |> List.choose world.Characters.TryFind
    |> List.collect (Trade.pack world)
    |> List.filter (fun good -> good.Item.Kind.IsWeapon && good.Barred.IsNone && not (needed good.Item))
    |> List.map _.Item

/// A way the party could follow: open, seen, and to a place that is in the state.
let private wayOut (world: World) =
    world.Locations.TryFind world.PartyLocation
    |> Option.bind (fun here ->
        here.Exits
        |> List.tryFind (fun way ->
            way.To <> here.Id
            && world.Locations.ContainsKey way.To
            && not (way.Tags.Contains "locked" || way.Tags.Contains "hidden")))

/// What became of a party with nobody standing, no fight on: every living member is Down. `before`: the state as the page
/// begins. None on every other page.
let after (storySeed: uint64) (page: int) (before: World) : Aftermath option =
    let members (world: World) = world.Party |> List.choose world.Characters.TryFind
    let living world = members world |> List.filter (fun hero -> hero.Life <> Dead)

    if
        before.Combat.IsSome
        || (living before).IsEmpty
        || living before |> List.exists (fun hero -> hero.Life <> Down)
    then
        None
    else
        let stream name = Rng.forKey storySeed page name

        let settled, rolls, saves =
            ((before, [], []), before.Party)
            ||> List.fold (fun state id -> settle (stream ("death-save:" + Id.character id)) id state)

        let others =
            World.present settled
            |> List.filter (fun person -> not (List.contains person.Id settled.Party) && person.Life = Alive)

        let foes =
            others
            |> List.filter (fun person -> person.Attitude = Hostile)
            |> List.sortByDescending Encounter.xp

        let foeOf (tempers: Temperament list) =
            foes |> List.tryFind (fun foe -> List.contains (Srd.temperament foe.StatBlock) tempers)

        let way = wayOut settled
        let captor = foeOf [ Disciplined; Cruel ]
        let robber = foeOf [ Cowardly ]

        let kind, taker =
            match captor, robber, way with
            | _ when (living settled).IsEmpty -> Kind.AllDied, None
            | Some foe, _, _
            | None, Some foe, None -> Kind.Captured, Some foe
            | None, Some foe, Some way -> Kind.Robbed way, Some foe
            | None, None, _ -> Kind.LeftForDead(if foes.IsEmpty then None else way), None

        let taken = if taker.IsSome then weapons settled else []

        let handed =
            [ for foe in Option.toList taker do
                  for item in taken do
                      for hero in members settled do
                          if hero.Equipped.Contains item.Id then
                              Unequipped(hero.Id, item.Id)

                      ItemTransferred(item.Id, HeldBy foe.Id) ]

        // One who left stays gone: "fled" keeps a danger from ever being about them (Dangers.mayThreaten).
        let parted =
            match kind with
            | Kind.AllDied -> []
            | Kind.Robbed way
            | Kind.LeftForDead(Some way) ->
                [ for foe in foes do
                      CharacterMoved(foe.Id, way.To)
                      TagSet(EntityRef.Character foe.Id, "fled") ]
            | Kind.Captured
            | Kind.LeftForDead None -> foes |> List.map (fun foe -> AttitudeChanged(foe.Id, Indifferent))

        let events =
            if kind.IsAllDied then
                saves
            else
                let parting = saves @ handed @ parted
                let world = Evolve.fold before parting
                let rest = Rest.rest (stream "aftermath") world ShortRest
                let rested = Evolve.fold world rest

                // Whatever else still holds every hero has worn off in the hour, so that somebody can act.
                let shaken =
                    [ for hero in (if living rested |> List.exists Sheet.canAct then [] else living rested) do
                          for condition in Sheet.incapacitating do
                              if hero.Conditions.ContainsKey condition then
                                  ConditionRemoved(hero.Id, condition) ]

                parting @ rest @ shaken

        Some
            { Kind = kind
              Foes = foes
              Friend = others |> List.tryFind (fun person -> person.Attitude = Friendly && Sheet.canAct person)
              Taken = taken
              Rolls = rolls
              Events = events }
