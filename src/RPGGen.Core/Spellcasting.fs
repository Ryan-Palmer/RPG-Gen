/// Spellcasting rules beyond a single cast (#24, SRD 5.2.1): spell slots from the class tables, the spells code
/// prepares, and Concentration. Casting itself is `Decide.cast`.
module RPGGen.Core.Spellcasting

/// The Resource holding a caster's slots of one spell level.
let slotPool (level: int) = $"spell-slots-{level}"

/// The Resource holding a Warlock's Pact Magic slots (all of one level, `pactSlotLevel`).
let pactPool = "pact-slots"

let private atLevel (table: 'row list) (level: int) = table[max 1 (min 20 level) - 1]

/// The level of a Warlock's pact slots at a character level (Warlock table).
let pactSlotLevel (level: int) = snd (atLevel Spells.pactSlots level)

/// The spell-slot pools of a class at a level, full. Slots come back on a Long Rest; Pact Magic slots on a Short or
/// Long Rest. Empty for a class that casts no spells.
let pools (classKey: string) (level: int) : Map<string, Resource> =
    match Spells.tryCasting classKey with
    | None -> Map.empty
    | Some entry ->
        match entry.Kind with
        | Spells.PactCaster ->
            let slots, _ = atLevel Spells.pactSlots level

            Map.ofList
                [ pactPool,
                  { Current = slots
                    Max = slots
                    Recharge = OnShortRest } ]
        | Spells.FullCaster
        | Spells.HalfCaster ->
            atLevel (if entry.Kind = Spells.FullCaster then Spells.fullSlots else Spells.halfSlots) level
            |> List.mapi (fun index count ->
                slotPool (index + 1),
                { Current = count
                  Max = count
                  Recharge = OnLongRest })
            |> Map.ofList

/// The highest spell level a class has slots for at a level (0: none).
let highestSlot (classKey: string) (level: int) =
    match Spells.tryCasting classKey with
    | None -> 0
    | Some entry ->
        match entry.Kind with
        | Spells.PactCaster -> pactSlotLevel level
        | Spells.FullCaster -> (atLevel Spells.fullSlots level).Length
        | Spells.HalfCaster -> (atLevel Spells.halfSlots level).Length

/// The spells code prepares for a class at a level: as many of the class's picks (Spells.picks) as the table gives
/// cantrips and prepared spells, levelled spells only of levels it has slots for. None for a class with no spells.
let prepared (classKey: string) (level: int) : Set<string> option =
    Spells.tryCasting classKey
    |> Option.map (fun entry ->
        let cantrips, levelled = Spells.picks |> Map.tryFind classKey |> Option.defaultValue ([], [])
        let highest = highestSlot classKey level

        let eligible =
            levelled
            |> List.filter (fun key ->
                Spells.tryFind key |> Option.exists (fun spell -> spell.Level >= 1 && spell.Level <= highest))

        Set.ofList (
            List.truncate (atLevel entry.Cantrips level) cantrips
            @ List.truncate (atLevel entry.Prepared level) eligible
        ))

/// What reaching `level` changes for a caster: each slot pool whose size changes (new slots arrive unspent; a pool
/// the sheet lacks, as in a log written before #24, arrives full), and the spells code prepares, added to those
/// already known.
let levelUp (character: Character) (level: int) : Event list =
    match character.Class with
    | None -> []
    | Some classKey ->
        [ for KeyValue(name, pool) in pools classKey level do
              match character.Resources.TryFind name with
              | Some existing when existing.Max = pool.Max -> ()
              | Some existing ->
                  ResourceGranted(
                      character.Id,
                      name,
                      { pool with
                          Current = max 0 (min pool.Max (existing.Current + pool.Max - existing.Max)) }
                  )
              | None -> ResourceGranted(character.Id, name, pool)
          match prepared classKey level with
          | Some picked ->
              let known = character.Spells |> Option.defaultValue Set.empty |> Set.union picked

              if character.Spells <> Some known then
                  SpellsSet(character.Id, known)
          | None -> () ]

// ---------- Concentration (SRD 5.2.1 Rules Glossary) ----------

/// Whole minutes of game time a span covers (a round is 6 seconds; any part of a minute counts as one).
let minutesOf (span: Spells.Span) =
    match span with
    | Spells.Rounds rounds -> max 1 ((rounds + 9) / 10)
    | Spells.Minutes minutes -> minutes
    | Spells.Hours hours -> 60 * hours
    | Spells.Days days -> 1440 * days

/// Rounds a span covers in a fight (10 a minute).
let roundsOf (span: Spells.Span) =
    match span with
    | Spells.Rounds rounds -> rounds
    | other -> 10 * minutesOf other

/// When a duration cast now runs out; None for an instant or a spell lasting until dispelled.
let until (world: World) (duration: Spells.Duration) =
    match duration with
    | Spells.For span -> Some(GameTime(World.minutes world.Clock + minutesOf span))
    | Spells.Instantaneous
    | Spells.UntilDispelled -> None

/// In a fight, the round after which a duration cast now is up (the clock does not move during rounds); None outside
/// a fight, or for an instant or a spell lasting until dispelled.
let untilRound (world: World) (duration: Spells.Duration) =
    match world.Combat, duration with
    | Some combat, Spells.For span -> Some(combat.Round + roundsOf span)
    | _ -> None

/// The events that end a character's Concentration: the end, then each condition it held that is still there. A
/// downed bearer keeps Prone and Unconscious (they are the downed state's, #94).
let endConcentration (world: World) (character: Character) (reason: string) =
    match character.Concentration with
    | None -> []
    | Some held ->
        [ ConcentrationEnded(character.Id, held.Spell, reason)
          for hold in held.Holds |> List.distinct do
              match world.Characters.TryFind hold.Bearer with
              | Some bearer when
                  bearer.Conditions.ContainsKey hold.Effect
                  && not (bearer.Life = Down && (hold.Effect = Prone || hold.Effect = Unconscious))
                  ->
                  ConditionRemoved(hold.Bearer, hold.Effect)
              | _ -> () ]

/// SRD 5.2.1: "Your Concentration ends if you have the Incapacitated condition or you die." Every concentrating
/// character who can no longer act (down, dead, or with a condition that incapacitates) loses it.
let private lapse (world: World) (character: Character) =
    if character.Concentration.IsSome && not (Sheet.canAct character) then
        let reason =
            match character.Life with
            | Dead -> "died"
            | Down -> "fell"
            | Alive -> "was incapacitated"

        endConcentration world character reason
    else
        []

let lapses (world: World) = world.Characters.Values |> Seq.toList |> List.collect (lapse world)

/// Concentration on damage: a Constitution save, "DC equals 10 or half the damage taken (round down), whichever
/// number is higher, up to a maximum DC of 30". `world` is the world after the damage. Dice are drawn only for a
/// concentrating character who took damage and can still act, so no other roll moves. Returns the save, if one was
/// rolled, and the events (the Concentration ending, if it does).
let concentrationSave (rng: Rng) (world: World) (who: CharacterId) (amount: int) : RollResult option * Event list =
    match world.Characters.TryFind who with
    | Some character when character.Concentration.IsSome ->
        if not (Sheet.canAct character) then
            None, lapse world character
        elif amount > 0 then
            let dc = min 30 (max 10 (amount / 2))

            match Checks.checkDc rng world character (SavingThrow Constitution) dc Normal with
            | Checked(_, _, _, roll, false) as save ->
                Some save, endConcentration world character $"failed a DC {dc} Constitution save ({roll.Total})"
            | save -> Some save, []
        else
            None, []
    | _ -> None, []
