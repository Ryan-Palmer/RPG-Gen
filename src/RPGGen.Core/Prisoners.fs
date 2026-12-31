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

/// A roll of the body: a hold, a trip, a snatch, a knot.
let private isBodily =
    function
    | SkillCheck(Athletics | Acrobatics | SleightOfHand)
    | AbilityCheck(Strength | Dexterity) -> true
    | _ -> false

/// Do the words name them? `isAlone`: a "him" can be nobody else.
let private isMeant (isAlone: bool) (words: string) (person: Character) =
    Cues.namesSomeone person.Name (Id.character person.Id) words
    || (isAlone
        && person.Pronouns
           |> Option.exists (fun pronouns ->
               (Pronouns.written pronouns).Split '/' |> List.ofArray |> Cues.wholeWords |> _.IsMatch(words)))

let private tyingWords =
    "tie|ties|tying|bind|binds|binding|truss|trusses|shackles?|manacles?|handcuffs?|hogties?"

let private anyOf words =
    System.Text.RegularExpressions.Regex($@"\b(?:{words})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)

/// Words of a tying. A guard only: without one the act rolls as it always did.
let private ties = anyOf tyingWords

/// Words that tie somebody, free them or hand them over. A guard only: the question decides, and without one it is not asked
/// about people whom nobody names.
let private ropes =
    anyOf (
        tyingWords
        + @"|unties?|untying|ropes?|loose|free|frees|releases?|prisoners?|captives?|hands? (?:them|both)|let (?!us\b)(?:\w+ ){1,3}go"
    )

/// Here, and beaten and yielded, or unconscious.
let private isHelpless (world: World) (person: Character) =
    person.Life <> Dead
    && person.Location = world.PartyLocation
    && not (List.contains person.Id world.Party)
    // Whoever ran does not hold still for it.
    && (person.Conditions.ContainsKey Unconscious
        || (Asked.isBeaten world person.Id && not (person.Tags.Contains "fled")))

/// A member ties up somebody here who is beaten and has yielded, or lies unconscious: there is nothing left to decide.
let isTying (world: World) (action: PlannedAction) =
    let isHelpless = isHelpless world

    let isAimed =
        match action.Kind with
        | Contest(kind, opponent, _) when isBodily kind -> world.Characters.TryFind opponent |> Option.exists isHelpless
        | Check(_, kind, _, _, Some against) when isBodily kind ->
            world.Characters.TryFind(CharacterId(Id.obstacle against)) |> Option.exists isHelpless
        // A knot; Athletics with nobody against it may be a climb on a rope.
        | Check(_, (SkillCheck SleightOfHand | AbilityCheck Dexterity), _, _, None) ->
            let helpless = world.Characters.Values |> Seq.filter isHelpless |> List.ofSeq
            helpless |> List.exists (isMeant (helpless.Length = 1) action.Intent)
        | _ -> false

    isAimed && List.contains action.Actor world.Party && ties.IsMatch action.Intent

/// A hero's act of the body against them came off on this page.
let private isMastered (world: World) (played: (PlannedAction * RollResult list) list) (person: Character) =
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

/// What somebody is tied up by, in a line that has a hero tie them: "ties him up", "ties the bandit", "ties the one who gave up".
let private tied =
    System.Text.RegularExpressions.Regex(
        @"\b(?:ties|tie|binds|bind|trusses|shackles|manacles|handcuffs|hogties)\s+(?:up\s+)?"
        + @"(?:(?<him>him|her|them)(?=\s*[.,;!]|\s+(?:up|hand|fast|tight|to|with|and|again)\b|\s*$)"
        + @"|(?<one>(?:the )?(?:one|man|woman|fellow) (?:who|that) (?:has |had )?(?:gave|given|yielded|surrendered)(?: up| in)?)"
        + @"|(?:the|our|this|that) (?<name>[^.,;!?'’]{1,40})(?!['’\w]))",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// Words that make it no tying: of a wound, of a thing, not now.
let private noTying =
    Cues.wholeWords [ "wounds?|cuts?|bandag\\w*|boots?|horses?|pony|if|unless|not|never|before|until|pretends?" ]

/// The tying is only spoken of: "threatens to tie him up", "asks Old Tam to tie him up".
let private isOnlySaid =
    Cues.wholeWords
        [ @"(?:threat\w*|offers?|offering|asks?|asking|tells?|telling|orders?|begs?|wants?|refuses?|swears?|promises?|says?)\b(?:(?!\band\b|,).)*\bto$" ]

/// The tying that the plan lost (docs/design/right-target.md): the line has one hero tie up the only helpless person here, and
/// no act does. The page would tell nothing of it, and the person would stay free.
let withLostTying (world: World) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let voice = Cues.outsideQuotes input
    let isDone = actions |> List.exists (fun action -> ropes.IsMatch action.Intent)

    let helpless =
        world.Characters.Values
        |> Seq.filter (fun person ->
            isHelpless world person && not (World.isBound world person || World.isAnimal person))
        |> List.ofSeq

    let tyingOf (person: Character) =
        voice.Split([| '.'; '!'; '?'; ';' |])
        |> Array.tryPick (fun sentence ->
            let found = tied.Match sentence
            let name = found.Groups["name"]

            let isThem =
                found.Groups["him"].Success
                || found.Groups["one"].Success
                || (name.Success && Cues.namesSomeone person.Name (Id.character person.Id) name.Value)

            // The hero whose name stands last before the verb does it.
            let hero =
                World.heroes world
                |> List.filter Sheet.canAct
                |> List.choose (fun hero ->
                    Cues.ownNamingWords hero.Name
                    |> List.map (fun word -> sentence[.. found.Index].LastIndexOf word)
                    |> List.max
                    |> fun place -> if place < 0 then None else Some(place, hero))
                |> List.sortByDescending fst
                |> List.tryHead

            if
                found.Success
                && isThem
                && not (noTying.IsMatch sentence || isOnlySaid.IsMatch(sentence[.. found.Index - 1].TrimEnd()))
            then
                hero |> Option.map snd
            else
                None)

    match world.Combat, helpless with
    | None, [ person ] when not isDone ->
        match tyingOf person with
        | Some hero ->
            actions
            @ [ { Actor = hero.Id
                  Intent = $"{hero.Name} ties up {person.Name}"
                  Kind = NoRoll "beaten, and does not resist it" } ]
        | None -> actions
    | _ -> actions

/// At the party's mercy: beaten, not able to get away, or just mastered. Nobody else is asked about.
let private isAtMercy world played (person: Character) =
    (person.Attitude <> Hostile && world.PaidFoes.Contains person.Id)
    || not (Sheet.canAct person)
    || Sheet.held person
    || isMastered world played person

/// Whom the page may have tied up, or changed something for, as the answer ends. Off a fight only. `players`: the world as
/// the players see it; `world`: as the answer finds it; `after`: as it leaves it; `input`: the player's words; `told`: with the acts and the beat.
let asked
    (players: World)
    (world: World)
    (after: World)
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

        // Left before where the answer takes the party: "we climb down and untie Rook".
        let there =
            if after.PartyLocation = world.PartyLocation then
                []
            else
                after.Characters.Values
                |> Seq.filter (fun person ->
                    person.Life = Alive
                    && person.Location = after.PartyLocation
                    && World.isBound after person
                    && world.Characters.TryFind person.Id |> Option.exists (fun was -> was.Location = person.Location))
                |> Seq.toList

        let bound, others = here |> List.partition (World.isBound world)

        // The answer itself puts a beaten one who is an enemy again in bonds, by a line that ties somebody.
        let isRoped (person: Character) =
            ropes.IsMatch input
            && world.PaidFoes.Contains person.Id
            && ops
               |> List.exists (function
                   | AddCondition(who, Restrained, _) -> who = person.Id
                   | _ -> false)

        let atMercy = others |> List.filter (fun person -> isAtMercy world played person || isRoped person)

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

        let words = String.concat "\n" (input :: (played |> List.map (fst >> _.Intent)))

        // "We tie them both up", "we untie the bandit": anybody held or beaten here may be meant.
        let isAnybody = ropes.IsMatch words && not (here @ there |> List.exists (isMeant false words))

        let isSpokenOf person =
            isAnybody || isMeant false told person || isMeant ((bound @ atMercy).Length = 1) input person

        (bound |> List.filter (fun person -> isSpokenOf person || isTouched person))
        @ (atMercy |> List.filter isSpokenOf)
        @ (there |> List.filter (fun person -> isAnybody || isMeant false words person))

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

/// What a sure answer makes of one person; not sure, the Resolver's answer stands. `before`: the world as the page
/// began; `after`: as it leaves it. `told`: the line, the acts and the beat, which may name who takes them over. `isThere`: on a
/// page that travels, it happened where the party has come to (`Escorted.leftThere`).
let events
    (before: World)
    (after: World)
    (told: string)
    (isThere: bool)
    (who: CharacterId)
    (state: State option)
    : Event list =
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

        let left = if isThere then there else here

        let isBound, place =
            match state with
            | State.With -> true, there
            | State.Left -> true, left
            | State.Free
            | State.Handed when not isLed -> false, person.Location
            // Whoever takes them over is where it happens.
            | State.Handed when isKeeperAt there <> isKeeperAt here -> false, (if isKeeperAt there then there else here)
            | State.Free
            | State.Handed -> false, left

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

/// What a journey over a road, whose page takes the place of this one, keeps of the prisoners. What was to happen where it
/// ends does not: the road may stop them first. An enemy tied up in his sleep is none on his feet. `after`: the world as the answer leaves it; `events`: the answer's.
let beforeRoad (after: World) (events: Event list) : Event list =
    let isThere who = after.Characters[who].Location = after.PartyLocation

    events
    |> List.filter (function
        | BoundSet(who, isBound) -> isBound || not (isThere who)
        | WaitSet(who, Some _)
        | TagSet(EntityRef.Character who, "prisoner") -> not (isThere who)
        | WaitSet(_, None)
        // For an enemy who was wrestled down and tied (`Rulings.tiedXp`).
        | XpGained _
        | FoesPaid _ -> true
        | AttitudeChanged(who, Indifferent) -> World.isBound after after.Characters[who]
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

/// Does a companion or a friend of the party keep watch at this place?
let private isWatched (world: World) (place: LocationId) =
    world.Characters.Values
    |> Seq.exists (fun other ->
        other.Location = place
        && (other.Joined.IsSome || other.Attitude = Friendly)
        && Sheet.canAct other
        && not (Sheet.held other))

/// The prisoners who were left at `place` and are gone when the party, on its way from where it is, comes there: too long
/// alone, not needed, not watched, and with another way to go.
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
              && not (isNeeded world person || isWatched world place)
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
