/// Questions to the DM (#120) that code answers from the party's own sheets, with no model call: hit points,
/// conditions and exhaustion, spell slots, hit dice and other uses left, the spells a caster has, and what an SRD
/// spell does. Only the party's sheets are read. A question about anyone else, or one these rules do not cover, gets
/// None and goes to the DM (the model, on the players' view). An answer never passes time or changes the world.
module RPGGen.Core.Ask

open System
open System.Text.RegularExpressions

/// What a rules question asks about.
type Topic =
    | HitPoints
    | Conditions
    | Slots
    | KnownSpells
    /// The spells at work now.
    | Lasting
    | HitDice
    /// One SRD spell, by key.
    | SpellRules of string
    /// A pool on a party member's sheet that is not slots or hit dice, by its Resources name ("second-wind").
    | Uses of string
    /// What a class feature does, and who has it, by the name that was asked. `classes`: those that have this option of it; empty: all.
    | Power of name: string * feature: Features.Feature * classes: string list
    /// A feature of the SRD that nobody has here, by its name.
    | NoSuchPower of string
    /// Every class feature that a hero has.
    | Powers

/// The `/check` command the quill offers when a question needs a roll ("is he lying?" -> `/check insight`). Code
/// writes it, never the model, so it always parses (Commands.parse). For the one hero whom the question names, else for whoever acts:
/// a press makes it at once.
let checkOffer (world: World) (question: string) (skill: Skill) =
    let who =
        match
            World.heroes world
            |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) question)
        with
        | [ one ] -> $" for {one.Name}"
        | _ -> ""

    $"/check {(Commands.skillName skill).ToLowerInvariant()}{who}"

let private lower (text: string) = text.ToLowerInvariant()

/// The phrase stands as whole words in the text (both lower case).
let private mentions (text: string) (phrase: string) = phrase <> "" && Cues.hasWord phrase text

/// Words in a name that name nobody on their own: articles and titles ("The Ferryman", "Old Tam", "Sir Bram").
let private commonWords =
    set
        [ "the"
          "a"
          "an"
          "of"
          "old"
          "young"
          "big"
          "little"
          "sir"
          "lady"
          "lord"
          "dame"
          "master"
          "mistress"
          "captain"
          "brother"
          "sister"
          "mother"
          "father"
          "mr"
          "mrs"
          "ms"
          "miss" ]

/// Ways a character is named: their whole name, and each word of it that names them on its own ("Grey Wolf": "grey",
/// "wolf"; "Old Tam": "tam"; "The Ferryman": "ferryman").
let private namesOf (character: Character) =
    let name = lower (character.Name.Trim())

    let words =
        name.Split([| ' '; ',' |], StringSplitOptions.RemoveEmptyEntries)
        |> Array.toList
        |> List.filter (fun word -> word.Length > 2 && not (commonWords.Contains word))

    (name :: words) |> List.distinct |> List.filter (fun word -> word.Length > 1)

let private named (text: string) (character: Character) = namesOf character |> List.exists (mentions text)

let private conditionWords =
    [ Blinded
      Charmed
      Deafened
      Frightened
      Grappled
      Incapacitated
      Invisible
      Paralyzed
      Petrified
      Poisoned
      Prone
      Restrained
      Stunned
      Unconscious ]
    |> List.map (string >> lower)

/// A pool's name as words ("second-wind" -> "second wind").
let private poolWords (name: string) = lower (name.Replace('-', ' '))

/// The SRD spell the question asks about: its name stands in the question, and the question is about a spell
/// ("what does Fire Bolt do?", "can I cast Light?"), so "is there any light?" stays with the DM.
let private spellAsked (text: string) =
    // Whole words only: "cast" is not found inside "castle" (#145).
    let aboutSpells = [ "spell"; "spells"; "cast"; "casts"; "casting" ] |> List.exists (mentions text)

    // "What is", "what does" and "tell me about" count only right before the spell's name ("what is fire bolt?",
    // "what does fire bolt do?"), so "what is the light in the tower?" and "what does the message say?" stay with
    // the DM.
    let askedAbout (name: string) =
        let escaped = Regex.Escape name

        aboutSpells && not ([ "he"; "she"; "they" ] |> List.exists (mentions text))
        || [ $@"\b(what is|what's|tell me about) {escaped}\b"; $@"\b(what|how) does {escaped} do\b" ]
           |> List.exists (fun pattern -> Regex.IsMatch(text, pattern))

    Spells.spells
    |> List.filter (fun spell ->
        let name = lower spell.Name
        mentions text name && askedAbout name)
    |> List.sortByDescending _.Name.Length
    |> List.tryHead
    |> Option.map _.Key

/// Words that make a question about the speaker or the party's own sheets ("am I poisoned?", "are we hurt?").
let private partyWords =
    [ "i"
      "me"
      "my"
      "mine"
      "myself"
      "am"
      "we"
      "us"
      "our"
      "ours"
      "party"
      "anyone"
      "everyone"
      "everybody" ]

/// The words of a question that is about the sheets alone, beside the party's names and what is asked about.
let private sheetWords =
    set (
        "how how's hows many much what what's whats which bad is are am was were do does did has have had any are there tell show list say
i i'm i've me my mine myself we we're we've us our ours the a an of on for in and or to with
party anyone anybody everyone everybody each every both all one hero heroes member members
left got now right still currently remaining total max maximum current today far so really please dm gm ok
hp hit point points health dice die condition conditions exhaustion exhausted level slot slots
spell spells cantrip cantrips cast can could use know known knows prepared ready available healing"
            .Split([| ' '; '\n'; '\r' |], StringSplitOptions.RemoveEmptyEntries)
    )
    + set conditionWords

