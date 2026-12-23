/// Spellcasting rules beyond a single cast (#24, SRD 5.2.1): spell slots from the class tables, the spells code
/// prepares, and Concentration. Casting itself is `CastSpell.cast`.
module RPGGen.Core.Spellcasting

open System
open System.Text.RegularExpressions

/// The Resource holding a caster's slots of one spell level.
let slotPool (level: int) = $"spell-slots-{level}"

/// The Resource holding a Warlock's Pact Magic slots (all of one level, `pactSlotLevel`).
let pactPool = "pact-slots"

/// Whether a Resource holds spell slots.
let isSlotPool (name: string) = name = pactPool || name.StartsWith "spell-slots-"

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

/// A spell a character can cast without preparing it: a class feature's free cast (Favored Enemy's Hunter's Mark,
/// Paladin's Smite's Divine Smite; `UseFeature.useFeature`).
let private featureSpell (character: Character) (key: string) =
    match key with
    | "hunters-mark" -> Sheet.hasFeature character Features.FavoredEnemy
    | "divine-smite" -> Sheet.hasFeature character Features.PaladinsSmite
    | _ -> false

/// Why the character cannot cast this spell at all, or None if they know it or code cannot tell (`CastSpell.cast`
/// checks slots, armour and targets later). A caster with no spell list (a log written before #24) is not checked.
let unknownReason (character: Character) (spell: Spells.SpellData) =
    let known = character.Spells |> Option.exists _.Contains(spell.Key)

    if known || featureSpell character spell.Key then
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
let private nameWords (character: Character) =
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
let private plainWordSpells = set [ "light"; "fear"; "darkness"; "silence"; "sleep"; "daylight" ]

/// Prepositions of place that turn a plain-word spell into a figure of speech: "casts light across the cave",
/// "casts fear into the wolf". Not "on", "at" or "upon": "casts Sleep on the goblins" is the spell.
let private placeWords = set [ "across"; "into"; "over"; "around"; "through"; "throughout"; "along" ]

