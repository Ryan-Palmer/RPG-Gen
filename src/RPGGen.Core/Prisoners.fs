/// Somebody whom the party has tied up (docs/design/bound.md): who may be asked about as a page ends, what the answer
/// does, and who is gone when the party comes back. The state itself is `World.Bound`.
module RPGGen.Core.Prisoners

open FsToolkit.ErrorHandling

/// Where somebody stands as the page ends.
[<RequireQualifiedAccess>]
type State =
    /// Tied up by the heroes, and with them.
    | With
    /// Tied up, and left behind.
    | Left
    /// Tied up by no hero.
    | Free
    /// In somebody else's keeping.
    | Handed

/// The answers asked about: of one who is not tied up yet, and of one who is.
let states (isBound: bool) =
    if isBound then
        [ State.With; State.Left; State.Free; State.Handed ]
    else
        [ State.With; State.Left; State.Free ]

/// The answers' letters, as each order lists them.
let letters (count: int) = [ "A"; "B"; "C"; "D" ] |> List.truncate count

/// The most people asked about after one answer.
let private mostAsked = 4

/// A hero's act of the body against them came off on this page: a hold, a trip, a snatch.
let private isMastered (world: World) (played: (PlannedAction * RollResult list) list) (person: Character) =
    let isBodily =
        function
        | SkillCheck(Athletics | Acrobatics | SleightOfHand)
        | AbilityCheck(Strength | Dexterity) -> true
        | _ -> false

    played
    |> List.exists (fun (action, rolls) ->
        let isAimed =
            match action.Kind with
            | Contest(kind, opponent, _) -> isBodily kind && opponent = person.Id
            | Check(_, kind, _, _, Some against) -> isBodily kind && CharacterId(Id.obstacle against) = person.Id
            | _ -> false

        isAimed
        && List.contains action.Actor world.Party
        && rolls
           |> List.exists (function
               | Checked(_, _, _, _, true)
               | Contested(_, _, _, _, true) -> true
               | _ -> false))

/// At the party's mercy: beaten, not able to get away, or just mastered. Nobody else is asked about.
let private isAtMercy world played (person: Character) =
    (person.Attitude <> Hostile && world.PaidFoes.Contains person.Id)
    || not (Sheet.canAct person)
    || Sheet.held person
    || isMastered world played person

/// Whom the page may have tied up, or changed something for, as the answer ends. Off a fight only. `players`: the world as
/// the players see it; `world`: as the answer finds it; `input`: the player's words; `told`: with the acts and the beat.
let asked
    (players: World)
    (world: World)
    (played: (PlannedAction * RollResult list) list)
    (input: string)
    (told: string)
    (ops: Op list)
    : Character list =
    if world.Combat.IsSome then
        []
    else
        let here =
            PlayersView.present players
            |> List.choose (fun person -> world.Characters.TryFind person.Id)
            |> List.filter (fun person ->
                person.Kind = NonPlayer
                && person.Life = Alive
                && person.Location = world.PartyLocation
                && not (World.isAnimal person))

        let isNamed (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) told

        let bound, others = here |> List.partition (World.isBound world)
        let atMercy = others |> List.filter (isAtMercy world played)

        let isTouched (person: Character) =
            ops
            |> List.exists (function
                | MoveCharacter(who, _)
                | RemoveCondition(who, _)
                | RemoveTag(EntityRef.Character who, _)
                | SetAttitude(who, _) -> who = person.Id
                | MoveParty _ -> true
                | CreateLocation place -> place.PartyEntersNow
                | _ -> false)

        // "We cut him loose": he can only be the one of them.
        let isMeant (person: Character) =
            isNamed person
            || ((bound @ atMercy).Length = 1
                && person.Pronouns
                   |> Option.exists (fun pronouns ->
                       (Pronouns.written pronouns).Split '/' |> List.ofArray |> Cues.wholeWords |> _.IsMatch(input)))

        (bound |> List.filter (fun person -> isMeant person || isTouched person))
        @ (atMercy |> List.filter isMeant)
        |> List.truncate mostAsked

/// How sure each order must be. A person whom nobody tied up must not be taken for a prisoner, nor a prisoner be let go.
let least = 0.9

/// What both orders say; None when they do not agree or are not sure. Each order: the answers as listed, lettered from A, and the odds.
let verdict (orders: (State list * Map<string, float> option) list) : State option =
    orders
    |> List.traverseOptionM (fun (listed, odds) ->
        let letters = letters listed.Length

        Odds.verdict least letters [ odds ]
        |> Option.map (fun letter -> listed[List.findIndex ((=) letter) letters]))
    |> Option.map List.distinct
    |> Option.bind (function
        | [ state ] -> Some state
        | _ -> None)