/// Whether each word of the question is one that code knows. "Is our food poisoned?" speaks of the party and of a condition,
/// and is no question about the sheets: the DM sees those too, so any doubt is the DM's. "Have we poisoned anyone?" is about a deed.
let private isOnlySheets (party: Character list) (text: string) =
    let withoutNames =
        (text, party |> List.collect namesOf |> List.sortByDescending _.Length)
        ||> List.fold (fun text name ->
            Regex.Replace(text, $@"(?<!\p{{L}}){Regex.Escape name}(?:'s|')?(?!\p{{L}})", " "))

    let deeds = String.concat "|" conditionWords

    Regex.Matches(withoutNames, @"\b\p{L}+(?:'\p{L}+)?")
    |> Seq.forall (fun word -> sheetWords.Contains word.Value)
    && not (Regex.IsMatch(text, $@"\b(?:have|has|had|did) \S+ (?:{deeds})\b"))

/// The question asks about somebody else, whom it does not name: "how many hit dice does the old wizard have?" A "they" is nobody
/// else when it can be a hero whom the question names.
let private isOfSomebodyElse (party: Character list) (text: string) =
    let heroes = party |> List.filter (named text) |> List.choose _.Pronouns |> List.map Pronouns.subject
    let others = [ "he"; "she"; "they" ] |> List.except heroes |> String.concat "|"

    [ if others <> "" then
          $@"\b(?:{others})\b"
      @"\bon (?:us|me)\b"
      @"\b(?:is|are|was|were|do|does|did|can|could|will|would) (?:the|that|this|these|those|a|an|his|her|their) (?!party|group|hero|spell|cantrip|slot|hit|other|names? of|rest of)" ]
    |> List.exists (fun pattern -> Regex.IsMatch(text, pattern))

/// The question asks for a list or a count of the party's spells or slots, whatever else it says of them. The DM is not sent
/// these, and could only guess.
let private isOfOurSpells (text: string) =
    Regex.IsMatch(text, @"\b(?:how many|what|which|any|my|our|list) (?:\S+ ){0,3}?(?:spells|cantrips|slots?)\b")
    && not (Regex.IsMatch(text, @"^(?:when|why|where)\b"))

/// Words of a question about the spells at work now, beside those of `sheetWords`.
let private lastingWords =
    set
        [ "who"
          "who's"
          "lasting"
          "lasts"
          "last"
          "active"
          "running"
          "up"
          "still"
          "effect"
          "work"
          "working"
          "hold"
          "holds"
          "holding"
          "held"
          "concentrating"
          "concentration"
          "keeping"
          "it"
          "them"
          "over"
          "long"
          "longer"
          "more" ]

/// The spells that a question names, those with a plain word for a name only beside "spell".
let private spellsNamed (text: string) =
    Spells.spells
    |> List.filter (fun spell ->
        mentions text (lower spell.Name)
        && (not (Spellcasting.plainWordSpells.Contains spell.Key || Spellcasting.everydayNames.Contains spell.Key)
            || mentions text "spell"))

/// The question asks which spells are at work now, who holds them or whether one is still on (evening4, find 5). Every word
/// must be known, so "is the light still on?" and "what spell is on the door?" are the DM's.
let private isOfLasting (party: Character list) (text: string) =
    let spells = spellsNamed text

    let rest =
        (text,
         party
         |> List.collect namesOf
         |> List.append (spells |> List.map (_.Name >> lower))
         |> List.sortByDescending _.Length)
        ||> List.fold (fun text name ->
            Regex.Replace(text, $@"(?<!\p{{L}}){Regex.Escape name}(?:'s|')?(?!\p{{L}})", " "))

    // Without the names: "hold" in Hold Person asks for nothing.
    let has (words: string list) = words |> List.exists (mentions rest)

    // "How does the Bless spell work?", "what is Haste?": its rules.
    let isOfRules =
        Regex.IsMatch(text, @"^\s*(?:how\s+(?:do|does)|what\s+(?:do|does|level))\b")
        && not (has [ "still"; "now"; "on"; "left" ])

    let isKnown =
        Regex.Matches(rest, @"\b\p{L}+(?:'\p{L}+)?")
        |> Seq.forall (fun word -> sheetWords.Contains word.Value || lastingWords.Contains word.Value)

    // What they could cast, and how long a spell lasts by its rules, are other questions. "Are there any spells on us?" may mean a
    // curse of somebody else's, of which code does not speak.
    let isOther =
        has [ "there"; "cast"; "can"; "could"; "ready"; "know"; "known"; "prepared"; "slot"; "slots" ]
        || has [ "how long" ] && not (has [ "still"; "left"; "more"; "longer" ])

    isKnown
    && not isOther
    && not isOfRules
    && (has [ "concentrating" ]
        || (not spells.IsEmpty || has [ "spell"; "spells" ])
           && has
               [ "on"
                 "lasting"
                 "active"
                 "running"
                 "up"
                 "still"
                 "effect"
                 "work"
                 "working"
                 "hold"
                 "holds"
                 "holding"
                 "held"
                 "concentration"
                 "keeping"
                 "left"
                 "longer" ])

/// Each class feature by the names a player may give it: its own, and those of its options (Divine Spark, Flurry of Blows).
let private powerNames =
    let own =
        Features.gained
        |> List.map (fun (classKey, level, feature) ->
            let name = fst (Features.told classKey level feature)
            name, (if Features.unplayed feature then NoSuchPower name else Power(name, feature, [])))

    let options =
        Features.usable
        |> List.map (fun entry -> entry.Name, Power(entry.Name, entry.Feature, entry.Classes))

    own @ options @ (Features.notInGame |> List.map (fun name -> name, NoSuchPower name))
    |> List.map (fun (name, topic) -> lower name, topic)
    |> List.distinct