/// Things that cast light without a spell.
let private lightSources =
    Regex(@"\b(?:lanterns?|torch(?:es)?|lamps?|candles?)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// A plain-word spell name used as a figure of speech (#144): followed by a preposition of place, or Light in a
/// sentence that names a light source.
let private figureOfSpeech (spell: Spells.SpellData) (sentence: string) (after: string) =
    let name = spell.Name.ToLowerInvariant()

    let nextWord =
        Regex.Match(after.Substring(spell.Name.Length).ToLowerInvariant(), "^\s*([a-z]+)")
        |> fun found -> if found.Success then Some found.Groups[1].Value else None

    plainWordSpells.Contains name
    && (nextWord |> Option.exists placeWords.Contains || (name = "light" && lightSources.IsMatch sentence))

/// The player's words cast an SRD spell by its full name, whoever casts it ("casts sanctuary on Fenn"), outside quotes;
/// not a plain-word spell used as a figure of speech ("casts fear into the wolf", #144). The no-magic question (#129)
/// is not asked then: an unknown spell is refused by `refuseUnknown`, and a known one rightly needs magic.
let namesACast (input: string) =
    (Cues.outsideQuotes input).Split([| '.'; '!'; '?'; ';' |])
    |> Array.exists (fun sentence ->
        castCue.Matches sentence
        |> Seq.exists (fun cue ->
            let after = sentence.Substring(cue.Index + cue.Length)

            spellAtStart after |> Option.exists (fun spell -> not (figureOfSpeech spell sentence after))))

/// Each spell the player's words make a party member cast by its full name ("Ysolde casts sanctuary on Fenn"), with
/// its caster: the party member named first in that sentence before "cast", or, if it names none there, the only
/// party member with an action. Left out (the Interpreter decides): a cast after a word that is not a person's
/// ("the lantern casts light"), a plain-word spell used as a figure of speech ("casts fear into the wolf", #144),
/// any where a party member named before "cast" knows the spell ("Bram holds the door
/// while Ysolde casts bless"), and any where someone else here is named before it ("Mira asks Old Tam to cast cure
/// wounds"). Quoted lines are a character speaking, not the player's orders.
let castsNamed (world: World) (input: string) (actors: CharacterId list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let others =
        World.present world |> List.filter (fun character -> not (List.contains character.Id world.Party))

    let personWords = party |> List.collect nameWords |> Set.ofList

    let soleActor =
        match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
        | [ actor ] -> world.Characters.TryFind actor
        | _ -> None

    (Cues.outsideQuotes input).Split([| '.'; '!'; '?'; ';' |])
    |> List.ofArray
    |> List.collect (fun sentence ->
        castCue.Matches sentence
        |> Seq.toList
        |> List.choose (fun cue ->
            let before = sentence.Substring(0, cue.Index)

            let lastWord =
                Regex.Matches(before.ToLowerInvariant(), "[a-z0-9-]+") |> Seq.tryLast |> Option.map _.Value

            let byPerson =
                match lastWord with
                | None -> true
                | Some word -> beforeCast.Contains word || personWords.Contains word || word.EndsWith "ly"

            if not byPerson then
                None
            else
                let after = sentence.Substring(cue.Index + cue.Length)

                spellAtStart after
                |> Option.filter (fun spell -> not (figureOfSpeech spell sentence after))
                |> Option.bind (fun spell ->
                    let named =
                        party
                        |> List.choose (fun character ->
                            namedAt character before |> Option.map (fun at -> at, character))
                        |> List.sortBy fst
                        |> List.map snd

                    let someoneElse = others |> List.exists (fun character -> (namedAt character before).IsSome)

                    let aKnower = named |> List.exists (fun character -> (unknownReason character spell).IsNone)

                    if someoneElse || aKnower then
                        None
                    else
                        List.tryHead named |> Option.orElse soleActor |> Option.map (fun caster -> caster, spell))))

/// The spell check (#125): a party member the player's words make cast an SRD spell they do not know (a non-caster,
/// a spell above their slots, or one not prepared) has their actions refused, before the Interpreter's guess at a
/// roll counts. The Interpreter has no cast kind and turned such casts into Religion or Arcana checks (49% of the
/// adversarial set accepted, 10 Dec). Only "cast" followed by a spell's full name counts; anything else is left to
/// the Interpreter, and `CastSpell.cast` still checks slots and targets.
let refuseUnknown (world: World) (input: string) (actions: PlannedAction list) =
    let refusals =
        castsNamed world input (actions |> List.map _.Actor)
        |> List.choose (fun (caster, spell) ->
            unknownReason caster spell |> Option.map (fun reason -> caster.Id, reason))
        |> List.rev
        |> Map.ofList // the first reason for a caster wins

    actions
    |> List.map (fun action ->
        match refusals.TryFind action.Actor with
        | Some reason when not action.Kind.IsImpossible -> { action with Kind = Impossible reason }
        | _ -> action)

/// Words just after "cast" that name no spell: "casts a healing spell", "casts her magic", "casts at the bandit".
let private genericWords =
    set
        [ "spell"
          "spells"
          "magic"
          "cantrip"
          "cantrips"
          "prayer"
          "ritual"
          "incantation"
          "charm"
          "healing"
          "heal" ]

let private openingWords =
    set
        [ "his"
          "her"
          "their"
          "its"
          "my"
          "our"
          "your"
          "at"
          "on"
          "upon"
          "toward"
          "towards"
          "against"
          "over"
          "into"
          "again"
          "it"
          "them"
          "something"
          "whatever" ]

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

/// Words that ask for magic without naming a spell: "cast", "a spell", "a cantrip".
let private magicWords =
    Regex(@"\b(?:cast(?:s|ing)?|spells?|cantrips?)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Whose spells the Interpreter is offered this turn (#119): the casting option and its spell note are there only when
/// the player's words ask for magic, so every other turn keeps the schema and prompt it had before casts. Of `casters`
/// (the party, or in a fight the members who can act), the casters the words name, or all of them when the words name
/// none of `casters`; a named non-caster ("Bram casts fireball") narrows to nobody. Then offered when the words say
/// cast, spell or cantrip, or name a spell one of those casters knows ("Fenn flicks a firebolt"); otherwise nobody.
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
            |> Set.exists (fun key -> Spells.tryFind key |> Option.exists (fun spell -> names voice spell.Name)))

    if magicWords.IsMatch voice || namesAKnownSpell then knowers |> List.map _.Id else []

/// What the words after one "cast" ask for.
type private Asked =
    /// An SRD spell, by its full name.
    | Named of Spells.SpellData
    /// Some other words that may name a spell: up to the first four, lower case ("cone of cold", "mage armour").
    | Unnamed of string list

/// Where clauses start: after sentence marks and commas, and at a joining word ("and", "then", "while", "but", "as").
let private clauseBreak =
    Regex(@"[.!?;,]|\b(?:and|then|while|but|as)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The party member named first in a piece of text, and where.
let private firstNamedAt (party: Character list) (text: string) =
    party
    |> List.choose (fun character -> namedAt character text |> Option.map (fun at -> at, character))
    |> List.sortBy fst
    |> List.tryHead

/// The party member named first in a piece of text.
let private firstNamed (party: Character list) (text: string) = firstNamedAt party text |> Option.map snd

/// The text cut into clauses at `clauseBreak`.
let private clauses (text: string) =
    let starts =
        0 :: (clauseBreak.Matches text |> Seq.map (fun found -> found.Index + found.Length) |> Seq.toList)

    List.zip starts ((starts |> List.tail) @ [ text.Length ])
    |> List.map (fun (first, last) -> text.Substring(first, max 0 (last - first)))

/// Who casts at `cue` (#162): the party member named first in the nearest clause up to the cue that names one, so
/// "Fenn casts fire bolt and Ysolde heals Bram" gives Fenn, and "Wren sneaks to Bram's side and casts fire bolt" gives
/// Wren. None when the words name no party member before the cue.
let private casterAt (party: Character list) (voice: string) (cue: int) =
    clauses (voice.Substring(0, cue)) |> List.rev |> List.tryPick (firstNamed party)

/// The party members the words make act: each named first in some clause and followed there by more words
/// ("Ysolde" in "Ysolde casts sanctuary on Fenn"; Fenn is only acted on, and so is Wren in "on Bram and Wren"), or
/// addressed by name and a comma at the start of a sentence ("Cora, heal Bram!", #167).
let private subjects (party: Character list) (voice: string) =
    let addressed =
        Regex.Matches(voice, @"(?:^|[.!?;:])\s*([\w'’-]+)\s*,")
        |> Seq.choose (fun found ->
            let word = found.Groups[1].Value.ToLowerInvariant()

            party
            |> List.tryFind (fun character -> nameWords character |> List.contains word)
            |> Option.map _.Id)
        |> Set.ofSeq

    clauses voice
    |> List.choose (fun clause ->
        firstNamedAt party clause
        |> Option.filter (fun (at, _) -> Regex.IsMatch(clause.Substring at, @"^[\w'’-]+\W+[a-zA-Z]"))
        |> Option.map (fun (_, character) -> character.Id))
    |> Set.ofList
    |> Set.union addressed

/// What the player's words ask to cast, for each "cast" outside quotes, with who casts it (`casterAt`); left out when
/// the words name no spell at all ("casts a spell", "casts her magic", "casts at the bandit").
let private askedFor (party: Character list) (input: string) =
    let voice = Cues.outsideQuotes input

    castCue.Matches voice
    |> Seq.toList
    |> List.choose (fun cue ->
        let after = voice.Substring(cue.Index + cue.Length)

        let asked =
            match spellAtStart after with
            | Some spell -> Some(Named spell)
            | None ->
                let words = Text.words after |> Seq.truncate 4 |> Seq.toList

                match words with
                | [] -> None
                | first :: _ when openingWords.Contains first -> None
                | _ when words |> List.exists genericWords.Contains -> None
                | _ -> Some(Unnamed words)

        asked |> Option.map (fun asked -> casterAt party voice cue.Index |> Option.map _.Id, asked))

/// The SRD spells the text names by their full names, longest first, a word in one name never counted for another:
/// "shield of faith" names Shield of Faith, not Shield (#162), "lightning bolt" names Lightning Bolt, not Light.
let private namedSpells (text: string) =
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

/// Loose words for the spell: one of them shares its first four letters or more with a word of the name ("mage armour"
/// for Mage Armor, "a blessing" for Bless, "fire at the guard" for Fire Bolt). "Cone of cold" shares none with Fire Bolt.
let private loosely (words: string list) (name: string) =
    let nameWords = (wordsOf name).Trim().Split(' ') |> Array.filter (fun word -> word.Length >= 4)

    let shared (word: string) (other: string) =
        Seq.zip word other |> Seq.takeWhile (fun (left, right) -> left = right) |> Seq.length

    words
    |> List.exists (fun word -> nameWords |> Array.exists (fun other -> shared (word.Replace("'", "")) other >= 4))

/// The spell check's other half (#119): the cast kind's spell is an enum of the party's known spells, so a cast the
/// words ask for by a name nobody here knows ("Fenn casts cone of cold") can only come back as some other spell. A
/// cast becomes Impossible when the words name a spell after a "cast" of its own caster's (#162: "Fenn casts fire bolt
/// and Ysolde heals Bram" does not refuse Ysolde's Cure Wounds; a "cast" naming nobody before it counts for every
/// caster, and every "cast" counts for a caster the words do not make act, as Fenn in "Ysolde casts sanctuary on
/// Fenn") and name the chosen one nowhere: not by its whole name (Shield is not named in "shield of faith"), and not
/// loosely after such a "cast" whose words are not an SRD name. A cast the words leave open ("Ysolde casts a healing
/// spell on Fenn") is kept.
let refuseMismatch (world: World) (input: string) (actions: PlannedAction list) =
    let party = world.Party |> List.choose world.Characters.TryFind
    let asked = askedFor party input
    let named = namedSpells input
    let acting = subjects party (Cues.outsideQuotes input)

    actions
    |> List.map (fun action ->
        match action.Kind with
        | Cast(chosen, _) ->
            let own =
                asked
                |> List.choose (fun (caster, asked) ->
                    if not (acting.Contains action.Actor) || caster |> Option.forall ((=) action.Actor) then
                        Some asked
                    else
                        None)

            let key = Id.spell chosen
            let name = Spells.tryFind key |> Option.map _.Name |> Option.defaultValue key

            let looseMatch =
                own
                |> List.exists (function
                    | Unnamed words -> loosely words name
                    | Named _ -> false)

            if own.IsEmpty || named.Contains key || looseMatch then
                action
            else
                let reason =
                    match
                        own
                        |> List.tryPick (function
                            | Named spell -> Some spell
                            | Unnamed _ -> None)
                    with
                    | Some spell -> $"the words ask for {spell.Name}, not {name}"
                    | None -> $"the words ask for a spell other than {name}"

                { action with Kind = Impossible reason }
        | _ -> action)

// ---------- a cast the words plainly order (#333, docs/design/plain-casts.md) ----------

/// Words in a sentence that make "Hilde casts bless" something other than her act now, or a cast from an item.
let private notAPlainOrder =
    Regex(
        @"\b(?:if|unless|until|whether|when|whenever|once|would|should|could|might|not|never|pretend\w*|scrolls?|wands?|staff|rods?)\b|\?",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Who the words after a spell's name aim it at.
type private Aim =
    /// No "on", "at" or the like after the spell.
    | NoAim
    | At of CharacterId list
    /// Words code cannot match to people here ("at the door", "on the goblins").
    | Unclear

/// A cast the words plainly order: the aim, and whether the words give its caster nothing else to do.
type private PlainCast =
    { Caster: Character
      Spell: Spells.SpellData
      Aim: Aim
      OnlyAct: bool }

let private lowerWords (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}'’-]+") |> Seq.map _.Value |> Seq.toList

/// The clause opens with the member's name, as the one who acts ("Hilde kneels", not "Hilde's lantern swings").
let private opensWith (character: Character) (clause: string) =
    match lowerWords clause |> List.filter (fun word -> word <> "then") with
    | first :: _ -> nameWords character |> List.contains first
    | [] -> false

/// The member who plainly casts at a cue, from the sentence before it, and whether "casts" follows their own name
/// ("Hilde casts") or an earlier act ("Hilde kneels and casts"). Any other shape is None: "Hilde asks Pip to cast".
let private plainCaster (party: Character list) (others: Character list) sole (before: string) (thirdPerson: bool) =
    let cut = clauses before |> List.rev

    let own =
        cut
        |> List.head
        |> lowerWords
        |> List.filter (fun word -> not (word.EndsWith "ly" || word = "also" || word = "now" || word = "again"))

    let earlier = cut |> List.tail |> List.filter (lowerWords >> List.isEmpty >> not)
    let namedIn (text: string) people = people |> List.filter (fun person -> (namedAt person text).IsSome)

    // The nearest earlier clause that names somebody, or that something else opens, says who acts.
    let earlierSubject () =
        earlier
        |> List.tryFind (fun clause ->
            not (namedIn clause (party @ others)).IsEmpty
            || (match lowerWords clause with
                | first :: _ -> [ "the"; "a"; "an"; "it"; "his"; "her"; "their"; "its" ] |> List.contains first
                | [] -> false))
        |> Option.bind (fun clause -> party |> List.tryFind (fun member' -> opensWith member' clause))

    match own with
    | [] when thirdPerson -> earlierSubject () |> Option.map (fun caster -> caster, false)
    // "Hilde, cast cure wounds on Pip": addressed by name.
    | [] ->
        match earlier with
        | clause :: _ ->
            party
            |> List.tryFind (fun member' ->
                let words = lowerWords clause
                words |> List.forall (fun word -> nameWords member' |> List.contains word))
            |> Option.map (fun caster -> caster, true)
        | [] -> None
    | [ "i" ] when not thirdPerson -> sole |> Option.map (fun caster -> caster, earlier.IsEmpty)
    | [ "he" ]
    | [ "she" ] when thirdPerson ->
        match namedIn before (party @ others) with
        | [ _ ] -> earlierSubject () |> Option.map (fun caster -> caster, false)
        | _ -> None
    | words when thirdPerson ->
        party
        |> List.tryFind (fun member' -> words |> List.forall (fun word -> nameWords member' |> List.contains word))
        |> Option.map (fun caster -> caster, true)
    | _ -> None

let private aimWord =
    Regex(
        @"^\s*(?:(?:spell|cantrip)\b\s*)?(?:[a-z]+ly\s+)?(?:on|upon|onto|at|to|towards?|over|for)\s+",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Parts of a person: a spell on "Pip's arm" is on Pip.
let private bodyWords =
    @"(?:wounds?|injur(?:y|ies)|cuts?|arms?|legs?|hands?|heads?|shoulders?|sides?|backs?|chest|face)"

/// Who the text after the spell's name aims at, and what is left after them.
let private readAim (world: World) (caster: Character) (before: string) (after: string) =
    let here = World.present world

    let party = here |> List.filter (fun person -> List.contains person.Id world.Party) |> List.map _.Id

    let startsWith (pattern: string) (text: string) =
        let found = Regex.Match(text, $@"^{pattern}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase)
        if found.Success then Some(text.Substring found.Length) else None

    let person (text: string) =
        let text = Regex.Replace(text, @"^(?:the|poor|wounded|injured|hurt)\s+", "", RegexOptions.IgnoreCase)

        let matched =
            here
            |> List.choose (fun character ->
                Regex.Escape character.Name :: (nameWords character |> List.map Regex.Escape)
                |> List.choose (fun name -> startsWith name text)
                |> List.sortBy _.Length
                |> List.tryHead
                |> Option.map (fun rest -> character.Id, rest))

        let shortest = matched |> List.map (fun (_, rest) -> rest.Length) |> List.sort |> List.tryHead

        match matched |> List.filter (fun (_, rest) -> Some rest.Length = shortest) with
        | [ id, rest ] ->
            if Regex.IsMatch(rest, "^['’]s") then
                Regex.Match(rest, $@"^['’]s\s+(?:\w+\s+)?{bodyWords}\b", RegexOptions.IgnoreCase)
                |> fun part -> if part.Success then Some([ id ], rest.Substring part.Length) else None
            else
                Some([ id ], rest)
        | _ -> None

    let target (text: string) =
        match startsWith "(?:herself|himself|themself|themselves|myself)" text with
        | Some rest -> Some([ caster.Id ], rest)
        | None ->
            match startsWith "(?:the (?:whole )?party|everyone|everybody|us(?: all)?)" text with
            | Some rest -> Some(party, rest)
            | None ->
                match
                    Regex.Match(text, @"^(?:him|her|them)(?=\s*(?:$|[.,!;]|and\b|then\b))", RegexOptions.IgnoreCase)
                with
                | pronoun when pronoun.Success ->
                    match here |> List.filter (fun other -> other.Id <> caster.Id && (namedAt other before).IsSome) with
                    | [ other ] -> Some([ other.Id ], text.Substring pronoun.Length)
                    | _ -> None
                | _ -> person text

    let joined = Regex(@"^\s*(?:,\s*(?:and\s+)?|and\s+|&\s*)", RegexOptions.IgnoreCase)

    let rec more (found: CharacterId list) (rest: string) =
        let join = joined.Match rest

        match (if join.Success then target (rest.Substring join.Length) else None) with
        | Some(ids, further) -> more (found @ ids) further
        // "on Fenn and the old priest": someone code cannot place.
        | None when
            Regex.IsMatch(rest, @"^\s*(?:,|and\b|&)\s*(?:and\s+)?(?:the|a|an|his|her|their)\b", RegexOptions.IgnoreCase)
            ->
            Unclear, rest
        | None -> At(List.distinct found), rest

    let aimed = aimWord.Match after

    if not aimed.Success then
        NoAim, after
    else
        let text = after.Substring aimed.Length

        match target text with
        | Some(ids, rest) -> more ids rest
        | None -> Unclear, text

/// The casts the player's words plainly order: "<member> casts <a spell they know>", outside quotes, now, and not a
/// figure of speech. Narrow on purpose: any other shape is left to the Interpreter.
let private plainCasts (world: World) (input: string) (actors: CharacterId list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let others =
        World.present world |> List.filter (fun person -> not (List.contains person.Id world.Party))

    let sole =
        match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
        | [ actor ] -> world.Characters.TryFind actor
        | _ -> None

    let sentences = Regex.Split(Cues.outsideQuotes input, @"(?<=[.!?;])") |> List.ofArray

    sentences
    |> List.filter (notAPlainOrder.IsMatch >> not)
    |> List.collect (fun sentence ->
        castCue.Matches sentence
        |> Seq.toList
        |> List.choose (fun cue ->
            let before = sentence.Substring(0, cue.Index)
            let after = sentence.Substring(cue.Index + cue.Length)
            let verb = (lowerWords cue.Value).Head

            match spellAtStart after with
            | Some spell when verb <> "casting" && not (figureOfSpeech spell sentence after) ->
                plainCaster party others sole before (verb = "casts")
                |> Option.filter (fun (caster, _) -> caster.Spells |> Option.exists _.Contains(spell.Key))
                |> Option.map (fun (caster, direct) ->
                    let aim, rest = readAim world caster before (after.Substring spell.Name.Length)

                    let actsElsewhere =
                        sentences
                        |> List.collect clauses
                        |> List.filter (opensWith caster)
                        |> List.length
                        |> fun count -> count > 1

                    { Caster = caster
                      Spell = spell
                      Aim = aim
                      OnlyAct =
                        direct
                        && not actsElsewhere
                        && not (Regex.IsMatch(rest, @"(?:,|;|\b(?:and|then)\b)\s*\w", RegexOptions.IgnoreCase)) })
            | _ -> None))
    |> List.distinctBy (fun cast -> cast.Caster.Id, cast.Spell.Key)

/// The targets the cast is made with, or None when code cannot tell whom a spell that needs a target is for. Healing
/// aimed at nobody ("Hilde casts cure wounds") goes to the one hurt party member here, if there is just one.
let private castTargets (world: World) (cast: PlainCast) =
    match cast.Spell.Targets, cast.Spell.Effect, cast.Aim with
    | Spells.SelfOnly, _, NoAim -> Some []
    | Spells.SelfOnly, _, At [ one ] when one = cast.Caster.Id -> Some []
    | Spells.SelfOnly, _, _ -> None
    | _, _, At targets -> Some targets
    | _, Spells.Narrated, _ -> Some []
    | _, Spells.Healing _, NoAim ->
        match
            World.present world
            |> List.filter (fun person ->
                List.contains person.Id world.Party && person.Life <> Dead && person.Hp.Current < person.Hp.Max)
        with
        | [ hurt ] -> Some [ hurt.Id ]
        | _ -> None
    | _ -> None

/// The cast the words plainly order, made a `Cast` (#333): the Interpreter read "Hilde casts cure wounds on Pip" as an
/// easy check in 54 of 54 saved plays, so no slot was spent, and "Fenn casts magic missile at the guard" as an attack
/// with his spellbook. The action it wrote for the cast is replaced; when none is plainly the cast, the cast is added
/// after the caster's other actions. A caster with an action already refused, a class feature or a rest is left alone,
/// and so is a spell already cast. `CastSpell.cast` then checks the slot, the armour and the targets.
let castNamed (world: World) (input: string) (actions: PlannedAction list) =
    let casts = plainCasts world input (actions |> List.map _.Actor)

    let apply (current: PlannedAction list) (cast: PlainCast, targets: CharacterId list) =
        let caster = cast.Caster.Id
        let own = current |> List.filter (fun action -> action.Actor = caster)

        let ordered (key: SpellId) =
            casts |> List.exists (fun other -> other.Caster.Id = caster && other.Spell.Key = Id.spell key)

        let settled =
            own
            |> List.exists (fun action ->
                match action.Kind with
                | Cast(spell, _) -> Id.spell spell = cast.Spell.Key || not (ordered spell)
                | Impossible _
                | UseFeature _
                | TakeRest _ -> true
                | _ -> false)

        let people =
            targets
            |> List.choose world.Characters.TryFind
            |> List.map (fun target -> if target.Id = caster then "themself" else target.Name)

        let made =
            { Actor = caster
              Intent =
                $"{cast.Caster.Name} casts {cast.Spell.Name}"
                + (if people.IsEmpty then "" else " on " + String.concat " and " people)
              Kind = Cast(SpellId cast.Spell.Key, targets) }

        let isTheCast (action: PlannedAction) =
            let says reason = names $"{action.Intent} {reason}" cast.Spell.Name || (own.Length = 1 && cast.OnlyAct)

            match action.Kind with
            | Attack(target, _) -> Spells.harms cast.Spell && (List.contains target targets || own.Length = 1)
            | Check(reason, _, _, _, _)
            | NoRoll reason -> says reason
            | Contest _ -> says ""
            | _ -> false

        if settled then
            current
        else
            match current |> List.tryFindIndex (fun action -> action.Actor = caster && isTheCast action) with
            | Some index -> current |> List.updateAt index made
            | None ->
                match current |> List.tryFindIndexBack (fun action -> action.Actor = caster) with
                | Some last -> current |> List.insertAt (last + 1) made
                | None -> current @ [ made ]

    casts
    |> List.choose (fun cast -> castTargets world cast |> Option.map (fun targets -> cast, targets))
    |> List.fold apply actions
