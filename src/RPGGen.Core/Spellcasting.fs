/// Spellcasting rules beyond a single cast (#24, SRD 5.2.1): spell slots from the class tables, the spells code
/// prepares, and Concentration. Casting itself is `CastSpell.cast`.
module RPGGen.Core.Spellcasting

open System
open System.Text.RegularExpressions

/// The Resource holding a caster's slots of one spell level.
let slotPool (level: int) = $"spell-slots-{level}"

/// The Resource holding a Warlock's Pact Magic slots (all of one level, `pactSlotLevel`).
let pactPool = Sheet.pactPool

/// Whether a Resource holds spell slots.
let isSlotPool = Sheet.isSlotPool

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
/// cantrips and prepared spells, levelled spells only of levels it has slots for, and on top of that number the spells
/// the class always has prepared (Spells.alwaysPrepared, #404). None for a class with no spells.
let prepared (classKey: string) (level: int) : Set<string> option =
    Spells.tryCasting classKey
    |> Option.map (fun entry ->
        let cantrips, levelled = Spells.picks |> Map.tryFind classKey |> Option.defaultValue ([], [])
        let highest = highestSlot classKey level

        let always =
            Spells.alwaysPrepared
            |> Map.tryFind classKey
            |> Option.defaultValue []
            |> List.filter (fun (from, _) -> from <= level)
            |> List.map snd

        let eligible =
            levelled
            |> List.filter (fun key ->
                Spells.tryFind key |> Option.exists (fun spell -> spell.Level >= 1 && spell.Level <= highest))

        Set.ofList (
            List.truncate (atLevel entry.Cantrips level) cantrips
            @ List.truncate (atLevel entry.Prepared level) eligible
            @ always
        ))

/// Each pool whose size changes, unless `same` says it does not: new uses arrive unspent, and a pool the sheet lacks full.
let resized (same: Resource -> Resource -> bool) (character: Character) (pools: Map<string, Resource>) : Event list =
    [ for KeyValue(name, pool) in pools do
          match character.Resources.TryFind name with
          | Some existing when same existing pool -> ()
          | Some existing ->
              ResourceGranted(
                  character.Id,
                  name,
                  { pool with
                      Current = max 0 (min pool.Max (existing.Current + pool.Max - existing.Max)) }
              )
          | None -> ResourceGranted(character.Id, name, pool) ]

/// The spells code prepares for this class at `level` that the character does not know yet, added to those they do; no
/// event when none is missing.
let private learn (character: Character) (classKey: string) (level: int) =
    [ match prepared classKey level with
      | Some picked ->
          let known = character.Spells |> Option.defaultValue Set.empty |> Set.union picked

          if character.Spells <> Some known then
              SpellsSet(character.Id, known)
      | None -> () ]

/// A Long Rest is when most casters may prepare their spells anew. Here it gives a hero from an older story the spells
/// that code prepares today and they lack (#404). One from before spells (#24) has no slots either: a level gives both.
let prepareAnew (character: Character) =
    match character.Class, character.Spells with
    | Some classKey, Some _ -> learn character classKey character.Level
    | _ -> []

/// What reaching `level` changes for a caster: each slot pool whose size changes (new slots arrive unspent; a pool
/// the sheet lacks, as in a log written before #24, arrives full), and the spells code prepares, added to those
/// already known.
let levelUp (character: Character) (level: int) : Event list =
    match character.Class with
    | None -> []
    | Some classKey ->
        [ yield! resized (fun existing pool -> existing.Max = pool.Max) character (pools classKey level)
          yield! learn character classKey level ]

// ---------- Concentration (SRD 5.2.1 Rules Glossary) ----------

/// Whole minutes of game time a span covers (a round is 6 seconds; any part of a minute counts as one).
let minutesOf (span: Spells.Span) =
    match span with
    | Spells.Rounds rounds -> max 1 ((rounds + 9) / 10)
    | Spells.Minutes minutes -> minutes
    | Spells.Hours hours -> 60 * hours
    | Spells.Days days -> 1440 * days