/// The class feature whose rules the whole question asks for: "what does Extra Attack do?", "do I have a Fighting Style?" The
/// table's DM is sent no feature and could only guess (docs/design/classes-read.md). `isOwned`: "do I have ..." in place of "what is ...".
let private powerAsked (isOwned: bool) (party: Character list) (text: string) =
    let text =
        [ "armour", "armor"; "defence", "defense"; "favoured", "favored" ]
        |> List.fold (fun (text: string) (british, american) -> text.Replace(british, american)) text

    let heroes = party |> List.collect namesOf |> List.map Regex.Escape

    // "What is the rage about?" may be of the story.
    let whose =
        (if isOwned then [ "a"; "an"; "any"; "the" ] else [])
        @ "my" :: "our" :: (heroes |> List.map (fun name -> $"{name}'s?"))
        |> String.concat "|"

    let before, after =
        if isOwned then
            let who = "i" :: "we" :: heroes |> String.concat "|"
            $"(?:do|does|can|could|have|has) (?:{who}) (?:have |use |get |got |know )?", ""
        else
            "(?:what (?:does|do|is|are)|what's|how (?:does|do)|tell me about|explain) ",
            "(?: (?:feature|power|ability))?(?: (?:do|work|mean|give (?:me|us)))?(?: for (?:me|us))?"

    powerNames
    |> List.tryFind (fun (name, _) -> Regex.IsMatch(text, $@"^{before}(?:(?:{whose}) )?{Regex.Escape name}{after}\W*$"))
    |> Option.map snd

/// "What powers do I have?", "list Bram's class features": every other word is one that code knows. How to use them, what heals
/// and what was done are other questions.
let private asksForPowers (party: Character list) (text: string) =
    let names = @"\b(?:(?:class|special) )?(?:powers|features|abilities)\b"

    Regex.IsMatch(text, names)
    && not (Regex.IsMatch(text, @"\b(?:how|healing|did)\b"))
    && isOnlySheets party (Regex.Replace(text, names, "spells"))

/// The topic of a question, from its words; None when it is not a rules question code answers. `aboutParty`: the
/// question names a party member or speaks of "I" or "we". A topic word alone ("poisoned", "slot", "spells") is a
/// sheet question only then, so "is the well water poisoned?" and "is there a slot in the door?" stay with the DM
/// (#145). Phrases only a sheet has ("spell slots", "hit dice") need no one named.
let private topicOf (party: Character list) (aboutParty: bool) (text: string) =
    let has (words: string list) = words |> List.exists (mentions text)
    let isOurs = not (isOfSomebodyElse party text)
    let isAboutSheets = aboutParty && isOurs && isOnlySheets party text
    let hasAboutParty (words: string list) = isAboutSheets && has words
    let isAboutSpells = isAboutSheets || aboutParty && isOurs && isOfOurSpells text

    let isAboutExhaustion =
        isOurs
        && aboutParty
        && Regex.IsMatch(text, @"\b(?:my|our|'s) exhaustion\b|\bhow exhausted (?:am|are|is)\b")

    // A power's name is often a plain word: "what put the king in such a rage?" So the rest of the question must be about its use.
    let asksForUses (pool: string) =
        let around = Regex.Replace(text, $@"\b{Regex.Escape(poolWords pool)}s?\b", "spell")

        let asks (words: string list) = words |> List.exists (mentions around)

        not (isOfSomebodyElse party around)
        && (asks [ "left"; "remaining"; "uses"; "how many" ]
            || aboutParty && asks [ "use"; "used"; "have"; "has"; "got"; "can"; "ready"; "again"; "back" ]
            || isOnlySheets
                party
                (Regex.Replace(around, @"\b(?:when|used up|uses?|used|works?|comes?|back|yet|again|recharged?)\b", " ")))

    let pool =
        party
        |> List.collect (fun character -> character.Resources |> Map.toList |> List.map fst)
        |> List.filter (fun name -> not (Spellcasting.isSlotPool name) && name <> "hit-dice")
        |> List.distinct
        |> List.tryFind (fun name -> mentions text (poolWords name) || mentions text $"{poolWords name}s")

    match powerAsked false party text, spellAsked text with
    | Some power, _ -> Some power
    | None, _ when isOfLasting party text -> Some Lasting
    | None, Some key -> Some(SpellRules key)
    | None, None ->
        if
            isOurs && has [ "spell slot"; "spell slots"; "pact slot"; "pact slots" ]
            || isAboutSpells && has [ "slot"; "slots" ]
        then
            Some Slots
        elif isOurs && has [ "hit dice"; "hit die" ] then
            Some HitDice
        elif hasAboutParty [ "hp"; "hit points"; "hit point"; "health" ] then
            Some HitPoints
        elif
            isAboutExhaustion
            || hasAboutParty ("condition" :: "conditions" :: "exhaustion" :: "exhausted" :: conditionWords)
        then
            Some Conditions
        elif isAboutSpells && has [ "spells"; "cantrips" ] then
            Some KnownSpells
        elif aboutParty && isOurs && asksForPowers party text then
            Some Powers
        else
            pool
            |> Option.filter asksForUses
            |> Option.map Uses
            |> Option.orElseWith (fun () -> powerAsked true party text)

let private plural (count: int) (one: string) (many: string) = if count = 1 then $"{count} {one}" else $"{count} {many}"

