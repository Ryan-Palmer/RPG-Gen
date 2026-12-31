/// Game time: expiries, passing time, conditions and their spans, the end of a fight, and a page's time.
module RPGGen.Core.Clock

/// What is over in a world whose clock has moved: conditions whose minute has come and that nothing else keeps
/// (`Spellcasting.stands`), Concentration spells whose duration is up, with what they held (#24), and class features
/// (#27).
let private expiries (world: World) =
    let timed =
        [ for character in world.Characters.Values do
              for KeyValue(condition, until) in character.Conditions do
                  if until.IsSome then
                      { Bearer = character.Id
                        Effect = condition } ]

    let conditions = Spellcasting.ended world timed

    let spells =
        world.Characters.Values
        |> Seq.toList
        |> List.filter (fun character ->
            character.Concentration |> Option.bind _.Until |> Option.exists (fun until -> until <= world.Clock))
        |> List.map (fun character -> character, "its duration ended")
        |> Spellcasting.endConcentrations (Evolve.fold world conditions)

    conditions @ spells @ ClassFeatures.expiries world (World.minutes world.Clock)

/// Move the clock on by `seconds`: whole minutes as TimeAdvanced, the rest as SecondsPassed, then the conditions
/// whose time is up at the minute the clock reaches.
let passTime (world: World) (seconds: int) =
    let minutes, rest = seconds / 60, seconds % 60

    let passed =
        [ if minutes > 0 then
              TimeAdvanced minutes
          if rest > 0 then
              SecondsPassed rest ]

    passed @ expiries (Evolve.fold world passed)

let advanceTime (world: World) (minutes: int) = passTime world (minutes * 60)

/// The condition a round timer that is up ends, unless something else keeps it.
let timerEnd (world: World) (timer: RoundTimer) =
    Spellcasting.ended
        (Evolve.evolve world (RoundTimerCleared(timer.Who, timer.Condition)))
        [ { Bearer = timer.Who
            Effect = timer.Condition } ]

/// The events that end a fight (#142, docs/design/conditions.md §3). The rounds played reach the clock, 6 seconds
/// each (minute expiries that are due end); a round timer due at this round's end ends its condition, unless a spell
/// still holds it; every other timer becomes a minute expiry, counted from the minute the clock has reached (rounded
/// up, so never early) with the rounds left rounded up to minutes (`ConditionTimed`: the condition is not new; nothing
/// is recorded for one the character no longer has). A weapon that a hero threw or laid down is theirs again if the party holds
/// the field (`Throws.regained`, #535). A downed character's Unconscious and Prone stay as they are (healing ends them, as in `expiries`). Then `FightEnded`.
let endFight (world: World) (ending: FightEnd) =
    match world.Combat with
    | None -> [ FightEnded ending ]
    | Some combat ->
        let time = passTime world (World.secondsPerRound * combat.Round)
        let after = Evolve.fold world time
        let reached = World.minutes after.Clock + (if after.Seconds > 0 then 1 else 0)

        let carried =
            [ for timer in combat.Timers do
                  let left = timer.EndsAfterRound - combat.Round

                  let there =
                      after.Characters.TryFind timer.Who
                      |> Option.exists (fun character ->
                          character.Conditions.ContainsKey timer.Condition
                          && not ((timer.Condition = Unconscious || timer.Condition = Prone) && character.Life = Down))

                  if left <= 0 then
                      yield! timerEnd after timer
                  elif there then
                      ConditionTimed(timer.Who, timer.Condition, GameTime(reached + (left + 9) / 10)) ]

        time @ carried @ Throws.regained after ending @ [ FightEnded ending ]

/// How long a condition lasts when the model gives no minutes (#138, docs/design/conditions.md §2): the SRD 5.2.1's
/// most common figure for it. None: no clock (Petrified lasts until magic removes it; Prone ends on the next act,
/// #87).
let private conditionSpan (condition: Condition) =
    match condition with
    | Prone
    | Petrified -> None
    // "until the end of its next turn" (Sleep's first save, Stunning Strike): momentary.
    | Incapacitated
    | Stunned -> Some(Spells.Rounds 1)
    // Charm Person and Invisibility last an hour; "the Poisoned condition for 1 hour" (Potion of Poison, poisons).
    | Charmed
    | Invisible
    | Poisoned -> Some(Spells.Hours 1)
    // "for 1 minute" (Blindness/Deafness, Fear, Hold Person, Sleep, Entangle). For Grappled and Restrained the minute
    // is the backstop behind the escape check (`breakFree`): ten tries, one a round.
    | Blinded
    | Deafened
    | Frightened
    | Grappled
    | Paralyzed
    | Restrained
    | Unconscious -> Some(Spells.Minutes 1)

/// The most minutes a condition given outside a fight can last (#277, docs/design/conditions.md §8); None: as long as
/// the model says. Frightened: the SRD's usual minute.
let private longestMinutes (condition: Condition) =
    match condition with
    | Frightened -> Some 1
    | _ -> None