/// The minutes that what lasts a minute holds when it is made ready outside a fight: a page's clock is coarse, and the fight
/// that it is meant for comes with the next page or the one after (docs/rules-cuts.md).
let readied (world: World) (minutes: int) = if minutes = 1 && world.Combat.IsNone then 10 else minutes

/// Rounds a span covers in a fight (10 a minute).
let roundsOf (span: Spells.Span) =
    match span with
    | Spells.Rounds rounds -> rounds
    | other -> 10 * minutesOf other

/// When a duration cast now runs out; None for an instant or a spell lasting until dispelled. Counted from
/// `World.startMinute`: part way through a minute, or rounds into a fight, it rounds up and never ends early (#142).
let until (world: World) (duration: Spells.Duration) =
    match duration with
    | Spells.For span -> Some(GameTime(World.startMinute world + minutesOf span))
    | Spells.Instantaneous
    | Spells.UntilDispelled -> None

/// In a fight, the round after which a duration cast now is up (the clock does not move during rounds); None outside
/// a fight, or for an instant or a spell lasting until dispelled.
let untilRound (world: World) (duration: Spells.Duration) =
    match world.Combat, duration with
    | Some combat, Spells.For span -> Some(combat.Round + roundsOf span)
    | _ -> None

/// Does someone's Concentration hold this condition?
let heldBySpell (world: World) (hold: HeldCondition) =
    world.Characters.Values
    |> Seq.exists (fun caster -> caster.Concentration |> Option.exists (fun held -> held.Holds |> List.contains hold))

/// Does this condition have time left of its own: a round timer, or a minute the clock has not reached?
let hasOwnClock (world: World) (hold: HeldCondition) =
    let timer =
        world.Combat
        |> Option.exists (fun combat ->
            combat.Timers |> List.exists (fun timer -> timer.Who = hold.Bearer && timer.Condition = hold.Effect))

    let minute =
        world.Characters.TryFind hold.Bearer
        |> Option.bind (fun bearer -> bearer.Conditions.TryFind hold.Effect |> Option.flatten)
        |> Option.exists (fun until -> until > world.Clock)

    timer || minute

/// Something still keeps this condition there (#344): a spell, a clock of its own, or the downed state, whose Prone
/// and Unconscious only healing ends (#82, #94).
let stands (world: World) (hold: HeldCondition) =
    let downed =
        (hold.Effect = Prone || hold.Effect = Unconscious)
        && world.Characters.TryFind hold.Bearer |> Option.exists (fun bearer -> bearer.Life = Down)

    downed || heldBySpell world hold || hasOwnClock world hold

/// The end of these conditions, for those that are there and that nothing keeps. `world` is the world after a spell or
/// a clock let them go.
let ended (world: World) (released: HeldCondition list) =
    [ for hold in List.distinct released do
          let there = world.Characters.TryFind hold.Bearer |> Option.exists _.Conditions.ContainsKey(hold.Effect)

          if there && not (stands world hold) then
              ConditionRemoved(hold.Bearer, hold.Effect) ]

/// The events that end a character's Concentration: the end, then each condition it held that nothing else keeps.
let endConcentration (world: World) (character: Character) (reason: string) =
    match character.Concentration with
    | None -> []
    | Some held ->
        let over = ConcentrationEnded(character.Id, held.Spell, reason)
        over :: ended (Evolve.evolve world over) held.Holds

/// End several characters' Concentration, one after another, each in the world the last one left: a condition two of
/// them held goes with the second (#344).
let endConcentrations (world: World) (ending: (Character * string) list) =
    ending
    |> List.fold
        (fun (world, events) (character, reason) ->
            let ending = endConcentration world character reason
            Evolve.fold world ending, events @ ending)
        (world, [])
    |> snd