let ordinal (level: int) =
    match level with
    | 1 -> "1st"
    | 2 -> "2nd"
    | 3 -> "3rd"
    | other -> $"{other}th"

let private spanText (span: Spells.Span) =
    match span with
    | Spells.Rounds count -> plural count "round" "rounds"
    | Spells.Minutes count -> plural count "minute" "minutes"
    | Spells.Hours count -> plural count "hour" "hours"
    | Spells.Days count -> plural count "day" "days"

let private castingText (time: Spells.CastingTime) =
    match time with
    | Spells.Action
    | Spells.Reaction -> "an action"
    | Spells.BonusAction -> "a bonus action"
    | Spells.Longer span -> spanText span

let private rangeText (range: Spells.SpellRange) =
    match range with
    | Spells.Self -> "self"
    | Spells.Touch -> "touch"
    | Spells.Feet feet -> $"{feet} feet"
    | Spells.Miles miles -> plural miles "mile" "miles"
    | Spells.Unlimited -> "unlimited"

let private damageText (damage: Spells.SpellDamage) =
    let modifier = if damage.AddModifier then " + spellcasting modifier" else ""
    $"{Dice.format damage.Dice}{modifier} {lower (string damage.Type)} damage"

/// What a spell does, in one sentence. The power question (#588) reads it too.
let effectText (effect: Spells.SpellEffect) =
    let conditions (list: Condition list) = list |> List.map (string >> lower) |> String.concat " and "

    match effect with
    | Spells.SpellAttack attack ->
        let kind = if attack.Melee then "melee" else "ranged"
        let rays = if attack.Rays > 1 then $"{attack.Rays} {kind} spell attacks" else $"a {kind} spell attack"
        let onHit = if attack.OnHit.IsEmpty then "" else $", and the target is {conditions attack.OnHit}"
        $"It is {rays}: {damageText attack.Damage} on a hit{onHit}."
    | Spells.ForcedSave save ->
        let failed =
            [ yield! save.Damage |> Option.map damageText |> Option.toList
              if not save.OnFail.IsEmpty then
                  $"the target is {conditions save.OnFail}" ]
            |> String.concat " and "

        let half = if save.Half && save.Damage.IsSome then " (half the damage on a success)" else ""
        let outcome = if failed = "" then "" else $": on a failure, {failed}{half}"
        $"It is a {string save.Ability} saving throw{outcome}."
    | Spells.OnHit hit ->
        let swing =
            match hit.Swing with
            | Spells.MeleeOrUnarmed -> "a hit with a melee weapon or an unarmed strike"
            | Spells.AnyWeapon -> "a hit with a weapon"
            | Spells.GuidedWeapon ->
                "one attack with a weapon, which uses the spellcasting ability for its attack and damage"

        let extra =
            hit.Extra
            |> Option.filter (fun damage -> damage.Dice.Count > 0)
            |> Option.map (fun damage ->
                let more =
                    if hit.Bane > 0 then
                        $" ({Dice.format { damage.Dice with Count = hit.Bane }} more to the undead and fiends)"
                    else
                        ""

                $": {damageText damage} more{more}")
            |> Option.defaultValue ""

        let hold =
            hit.Hold
            |> Option.map (fun (ability, given) ->
                $". The target makes a {string ability} saving throw: on a failure, it is {conditions given}, in a fight until the end of its next turn")
            |> Option.defaultValue ""

        let slot = if hit.Swing = Spells.GuidedWeapon then "" else " A miss spends no slot."
        $"It lands with {swing}{extra}{hold}.{slot}"
    | Spells.AutoHit(damage, darts) ->
        $"""It is {plural darts "dart" "darts"} that always hit, each {damageText damage}."""
    | Spells.Healing(dice, addModifier) ->
        let modifier = if addModifier then " + spellcasting modifier" else ""
        $"The target regains {Dice.format dice}{modifier} hit points."
    | Spells.Narrated -> "The story tells what it does."

let private spellText (party: Character list) (key: string) =
    match Spells.tryFind key with
    | None -> None
    | Some spell ->
        let level =
            let school = lower (string spell.School)
            let article = if "aeiou".Contains school[0] then "an" else "a"

            if spell.Level = 0 then
                $"{article} {school} cantrip"
            else
                $"a {ordinal spell.Level}-level {school} spell"

        let duration =
            match spell.Duration with
            | Spells.Instantaneous -> "instantaneous"
            | Spells.UntilDispelled -> "until dispelled"
            | Spells.For span ->
                let ready = span = Spells.Minutes 1 && not (Spells.harms spell)

                (if spell.Concentration then "Concentration, up to " else "")
                + spanText span
                + (if ready then " (ten when it is cast before a fight)" else "")

        let knowers =
            party
            |> List.filter (fun character -> character.Spells |> Option.exists (Set.contains key))
            |> List.map _.Name

        let who =
            match knowers with
            | [] -> "Nobody in the party has it ready."
            | names -> $"""{String.concat " and " names} {(if names.Length = 1 then "has" else "have")} it ready."""

        // Code refuses the cast (`CastSpell.castLanding`, #360, #409).
        let effect =
            if spell.Key = "revivify" then
                "It cannot be cast in this game: nothing brings back the dead. Trying spends no slot."
            else
                Spells.told |> Map.tryFind spell.Key |> Option.defaultWith (fun () -> effectText spell.Effect)

        // The effect is the one at level 1; a damaging cantrip grows with its caster (#360).
        let grows =
            match spell.Scaling with
            | Spells.NoScaling -> ""
            | _ when spell.Level = 0 -> " It does more at character levels 5, 11 and 17."
            | _ -> ""

        let ritual =
            if Spells.rituals.Contains spell.Key then
                " Outside a fight it is cast as a ritual: it takes ten minutes and spends no slot."
            else
                ""

        Some
            $"{spell.Name} is {level}. Casting time {castingText spell.CastingTime}, range {rangeText spell.Range}, duration {duration}. {effect}{grows}{ritual} {who}"