/// The events of the Resolver's AddCondition (#138, docs/design/conditions.md §2): every condition gets an end that
/// code owns. Positive minutes are kept; with none (null, 0 or less) the condition lasts its `conditionSpan`. In a
/// fight the duration is a round timer (§8.3, #103: 10 rounds a minute, ending after round `current + rounds`, with
/// no minute expiry while it runs; `endFight` carries it to the clock); outside one a minute expiry, rounded up part
/// way through a minute so it never ends early (#1), and no longer than `longestMinutes`. A re-add never shortens a
/// condition or removes its expiry: in a fight it keeps the later end, outside one the end it has (#277). One a
/// Concentration spell holds stays the spell's. Without a clock: Prone (it ends on
/// the next act, #87; its minutes are ignored, #5), Petrified, and a downed character's Unconscious and Prone (#82,
/// #94: healing ends those, so a timed one is accepted with no expiry rather than refused).
let addCondition (world: World) (character: Character) (condition: Condition) (minutes: int option) =
    let id = character.Id
    let downed = (condition = Unconscious || condition = Prone) && character.Life = Down
    let running = character.Conditions.TryFind condition

    let span =
        match minutes with
        | Some given when given > 0 && condition <> Prone -> Some(Spells.Minutes given)
        | _ -> conditionSpan condition

    let timer =
        world.Combat
        |> Option.bind (fun combat ->
            combat.Timers |> List.tryFind (fun timer -> timer.Who = id && timer.Condition = condition))

    let spellHeld =
        let hold = { Bearer = id; Effect = condition }

        Spellcasting.heldBySpell world hold && not (Spellcasting.hasOwnClock world hold)

    let events =
        match span, world.Combat with
        // The party's ropes have no clock (docs/design/bound.md).
        | _ when condition = Restrained && World.isBound world character -> []
        | _ when downed -> [ ConditionAdded(id, condition, None) ]
        | None, _ -> [ ConditionAdded(id, condition, None) ]
        | Some _, _ when spellHeld -> []
        | Some span, Some combat ->
            let ends = combat.Round + Spellcasting.roundsOf span

            match running, timer with
            | Some _, Some current when current.EndsAfterRound >= ends -> []
            // A minute expiry from before the fight that is the later end stays.
            | Some(Some(GameTime at)), None when at >= World.startMinute world + Spellcasting.minutesOf span -> []
            | _ ->
                [ ConditionAdded(id, condition, None)
                  RoundTimerSet
                      { Who = id
                        Condition = condition
                        EndsAfterRound = ends } ]
        | Some span, None ->
            match running with
            | Some(Some _) -> []
            | _ ->
                let given = Spellcasting.minutesOf span
                let minutes = longestMinutes condition |> Option.fold min given
                [ ConditionAdded(id, condition, Some(GameTime(World.startMinute world + minutes))) ]

    events
    // SRD 5.2.1 Unconscious: "You have the Incapacitated and Prone conditions"; Prone stays after (#88).
    @ [ if condition = Unconscious && character.Conditions.TryFind Prone <> Some None then
            ConditionAdded(id, Prone, None) ]

/// The escape check (#138, docs/design/conditions.md §4). SRD 5.2.1 "Ending a Grapple": "A Grappled creature can use
/// its action to make a Strength (Athletics) or Dexterity (Acrobatics) check against the grapple's escape DC, ending
/// the condition on itself on a success"; nets and the spells that restrain say the same of Restrained. A Grappled
/// or Restrained character who succeeds on their own Strength or Dexterity check is free of both. The DC is the
/// check's own (the Interpreter's pick): code does not know what holds them.
let breakFree (actor: Character) (roll: RollResult) =
    match roll with
    | Checked(who,
              (SkillCheck Athletics | SkillCheck Acrobatics | AbilityCheck Strength | AbilityCheck Dexterity),
              _,
              _,
              true) when who = actor.Id ->
        [ for condition in [ Grappled; Restrained ] do
              if actor.Conditions.ContainsKey condition then
                  ConditionRemoved(actor.Id, condition) ]
    | _ -> []

/// The longest a page may take: 30 days (as AdvanceTime).
let longestPageMinutes = 60 * 24 * 30

/// The shortest: one 6-second round, so every page moves the clock a little (#1).
let shortestPageSeconds = 6

/// A page's time in seconds, clamped rather than refused: Moments 6 to 59 seconds, Minutes and Hours at least one
/// and at most 30 days, Travel worked out from the miles, pace and terrain (`Srd.travelMinutes`), at least 6 seconds.
let secondsOf (time: TimePassed) =
    let minutes count = max 1 (min longestPageMinutes count) * 60

    match time with
    | Moments seconds -> max shortestPageSeconds (min 59 seconds)
    | Minutes count -> minutes count
    | Hours count -> minutes (max 1 (min (longestPageMinutes / 60) count) * 60)
    | Travel(miles, pace, terrain) ->
        let journey = Srd.travelMinutes (min 1000 miles) pace terrain
        max shortestPageSeconds (min longestPageMinutes journey * 60)

/// The Resolver's time without the minutes that these events have passed already: it counts a ritual's ten too.
let beside (events: Event list) (time: TimePassed) =
    let passed =
        events
        |> List.sumBy (function
            | TimeAdvanced minutes -> minutes
            | _ -> 0)

    match time with
    | Minutes count when passed > 0 && count > passed -> Minutes(count - passed)
    | Minutes _ when passed > 0 -> Moments shortestPageSeconds
    | time -> time

/// The time a page takes (#1, like a tabletop DM): the Resolver's pick, in seconds by `secondsOf`. Nothing on a page
/// with a rest (the rest already moved the clock) or in a fight (rounds keep the time there, docs/combat-rounds.md
/// §8.3).
let pageTime (world: World) (rested: bool) (time: TimePassed) =
    if rested || world.Combat.IsSome then [] else passTime world (secondsOf time)