/// A hit by a caster who holds Hex or Hunter's Mark (#610): "an extra 1d6" of damage on the creature under it, doubled on a
/// Critical Hit. When nobody who bears the mark still stands here it moves to the one hit; its Bonus Action is not counted.
let marked (rng: Rng) (world: World) (attacker: Character) (target: Character) (critical: bool) =
    match attacker.Concentration with
    | Some({ Spell = "hex" | "hunters-mark" } as held) ->
        let mark = Spelled(held.Spell, attacker.Id)

        let stands =
            World.present world |> List.exists (fun other -> other.Life = Alive && Active.has mark other)

        if Active.has mark target || not stands then
            let dice = Dice.d (if critical then 2 else 1) 6
            let faces, more = Rng.roll rng dice

            [ more, (if held.Spell = "hex" then Necrotic else Force) ],
            [ if not (Active.has mark target) then
                  for other in world.Characters.Values do
                      if Active.has mark other then
                          FeatureEnded(other.Id, mark, "it moved")

                  FeatureStarted(
                      target.Id,
                      { Feature = mark
                        Ends = held.Until
                        EndsAfterRound = held.EndsAfterRound }
                  ) ],
            [ Dice.keptFrom (if held.Spell = "hex" then "Hex" else "Hunter's Mark") dice faces ]
        else
            [], [], []
    | _ -> [], [], []

/// What ends when this character attacks, does harm or casts a spell: Sanctuary on them, and the Invisibility that hides them.
/// The Concentration goes with the last one it hides.
let unwarded (world: World) (id: CharacterId) =
    let sanctuary =
        world.Characters.TryFind id
        |> Option.map Active.all
        |> Option.defaultValue []
        |> List.choose (fun held ->
            match held.Feature with
            | Spelled("sanctuary", _) -> Some(FeatureEnded(id, held.Feature, "they acted"))
            | _ -> None)

    let unseen (hold: HeldCondition) =
        hold.Effect = Invisible
        && world.Characters.TryFind hold.Bearer |> Option.exists _.Conditions.ContainsKey(Invisible)

    let hiding =
        [ for caster in world.Characters.Values do
              match caster.Concentration with
              | Some { Spell = "invisibility"
                       Holds = holds } when holds |> List.exists (fun hold -> hold.Bearer = id && unseen hold) ->
                  caster, holds |> List.exists (fun hold -> hold.Bearer <> id && unseen hold)
              | _ -> () ]

    match hiding |> List.partition snd with
    | [], [] -> sanctuary
    | [], over -> sanctuary @ endConcentrations world (over |> List.map (fun (caster, _) -> caster, "they acted"))
    | _ -> sanctuary @ [ ConditionRemoved(id, Invisible) ]

/// SRD 5.2.1: "Your Concentration ends if you have the Incapacitated condition or you die." Every concentrating
/// character who can no longer act (down, dead, or with a condition that incapacitates) loses it.
let private lapsing (character: Character) =
    if character.Concentration.IsSome && not (Sheet.canAct character) then
        match character.Life with
        | Dead -> Some(character, "died")
        | Down -> Some(character, "fell")
        | Alive -> Some(character, "was incapacitated")
    else
        None

let lapses (world: World) = world.Characters.Values |> Seq.toList |> List.choose lapsing |> endConcentrations world

/// Concentration on damage: a Constitution save, "DC equals 10 or half the damage taken (round down), whichever
/// number is higher, up to a maximum DC of 30". `world` is the world after the damage. Dice are drawn only for a
/// concentrating character who took damage and can still act, so no other roll moves. The save, if one was
/// rolled, and the Concentration ending, if it does.
let concentrationSave (rng: Rng) (world: World) (who: CharacterId) (amount: int) : Event list =
    match world.Characters.TryFind who with
    | Some({ Concentration = Some concentration } as character) ->
        if not (Sheet.canAct character) then
            lapsing character |> Option.toList |> endConcentrations world
        elif amount > 0 then
            let dc = min 30 (max 10 (amount / 2))

            match Checks.checkDc rng world character (SavingThrow Constitution) dc Normal with
            | Checked(_, _, _, roll, held) ->
                ConcentrationTried(who, concentration.Spell, dc, roll, held)
                :: (if held then
                        []
                    else
                        endConcentration world character $"failed a DC {dc} Constitution save ({roll.Total})")
            | _ -> []
        else
            []
    | _ -> []