/// The rules of each spell that the question names, for the DM, who has only the names from the sheet (#646). A name that is
/// an everyday word ("is there light?") counts only beside words of magic.
let spellsAsked (party: Character list) (question: string) =
    let isOfMagic =
        Cues.words question |> Set.exists (fun word -> word.StartsWith "spell" || word.StartsWith "cast")

    Spellcasting.namedSpells question
    |> Set.toList
    |> List.filter (fun key ->
        isOfMagic
        || not (Spellcasting.plainWordSpells.Contains key || Spellcasting.everydayNames.Contains key))
    |> List.choose (spellText party)

/// A spell at work now that one of the party cast, or that lies on one of them.
type SpellOn =
    {
        Caster: CharacterId
        Key: string
        On: CharacterId list
        /// "Cora's Bless is on Bram and Mira for 9 more minutes, while Cora keeps it in mind."
        Line: string
    }

/// The spells at work now (evening4, find 5), for the Party page and the table. One that only the story tells is among them
/// while its caster concentrates on it; whom it is on is then not known.
let spellsOn (world: World) : SpellOn list =
    let laid =
        [ for bearer in world.Characters.Values do
              for held in Active.all bearer do
                  match held.Feature with
                  | Spelled(key, caster) when bearer.Life <> Dead ->
                      caster, key, [ bearer.Id ], (held.Ends, held.EndsAfterRound), false
                  | _ -> ()
          for caster in world.Characters.Values do
              match caster.Concentration with
              | Some held ->
                  let bearers =
                      held.Holds
                      |> List.map _.Bearer
                      |> List.distinct
                      |> List.filter (fun id ->
                          world.Characters.TryFind id |> Option.exists (fun bearer -> bearer.Life <> Dead))

                  caster.Id, held.Spell, bearers, (held.Until, held.EndsAfterRound), true
              | None -> () ]

    let left (ends: GameTime option, lastRound: int option) =
        match world.Combat, lastRound, ends with
        | Some combat, Some last, _ when last <= combat.Round -> " until the end of this round"
        | Some combat, Some last, _ when last - combat.Round < 10 -> $" until the end of round {last}"
        | _, _, Some(GameTime at) ->
            match max 1 (at - World.startMinute world) with
            | minutes when minutes < 60 -> $""" for {plural minutes "more minute" "more minutes"}"""
            | minutes -> $""" for about {plural ((minutes + 30) / 60) "more hour" "more hours"}"""
        | _ -> ""

    laid
    |> List.groupBy (fun (caster, key, _, _, _) -> caster, key)
    |> List.choose (fun ((casterId, key), parts) ->
        let on = parts |> List.collect (fun (_, _, on, _, _) -> on) |> List.distinct
        let isOurs = casterId :: on |> List.exists (fun id -> List.contains id world.Party)

        match world.Characters.TryFind casterId, Spells.tryFind key with
        | Some caster, Some spell when isOurs ->
            // The mind's hold says how long, where there is one.
            let _, _, _, ends, _ = parts |> List.last
            let isHeld = parts |> List.exists (fun (_, _, _, _, isHeld) -> isHeld)
            let names = on |> List.map (fun id -> world.Characters[id].Name) |> Names.joinAnd
            let where = if on.IsEmpty then "at work" else $"on {names}"
            let hold = if isHeld then $", while {caster.Name} keeps it in mind" else ""

            Some
                { Caster = casterId
                  Key = key
                  On = on
                  Line = $"{caster.Name}'s {spell.Name} is {where}{left ends}{hold}." }
        | _ -> None)

let private lastingText (world: World) (heroes: Character list) (text: string) =
    let named = spellsNamed text

    let on =
        spellsOn world
        |> List.filter (fun spell -> named.IsEmpty || named |> List.exists (fun other -> other.Key = spell.Key))
        |> List.filter (fun spell ->
            heroes.IsEmpty
            || heroes |> List.exists (fun hero -> hero.Id = spell.Caster || List.contains hero.Id spell.On))

    match on, named, heroes with
    | [], [ spell ], _ -> $"{spell.Name} is not at work now."
    | [], _, [] -> "No spell of the party's is at work now."
    | [], _, _ -> $"""No spell is known to be at work on {heroes |> List.map _.Name |> Names.joinAnd} now."""
    | on, _, _ -> on |> List.map _.Line |> String.concat " "

let private slotsText (character: Character) =
    let pools =
        character.Resources |> Map.toList |> List.filter (fst >> Spellcasting.isSlotPool) |> List.sortBy fst

    if pools.IsEmpty then
        $"{character.Name} casts no spells."
    else
        let level (name: string) =
            if name = Spellcasting.pactPool then
                $"{ordinal (Spellcasting.pactSlotLevel character.Level)}-level pact"
            else
                ordinal (int (name.Substring "spell-slots-".Length)) + "-level"

        let lines = pools |> List.map (fun (name, pool) -> $"{pool.Current} of {pool.Max} {level name}")
        $"""{character.Name} has {String.concat ", " lines} slots left."""

let private hpText (character: Character) =
    let temp = if character.Hp.Temp > 0 then $" (and {character.Hp.Temp} temporary)" else ""

    let life =
        match character.Life with
        | Alive -> ""
        | Down -> " and is down"
        | Dead -> " and is dead"

    $"{character.Name} has {character.Hp.Current} of {character.Hp.Max} hit points{temp}{life}."