/// What a sure answer makes of one person; not sure, the Resolver's answer stands. `before`: the world as the Resolver's answer
/// found it; `after`: as it leaves it. `told`: the line, the acts and the beat, which may name who takes them over.
let events (before: World) (after: World) (told: string) (who: CharacterId) (state: State option) : Event list =
    match before.Characters.TryFind who, after.Characters.TryFind who, state with
    | Some was, Some person, Some state when
        person.Life = Alive && (World.isBound before was || state = State.With || state = State.Left)
        ->
        let here, there = was.Location, after.PartyLocation

        let isKeeperAt place =
            after.Characters.Values
            |> Seq.exists (fun other ->
                other.Id <> who
                && other.Kind = NonPlayer
                && other.Location = place
                && World.canWalk other
                && Cues.namesSomeone other.Name (Id.character other.Id) told)

        // The party's move led them along. Where the answer has moved them itself, they are.
        let isLed = person.Location = there

        let isBound, place =
            match state with
            | State.With -> true, there
            | State.Left -> true, here
            | State.Handed when isLed && isKeeperAt there && not (isKeeperAt here) -> false, there
            | State.Free
            | State.Handed -> false, (if isLed then here else person.Location)

        [ if isBound && person.Attitude = Hostile then
              AttitudeChanged(who, Indifferent)
          if place <> person.Location then
              CharacterMoved(who, place)
          if isBound <> World.isBound after person then
              BoundSet(who, isBound)
          if not isBound then
              for tag in Dangers.heldTags person do
                  TagRemoved(EntityRef.Character who, tag)
          if state = State.Handed then
              TagSet(EntityRef.Character who, "prisoner")
          match state, after.Waiting.TryFind who with
          | State.Left, waits when waits <> Some place -> WaitSet(who, Some place)
          | State.Left, _
          | _, None -> ()
          | _, Some _ -> WaitSet(who, None) ]
    | _ -> []

/// What a journey over a road, whose page takes the place of this one, keeps of the prisoners. `events`: the answer's.
let beforeRoad (events: Event list) : Event list =
    events
    |> List.filter (function
        | BoundSet _
        | WaitSet _
        | TagSet(_, "prisoner") -> true
        | _ -> false)

// ---------- Left alone ----------

/// How long ropes hold somebody whom nobody watches.
let private patience = 8 * 60

/// Does the story still need them where they are: its plan, a job, or an open quest that names them?
let private isNeeded (world: World) (person: Character) =
    Dangers.isCast world person.Id
    || world.Hooks
       |> List.exists (fun hook ->
           hook.Place
           |> Option.exists (fun place -> place.Wants |> List.exists (fun (who, _) -> who = person.Id)))
    || world.Quests.Values
       |> Seq.exists (fun quest ->
           quest.Status = Active
           && Cues.namesSomeone person.Name (Id.character person.Id) $"{quest.Title} {quest.Goal}")

/// The prisoners who were left at `place` and are gone when the party, on its way from where it is, comes there: too long
/// alone, not needed, and with another way to go.
let gone (world: World) (place: LocationId) : Event list =
    let way =
        world.Locations.TryFind place
        |> Option.bind (fun there ->
            there.Exits
            |> List.tryFind (fun exit ->
                exit.To <> world.PartyLocation
                && exit.To <> place
                && world.Locations.ContainsKey exit.To
                && not (exit.Tags.Contains "locked" || exit.Tags.Contains "hidden")
                && (World.shutBetween world place exit.To).IsNone))

    [ for KeyValue(who, since) in world.Bound do
          match world.Characters.TryFind who, way with
          | Some person, Some way when
              World.isBound world person
              && person.Location = place
              && place <> world.PartyLocation
              && World.minutes world.Clock - World.minutes since >= patience
              && not (isNeeded world person)
              ->
              BoundSet(who, false)
              CharacterMoved(who, way.To)
              TagSet(EntityRef.Character who, "fled")
          | _ -> () ]

/// Has this prisoner gone on the page? Nobody saw where to.
let hasGone (events: Event list) (who: CharacterId) =
    List.contains (BoundSet(who, false)) events
    && List.contains (TagSet(EntityRef.Character who, "fled")) events

/// What a page says of the prisoners who are gone from where they were left. `before`: the world before the page.
let goneTold (before: World) (events: Event list) : string list =
    [ for KeyValue(who, _) in before.Bound do
          let person = before.Characters[who]

          if person.Location <> before.PartyLocation && hasGone events who then
              $"{person.Name} is gone from {World.placeName before person.Location}, where the party left them tied up: only the cut ropes lie there." ]