let private refusing =
    Regex(@"\b(?:not|never|cannot|before|unless|until|if|without)\b|n't\b", RegexOptions.IgnoreCase)

/// Spells whose name is also an everyday word: only "the Silence spell" lets one go.
let private everydayHolds =
    set [ "darkness"; "entangle"; "fear"; "fly"; "heroism"; "silence"; "sleep"; "web" ]

/// The spells that the player's own words let go (evening4, find 13): "Corin lets the laughter go", "Cora drops the spell". SRD
/// 5.2.1: "You can end Concentration at any time (no action required)". The words must have the caster do it, and say the
/// spell's name, "the spell" or their concentration; the last word of the name counts only in "lets the laughter go".
/// "I" is the one hero whose spell the words can mean, and nobody when two could be meant.
/// `before`: the world before the page; a spell that the page itself replaced or broke is gone from `world` already.
let letGo (before: World) (world: World) (input: string) : Event list =
    let isLetGo (whoever: string) (spell: Spells.SpellData) =
        let name = spell.Name.ToLowerInvariant()
        let isEveryday = everydayHolds.Contains spell.Key
        let named = if isEveryday then $"{Regex.Escape name} spell" else Regex.Escape name + "(?: spell)?"
        let it = $@"(?:(?:the|h(?:is|er)|their|my)\s+)?(?:{named}|spell|concentration)"
        let last = if isEveryday then named else Regex.Escape(name.Split ' ' |> Array.last)

        let pattern =
            // Who does it, and nobody else between: "Cora steps back and drops ...", not "Cora shouts, and the hag then drops ...".
            $@"\b(?:{whoever})\b(?:[^.;!?]*(?:,|\band)|(?:(?!\band\b)[^.,;!?])*\bthen)?(?:\s+(?:then|now|\w+ly))*\s+"
            + $@"(?:lets?\s+(?:go\s+of\s+{it}|(?:{it}|(?:the|that)\s+{last})\s+(?:go|end|drop|fade|lapse)(?!\s+(?:on|out|off)\b))"
            + $@"|stops?\s+concentrating\s+on\s+{it}|(?:drop|end|stop|dismisse?|cease)s?\s+{it})"
            // Not "stops the spell the hag is weaving".
            + @"(?=\s*(?:$|[.,;:!?]|(?:and|on|from|as|so|at|to|now|then)\b))"

        (Cues.outsideQuotes (Text.straighten input)).Split([| '.'; '!'; '?'; ';' |])
        |> Array.exists (fun sentence ->
            let found = Regex.Match(sentence, pattern, RegexOptions.IgnoreCase)
            found.Success && not (refusing.IsMatch(sentence.Substring(0, found.Index + found.Length))))

    let holders =
        before.Party
        |> List.choose before.Characters.TryFind
        |> List.choose (fun caster ->
            caster.Concentration
            |> Option.filter (fun held ->
                (world.Characters.TryFind caster.Id |> Option.bind _.Concentration) = Some held)
            |> Option.bind (fun held -> Spells.tryFind held.Spell)
            |> Option.map (fun spell -> caster, spell))

    // A name that two people share is nobody's: "Mara Quillon" is not Pell Quillon.
    let named (caster: Character, spell) =
        let others =
            before.Characters.Values
            |> Seq.filter (fun other -> other.Id <> caster.Id)
            |> Seq.collect (_.Name >> Cues.namingWords)
            |> Set.ofSeq

        let own = Cues.namingWords caster.Name |> List.filter (others.Contains >> not)
        isLetGo (caster.Name :: own |> List.map Regex.Escape |> String.concat "|") spell

    let freed =
        match holders |> List.filter named, holders |> List.filter (snd >> isLetGo "I") with
        | [], [ one ] -> [ one ]
        | named, _ -> named

    freed |> List.map fst |> List.map (fun caster -> caster, "let it go") |> endConcentrations world