let private conditionsText (character: Character) =
    let conditions = character.Conditions |> Map.toList |> List.map (fst >> string >> lower)

    let exhaustion =
        if character.Exhaustion > 0 then [ $"at exhaustion level {character.Exhaustion}" ] else []

    match conditions @ exhaustion with
    | _ when character.Life = Dead -> $"{character.Name} is dead."
    | [] -> $"{character.Name} has no conditions."
    | all -> $"""{character.Name} is {String.concat ", " all}."""

let private spellsText (character: Character) =
    match character.Spells with
    | None -> $"{character.Name} casts no spells."
    | Some keys ->
        let names level =
            keys
            |> Set.toList
            |> List.choose Spells.tryFind
            |> List.filter level
            |> List.map _.Name
            |> List.sort

        let cantrips = names (fun spell -> spell.Level = 0)
        let levelled = names (fun spell -> spell.Level > 0)

        let part title (list: string list) = if list.IsEmpty then [] else [ $"""{title}: {String.concat ", " list}""" ]

        match part "cantrips" cantrips @ part "spells" levelled with
        | [] -> $"{character.Name} has no spells ready."
        | parts -> $"""{character.Name} has {String.concat "; " parts}."""

/// When the uses of a pool come back.
let comeBack (recharge: Recharge) =
    match recharge with
    | OnShortRest -> "They come back on a short or long rest."
    | OnLongRest -> "They come back on a long rest."
    | OneOnShortRest -> "One comes back on a short rest, and all of them on a long rest."
    | Never -> ""

let private poolText (name: string) (character: Character) =
    match character.Resources.TryFind name with
    | Some _ when Features.poolName Features.WildShape = Some name ->
        Some $"This game has no rules for Wild Shape, so {character.Name} has no use of it to spend."
    | Some pool ->
        Some(
            $"{character.Name} has {pool.Current} of {pool.Max} uses of {poolWords name} left. {comeBack pool.Recharge}"
                .Trim()
        )
    | None -> None

/// The class features of a hero: each with its name, and what it does with what to type for it.
let powersOf (character: Character) =
    match character.Class with
    | None -> []
    | Some key ->
        Features.gained
        |> List.filter (fun (owner, from, _) -> owner = key && from <= character.Level)
        |> List.map (fun (_, _, feature) ->
            let name, told = Features.told key character.Level feature
            feature, name, $"{told} {Commands.typedFor character feature}".Trim())

/// The uses left of a feature that has them: " (2 of 3 left)".
let private leftOf (character: Character) (feature: Features.Feature) =
    match Features.poolName feature |> Option.bind character.Resources.TryFind with
    | Some pool when not (Features.unplayed feature) -> $" ({pool.Current} of {pool.Max} left)"
    | _ -> ""

let private powersText (character: Character) =
    let features =
        powersOf character
        |> List.filter (fun (feature, _, _) -> not (Features.unplayed feature))
        |> List.map (fun (feature, name, _) -> name + leftOf character feature)

    [ if not features.IsEmpty then
          $"{character.Name} has {Names.joinAnd features}."
      if character.Spells.IsSome then
          spellsText character
      elif features.IsEmpty then
          $"{character.Name} has no class features." ]
    |> String.concat " "

/// What a feature does for the heroes asked about: who has it, who gets it later and who never does. When none of them has it,
/// those of the party who do are told too. `asked` is the whole party when the question names nobody.
let private powerText (party: Character list) (asked: Character list) name feature (classes: string list) =
    let gainedAt (character: Character) =
        Features.gained
        |> List.tryPick (fun (owner, level, other) ->
            if other = feature && character.Class = Some owner && (classes.IsEmpty || List.contains owner classes) then
                Some(owner, level)
            else
                None)

    let line (character: Character) =
        match gainedAt character with
        | Some(_, level) when level <= character.Level ->
            powersOf character
            |> List.pick (fun (other, own, told) ->
                if other = feature then
                    Some $"{character.Name} has {own}{leftOf character feature}. {told}"
                else
                    None)
        | Some(owner, level) ->
            $"{character.Name} gets {name} at level {level}. {snd (Features.told owner level feature)}"
        | None -> $"{character.Name} does not have {name}."

    let hasIt character = gainedAt character |> Option.exists (fun (_, level) -> level <= character.Level)
    let owners = party |> List.filter hasIt

    let meant =
        if asked.Length < party.Length then
            if List.exists hasIt asked then asked else asked @ owners
        elif owners.IsEmpty then
            party |> List.filter (gainedAt >> Option.isSome)
        else
            owners

    if meant.IsEmpty then
        $"Nobody in the party has {name}."
    else
        meant |> List.map line |> String.concat " "

let private hitDiceText (character: Character) =
    $"{character.Name} has {character.HitDice.Current} of {character.HitDice.Max} hit dice (d{character.HitDie}) left."

/// The answer code gives to a question about the party's sheets, or None when it is for the DM. Asked about named
/// party members, it answers for them; "I", "me" or "my" means `speaker`; otherwise the whole party. A question that
/// names anyone outside the party is the DM's (code never reads another character's sheet).
let answer (world: World) (speaker: CharacterId option) (question: string) : string option =
    let text = lower (Text.straighten (question.Trim()))
    let party = world.Party |> List.choose world.Characters.TryFind

    let outsiders =
        world.Characters.Values
        |> Seq.filter (fun character -> not (world.Party |> List.contains character.Id))
        |> Seq.exists (named text)

    if text = "" || outsiders then
        None
    else
        let namedMembers = party |> List.filter (named text)
        let aboutParty = not namedMembers.IsEmpty || partyWords |> List.exists (mentions text)

        let speakers =
            match namedMembers with
            | [] when [ "i"; "me"; "my"; "am" ] |> List.exists (mentions text) ->
                speaker |> Option.bind world.Characters.TryFind |> Option.toList
            | [] -> party
            | some -> some

        // Nobody to answer for (a first-person question with no speaker): no answer, so the question goes to the DM
        // rather than an empty answer (#146).
        let say (lines: string list) = if lines.IsEmpty then None else Some(String.concat " " lines)
        let each (line: Character -> string) = speakers |> List.map line |> say

        // Of what only some have, those who have it answer: asked of the whole party, or by an "I" who has none (it is the first
        // hero who can act, and the player may mean another).
        let having (has: Character -> bool) =
            let isAnybody = namedMembers.IsEmpty && not speakers.IsEmpty

            match List.filter has speakers, List.filter has party with
            | _ :: _ as some, _ when isAnybody -> some
            | [], (_ :: _ as others) when isAnybody -> others
            | _ -> speakers

        let eachCaster (casts: Character -> bool) (line: Character -> string) = having casts |> List.map line |> say

        match topicOf party aboutParty text with
        | None -> None
        | Some(SpellRules key) -> spellText party key
        | Some HitPoints -> each hpText
        | Some Conditions -> each conditionsText
        | Some HitDice -> each hitDiceText
        | Some Slots -> slotsText |> eachCaster (_.Resources >> Map.exists (fun name _ -> Spellcasting.isSlotPool name))
        | Some Lasting -> Some(lastingText world namedMembers text)
        | Some(Power(name, feature, classes)) -> Some(powerText party speakers name feature classes)
        | Some(NoSuchPower name) -> Some $"This game has no rules for {name}, so no hero has it."
        // A wolf in the party has none of a class, and what it can do is the DM's to say.
        | Some Powers -> speakers |> List.filter (fun hero -> hero.Class.IsSome) |> List.map powersText |> say
        | Some KnownSpells -> spellsText |> eachCaster _.Spells.IsSome
        | Some(Uses name) -> having _.Resources.ContainsKey(name) |> List.choose (poolText name) |> say

// ---------- Facts told at the table (#120) ----------

/// A new fact a DM's answer may set, as the asker writes it (every case an object). Code turns each into an op
/// (`opOf`) that goes through Decide like any other.
type TableFact =
    /// A short fact about the world, by key ("ford-depth" -> "knee-deep in summer").
    | Fact of key: string * value: string
    /// A line of the world's lore.
    | Lore of text: string
    /// Something about a person or thing the party can see, now known ("the ferryman's boat is patched with tar").
    | Describe of target: EntityRef * text: string

/// A told detail added to what was known: a description is never replaced by a table answer.
let private addDetail (known: string) (detail: string) =
    let known = known.TrimEnd()
    let detail = detail.Trim()

    if known = "" then detail
    elif detail = "" || known.Contains(detail, System.StringComparison.OrdinalIgnoreCase) then known
    elif known.EndsWith '.' || known.EndsWith '!' || known.EndsWith '?' then $"{known} {detail}"
    else $"{known}. {detail}"

/// The op a told fact makes. A description gets the detail added to it (the person or thing keeps what it was).
let opOf (world: World) (fact: TableFact) : Op =
    match fact with
    | Fact(key, value) -> SetFact(key, value)
    | Lore text -> AddLore text
    | Describe(Character id as target, text) ->
        let known = world.Characters.TryFind id |> Option.map _.Description |> Option.defaultValue ""
        UpdateDescription(target, addDetail known text)
    | Describe(Item id as target, text) ->
        let known = world.Items.TryFind id |> Option.map _.Description |> Option.defaultValue ""
        UpdateDescription(target, addDetail known text)
    | Describe(target, text) -> UpdateDescription(target, text)

/// The answer given when a fact the DM wanted to tell is refused: nothing is invented.
let cannotTell = "You can't tell from here."

/// What the players can see and so a table answer may describe: the party and the people with them (never anyone
/// hidden), the party's items and what lies here (never anything hidden or destroyed), and the quests.
let visible (world: World) =
    let here = world.PartyLocation

    let characters =
        (world.Party |> List.choose world.Characters.TryFind)
        @ (World.present world |> List.filter (fun character -> not (character.Tags.Contains "hidden")))
        |> List.map _.Id
        |> List.distinct

    let items =
        (world.Party |> List.collect (fun id -> World.itemsHeldBy id world)) @ World.itemsAt here world
        |> List.filter Lookup.inSight
        |> List.map _.Id
        |> List.distinct

    characters, items, world.Quests |> Map.toList |> List.map fst

/// Why code refuses a told fact before Decide sees it: a fact key already set (hidden or not: the answer must not
/// overrule the world, and the reason never says what it holds), something the players cannot see, or any other op.
let private told (world: World) (op: Op) : string list =
    let characters, items, _ = visible world

    match op with
    | SetFact(key, _) when world.Facts.ContainsKey(Slug.ofName key) -> [ "that is already settled" ]
    | SetFact _
    | AddLore _ -> []
    | UpdateDescription(Character id, _) when not (List.contains id characters) -> [ "the party cannot see them" ]
    | UpdateDescription(Item id, _) when not (List.contains id items) -> [ "the party cannot see it" ]
    // A quest's description is its goal: the story sets it, never a table answer.
    | UpdateDescription(Item id, _) when
        world.Items.TryFind id |> Option.exists (fun item -> not (Srd.packContents item.Name).IsEmpty)
        ->
        [ "what a pack holds is counted by the rules" ]
    | UpdateDescription(Quest _, _) -> [ "a quest's goal is the story's to change" ]
    | UpdateDescription _ -> []
    | _ -> [ "a table answer may only set facts, lore or a description" ]