/// A spell a character can cast without preparing it: a class feature's free cast (Favored Enemy's Hunter's Mark,
/// Paladin's Smite's Divine Smite): the pool that pays for it in place of a slot.
let featurePool (character: Character) (key: string) =
    (match key with
     | "hunters-mark" -> Some Features.FavoredEnemy
     | "divine-smite" -> Some Features.PaladinsSmite
     | _ -> None)
    |> Option.filter (Sheet.hasFeature character)
    |> Option.bind Features.poolName

/// Why the character cannot cast this spell at all, or None if they know it or code cannot tell (`CastSpell.cast`
/// checks slots, armour and targets later). A caster with no spell list (a log written before #24) is not checked.
let unknownReason (character: Character) (spell: Spells.SpellData) =
    let known = character.Spells |> Option.exists _.Contains(spell.Key)

    if known || (featurePool character spell.Key).IsSome then
        None
    else
        match Sheet.casting character, character.Spells with
        | None, _ -> Some $"{character.Name} casts no spells"
        | Some _, None -> None
        | Some entry, Some _ when spell.Level > highestSlot entry.Class character.Level ->
            Some $"{character.Name} cannot cast {spell.Name} yet (a level {spell.Level} spell)"
        | Some _, Some _ -> Some $"{character.Name} does not know {spell.Name}"

/// SRD spell names, longest first, so "Shield of Faith" wins over "Shield".
let private spellsByName = Spells.spells |> List.sortByDescending _.Name.Length

/// "cast" (or casts, casting) and an optional article just before a spell name. No possessive: "casts his shield
/// aside" is not the spell.
let private castCue =
    Regex(@"\bcast(?:s|ing)?\s+(?:(?:a|an|the)\s+)?", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The SRD spell whose name starts the text, as whole words.
let private spellAtStart (text: string) =
    spellsByName
    |> List.tryFind (fun spell ->
        text.StartsWith(spell.Name, StringComparison.OrdinalIgnoreCase)
        && (text.Length = spell.Name.Length || not (Char.IsLetter text[spell.Name.Length])))

/// The words that name a character: the id and each name word of 3+ letters, lower case.
let nameWords (character: Character) =
    (Id.character character.Id)
    :: (character.Name.ToLowerInvariant().Split(' ')
        |> Array.filter (fun word -> word.Length >= 3)
        |> List.ofArray)

/// Where the text first names the character, as a whole word; None if not.
let namedAt (character: Character) (text: string) =
    let lower = text.ToLowerInvariant()

    nameWords character
    |> List.choose (fun word ->
        let found = Regex.Match(lower, Cues.wordPattern word)

        if found.Success then Some found.Index else None)
    |> function
        | [] -> None
        | places -> Some(List.min places)

/// Words that can stand just before "cast" when a person casts: a pronoun, a joining word, an adverb in -ly.
/// Anything else is a thing casting ("Mira's lantern casts light"), not a spell.
let private beforeCast =
    set [ "i"; "he"; "she"; "they"; "we"; "you"; "and"; "then"; "to"; "also"; "now" ]

/// SRD spells whose names are plain words: "casts light", "casts fear" can be a figure of speech (#144).
let plainWordSpells = set [ "light"; "fear"; "darkness"; "silence"; "sleep"; "daylight" ]

/// Prepositions of place that turn a plain-word spell into a figure of speech: "casts light across the cave",
/// "casts fear into the wolf". Not "on", "at" or "upon": "casts Sleep on the goblins" is the spell.
let private placeWords = set [ "across"; "into"; "over"; "around"; "through"; "throughout"; "along" ]

/// Things that cast light without a spell.
let private lightSources = Cues.wholeWords [ "lanterns?"; "torch(?:es)?"; "lamps?"; "candles?" ]

/// A plain-word spell name used as a figure of speech (#144): followed by a preposition of place, or Light in a
/// sentence that names a light source.
let private figureOfSpeech (spell: Spells.SpellData) (sentence: string) (after: string) =
    let name = spell.Name.ToLowerInvariant()

    let nextWord =
        Regex.Match(after.Substring(spell.Name.Length).ToLowerInvariant(), "^\s*([a-z]+)")
        |> fun found -> if found.Success then Some found.Groups[1].Value else None

    plainWordSpells.Contains name
    && (nextWord |> Option.exists placeWords.Contains || (name = "light" && lightSources.IsMatch sentence))

/// The player's own sentences: quoted lines are left out.
let sentences (text: string) = (Cues.outsideQuotes text).Split([| '.'; '!'; '?'; ';' |]) |> List.ofArray

/// The only party member with an action, if there is just one.
let soleActor (world: World) (actors: CharacterId list) =
    match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
    | [ actor ] -> world.Characters.TryFind actor
    | _ -> None

/// Each cast of an SRD spell by its full name in the text, outside quotes: the words before it in its sentence, and the
/// spell. Not a plain-word spell used as a figure of speech ("casts fear into the wolf", #144).
let private castsIn (text: string) =
    [ for sentence in sentences text do
          for cue in castCue.Matches sentence do
              let after = sentence.Substring(cue.Index + cue.Length)

              match spellAtStart after with
              | Some spell when not (figureOfSpeech spell sentence after) -> sentence.Substring(0, cue.Index), spell
              | _ -> () ]

/// The player's words cast an SRD spell, whoever casts it ("casts sanctuary on Fenn"). The no-magic question (#129)
/// is not asked then: an unknown spell is refused by `refuseUnknown` (or, with several members named and no act of theirs
/// plainly the cast, left to the Interpreter), and a known one rightly needs magic.
let namesACast (input: string) = not (castsIn input).IsEmpty

/// Each spell the player's words make a party member cast by its full name ("Ysolde casts sanctuary on Fenn"), with
/// its caster: the party member named in that sentence before "cast", or, if it names none there, the only party
/// member with an action. With several named, the ones whose own action is that cast ("Hilde moves up while Pip casts
/// light" is Pip's, #390). Left out (the Interpreter decides): a cast after a word that is not a person's ("the lantern
/// casts light"), any where a party member named before "cast" knows the spell ("Bram holds the door while Ysolde casts
/// bless"), and any where someone else here is named before it ("Mira asks Old Tam to cast cure wounds"). Quoted lines
/// are a character speaking, not the player's orders.
let private castsNamed (world: World) (input: string) (actions: PlannedAction list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let others =
        World.present world |> List.filter (fun character -> not (List.contains character.Id world.Party))

    let personWords = party |> List.collect nameWords |> Set.ofList

    let soleActor = soleActor world (actions |> List.map _.Actor)

    let casts (spell: Spells.SpellData) (character: Character) =
        actions
        |> List.exists (fun action ->
            action.Actor = character.Id
            && castsIn action.Intent
               |> List.exists (fun (before, cast) ->
                   cast.Key = spell.Key
                   // "Bram guards the door while Wren casts light" is not Bram's cast.
                   && party |> List.forall (fun other -> other.Id = character.Id || (namedAt other before).IsNone)))

    castsIn input
    |> List.collect (fun (before, spell) ->
        let byPerson =
            match Regex.Matches(before.ToLowerInvariant(), "[a-z0-9-]+") |> Seq.tryLast |> Option.map _.Value with
            | None -> true
            | Some word -> beforeCast.Contains word || personWords.Contains word || word.EndsWith "ly"

        let named = party |> List.filter (fun character -> (namedAt character before).IsSome)
        let someoneElse = others |> List.exists (fun character -> (namedAt character before).IsSome)
        let aKnower = named |> List.exists (fun character -> (unknownReason character spell).IsNone)

        let casters =
            match named with
            | _ when not byPerson || someoneElse || aKnower -> []
            | [] -> Option.toList soleActor
            | [ only ] -> [ only ]
            | several -> several |> List.filter (casts spell)

        casters |> List.map (fun caster -> caster, spell))

/// The actions with those of each actor in `refusals` made Impossible, for the first reason given for them. Acts already
/// Impossible keep their reason.
let refuse (refusals: (CharacterId * string) list) (actions: PlannedAction list) =
    let first = refusals |> List.rev |> Map.ofList

    actions
    |> List.map (fun action ->
        match first.TryFind action.Actor with
        | Some reason when not action.Kind.IsImpossible -> { action with Kind = Impossible reason }
        | _ -> action)

/// The spell check (#125): a party member the player's words make cast an SRD spell they do not know (a non-caster,
/// a spell above their slots, or one not prepared) has their actions refused, before the Interpreter's guess at a
/// roll counts. The Interpreter has no cast kind and turned such casts into Religion or Arcana checks (49% of the
/// adversarial set accepted, 10 Dec). Only "cast" followed by a spell's full name counts; anything else is left to
/// the Interpreter, and `CastSpell.cast` still checks slots and targets.
let refuseUnknown (world: World) (input: string) (actions: PlannedAction list) =
    let refusals =
        castsNamed world input actions
        |> List.choose (fun (caster, spell) ->
            unknownReason caster spell |> Option.map (fun reason -> caster.Id, reason))

    refuse refusals actions

/// Lower-case words, apostrophes dropped, one space apart and one at each end: " hunters mark ".
let private wordsOf (text: string) =
    " "
    + Regex.Replace((Text.straighten (text.ToLowerInvariant())).Replace("'", ""), "[^a-z]+", " ").Trim()
    + " "

/// The text names the spell as whole words, or as one run-together word ("firebolt"): "lightning bolt" does not name
/// Light.
let private names (text: string) (name: string) =
    let words = wordsOf text
    let named = wordsOf name
    words.Contains named || words.Contains(" " + named.Replace(" ", "") + " ")

/// The SRD spells the text names by their full names, longest first, a word in one name never counted for another:
/// "shield of faith" names Shield of Faith, not Shield (#162), "lightning bolt" names Lightning Bolt, not Light.
let namedSpells (text: string) =
    spellsByName
    |> List.fold
        (fun (words: string, found) spell ->
            let named = wordsOf spell.Name
            let together = " " + named.Trim().Replace(" ", "") + " "

            if words.Contains named || words.Contains together then
                words.Replace(named, " # ").Replace(together, " # "), spell.Key :: found
            else
                words, found)
        (wordsOf text, [])
    |> snd
    |> Set.ofList

/// Spells whose names are things people do or say every day (#404): the name alone offers no cast.
let everydayNames = set [ "entangle"; "heroism"; "speak-with-animals" ]

/// Words that ask for magic without naming a spell: "cast", "a spell", "a cantrip".
let private magicWords =
    Regex(@"\b(?:cast(?:s|ing)?|spells?|cantrips?)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// "While Bram holds the door, ...": what he does there is not the order that follows.
let private leadingClause =
    Regex(@"^\s*(?:while|as|when)\b[^,]*,", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Where somebody else starts to act, or nobody named: "Bram holds the door while the rest of us ...", "... and I ...".
/// Not "while casting" or "while he", which are still Bram.
let private nextDoer =
    Regex(
        @"\bwhile\s+(?!(?:he|she|they|his|her|their|\w+ing)\b)|\b(?:and|then|but|as)\s+(?=(?:I|we|you|someone|somebody)\b)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private himOrHer = Cues.wholeWords [ "he"; "she"; "they"; "his"; "her"; "their" ]

/// The name that starts here is whom the magic is for: "heal Bram with cure wounds", "give Bram a bless". Not one that
/// starts its part of the sentence ("Bram, with his sword"), nor "have Bram cast bless".
let private isGivenTo (part: string) (at: int) =
    Regex.IsMatch(part.Substring(0, at), @"\w\s+$")
    && not (Regex.IsMatch(part.Substring(0, at), @"\b(?:and|then|but|as|so|now)\s+$", RegexOptions.IgnoreCase))
    && Regex.IsMatch(part.Substring at, @"^[\w'’-]+\s+(?:with|an?|the|some)\b", RegexOptions.IgnoreCase)

/// The spells that the words name without saying who casts them: no one of `named`, nor a "he" or "she", stands before
/// the spell in its part of the sentence ("Bless us all while Bram holds the door"). "Bram casts bless" and "Bram
/// shelters behind his shield of faith" are about Bram; "heal Bram with cure wounds" is for him. Not a spell whose name is an everyday word, unless the words ask
/// for magic.
let private castByNobodyNamed (named: Character list) (voice: string) =
    let isPlain key = plainWordSpells.Contains key || everydayNames.Contains key

    sentences voice
    |> List.collect (fun sentence -> leadingClause.Replace(sentence, "") |> nextDoer.Split |> List.ofArray)
    |> List.map (fun part ->
        let pronouns = himOrHer.Matches part |> Seq.map _.Index |> List.ofSeq

        match
            pronouns @ (named |> List.choose (fun character -> namedAt character part))
            |> List.filter (isGivenTo part >> not)
        with
        | [] -> part
        | places -> part.Substring(0, List.min places))
    |> List.map namedSpells
    |> Set.unionMany
    |> Set.filter (fun key -> magicWords.IsMatch voice || not (isPlain key))

/// Whose spells the Interpreter is offered this turn (#119): the casting option and its spell note are there only when
/// the player's words ask for magic, so every other turn keeps the schema and prompt it had before casts. Of `casters`
/// (the party, or in a fight the members who can act), the casters the words name, or all of them when the words name
/// none of `casters`; a named non-caster ("Bram casts fireball") narrows to nobody. Then offered when the words say
/// cast, spell or cantrip, or name a spell one of those casters knows ("Fenn flicks a firebolt"), save `everydayNames`
/// ("wishes he could speak with animals"); otherwise nobody.
/// When the words name a spell that no named member knows, and do not say that a named member casts it, the members who
/// know it are offered too: "Bless us all while Bram holds the door" is Cora's.
/// Quoted lines are a character speaking, not the player's orders.
let offeredCasters (world: World) (input: string) (casters: CharacterId list) =
    let voice = Cues.outsideQuotes input
    let people = casters |> List.choose world.Characters.TryFind
    let named = people |> List.filter (fun character -> (namedAt character voice).IsSome)

    let knowers =
        (if named.IsEmpty then people else named)
        |> List.filter (fun character -> character.Spells |> Option.exists (not << Set.isEmpty))

    let namesAKnownSpell =
        knowers
        |> List.exists (fun character ->
            character.Spells
            |> Option.defaultValue Set.empty
            |> Set.exists (fun key ->
                not (everydayNames.Contains key)
                && Spells.tryFind key |> Option.exists (fun spell -> names voice spell.Name)))

    let knows key (character: Character) = character.Spells |> Option.exists (Set.contains key)

    // Anyone named in the party, also who cannot act now: "Bram casts bless" is Bram's when he is down.
    let anyNamed =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> (namedAt character voice).IsSome)

    let unsaid =
        if named.IsEmpty then
            Set.empty
        else
            castByNobodyNamed anyNamed voice
            |> Set.filter (fun key -> not (anyNamed |> List.exists (knows key)))

    people
    |> List.filter (fun character ->
        ((magicWords.IsMatch voice || namesAKnownSpell) && List.contains character knowers)
        || unsaid |> Set.exists (fun key -> knows key character))
    |> List.map _.Id

/// The text names a spell that heals ("Cora's Cure Wounds").
let namesHealing (text: string) =
    Spells.spells |> List.exists (fun spell -> spell.Effect.IsHealing && names text spell.Name)