/// A fact the world already holds just as told (the same fact value, lore line or description): nothing to add.
let private restates (world: World) (op: Op) =
    match op with
    | SetFact(key, value) -> world.Facts.TryFind(Slug.ofName key) = Some value
    | AddLore text -> world.Lore |> List.contains text
    | UpdateDescription(Character id, text) ->
        world.Characters.TryFind id |> Option.exists (fun character -> character.Description = text)
    | UpdateDescription(Item id, text) -> world.Items.TryFind id |> Option.exists (fun item -> item.Description = text)
    | _ -> false

/// A description that is only its target's name ("Mira" for Mira, "Shortsword" for her shortsword): it tells nothing
/// (#124: Gemma described the whole party by name on a third of its answers in the live set run).
let private nameOnly (world: World) (fact: TableFact) =
    let bare (text: string) = text.Trim().TrimEnd('.', '!', '?').Trim().ToLowerInvariant()

    match fact with
    | Describe(Character id, text) ->
        world.Characters.TryFind id |> Option.exists (fun character -> bare character.Name = bare text)
    | Describe(Item id, text) -> world.Items.TryFind id |> Option.exists (fun item -> bare item.Name = bare text)
    | _ -> false

/// Words of what somebody pays the party.
let private payWords =
    Regex(
        @"\b(?:rewards?|bount(?:y|ies)|wages?|fees?|pay|pays|paying|paid|payment|promised?s?|owes?|offer(?:s|ed|ing)?)\b",
        RegexOptions.IgnoreCase
    )

/// A question about what somebody pays the party: "What does it pay?", and not "What do we pay?".
let private asksPay =
    Regex(
        @"\b(?:our\s+(?:pay|fee|share|reward|wages?)|the\s+(?:pay|reward|bounty|wages?)|(?:does|do|will|would|did|is|are)\s+(?!(?:we|i|one)\b)(?:[\w'’]+\s+){1,4}(?:pay|paying|offer|offering)|(?:we|us)\s+(?:be|get|been)\s+paid)\b",
        RegexOptions.IgnoreCase
    )

/// Words of a price, which the party pays: "charges 5 gold", "a bed costs 2 gold".
let private priceWords =
    Regex(
        @"\b(?:costs?|charges?|prices?|worth|value|sells?|buys?|each|apiece|per\s+\w+|for\s+(?:a|one)\s+(?:night|bed|room|meal))\b",
        RegexOptions.IgnoreCase
    )

let private coin =
    Regex(@"\b(?:coins?|(?:gold|silver|copper|platinum)\s+pieces?)\b", RegexOptions.IgnoreCase)

/// A sum that somebody pays the party. The DM may guess it wrong ("50 gold" for a job of 5), and a stored fact is read by later pages as true.
let private isPayToParty (world: World) (question: string) (fact: TableFact) =
    let text =
        match fact with
        | Fact(key, value) -> Regex.Replace(key, "[-_]", " ") + ": " + value
        | Lore text
        | Describe(_, text) -> text

    let isAskers =
        world.Hooks
        |> List.exists (fun hook ->
            match hook.Holder with
            | ContactPerson who when hook.Place |> Option.exists _.Told ->
                World.tryCharacter who world
                |> Option.exists (fun asker -> Cues.namesSomeone asker.Name (Id.character who) text)
            | _ -> false)

    (coin.IsMatch text || not (Text.sums text).IsEmpty)
    && not (priceWords.IsMatch text)
    && (payWords.IsMatch text || isAskers || asksPay.IsMatch question)

/// The aside for a DM's answer and the facts it tells: each op is checked against what is known (`told`), then
/// decided against the world like any other op. A detail for a quest is dropped first, and the answer kept: its description is its
/// goal, which the story sets; so is a sum that somebody pays the party (`isPayToParty`). Of the rest all or nothing: if any is refused, the answer becomes `cannotTell`
/// and no fact is set, so the DM never invents what the world contradicts. No dice are drawn and no time passes.
let settle (world: World) (question: string) (answer: string) (facts: TableFact list) : Aside =
    // What only restates the world, or only names who or what it describes, is dropped, not refused: it adds nothing.
    let requested =
        facts
        |> List.filter (function
            | Describe(Quest _, _) -> false
            | fact -> not (nameOnly world fact || isPayToParty world question fact))
        |> List.map (opOf world)
        |> List.filter (restates world >> not)
        |> List.distinct

    let refusedByCode =
        requested
        |> List.choose (fun op ->
            match told world op with
            | [] -> None
            | errors -> Some { Op = op; Errors = errors })

    let events, rejected =
        if refusedByCode.IsEmpty then
            let _, events, rejected = Decide.applyOps (Decide.unchecked (Rng.fixedRolls [])) world requested

            events, rejected
        else
            [], refusedByCode

    // Only facts, lore and descriptions: anything else in the events (there should be nothing) is a refusal too.
    let onlyFacts =
        events
        |> List.forall (function
            | FactSet _
            | LoreAdded _
            | DescriptionUpdated _ -> true
            | _ -> false)

    if rejected.IsEmpty && onlyFacts then
        { Question = question
          Answer = answer
          Requested = requested
          Rejected = []
          Events = events }
    else
        { Question = question
          Answer = cannotTell
          Requested = requested
          Rejected = rejected
          Events = [] }
