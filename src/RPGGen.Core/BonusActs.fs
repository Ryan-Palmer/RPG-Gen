/// A spell that takes a Bonus Action and the attack in the same breath (#614, docs/design/bonus-acts.md): "marks the wolf and
/// shoots it" comes from the Interpreter as one order, and code adds the other half from the hero's own words. In doubt nothing
/// is added.
module RPGGen.Core.BonusActs

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Before a spell or a blow: not done, or not now ("saves his healing word", "doesn't shoot", "asks Vane to hex").
let private notNow =
    pattern
        @"(?:\b(?:not|cannot|never|no|without|sav(?:es?|ing)|keep(?:s|ing)?|hold(?:s|ing)?|instead\s+of|rather\s+than|refus\w+|avoid\w*|if|unless|until|could|would|might|already|still|next|later|wants?|wish\w*|plans?|ask\w*|tells?|begs?|ready|read(?:ies|ying)|prepar\w*)|n['’]t)\s+(?:(?!(?:and|then|but|as|while)\b)[\w'’]+\s+){0,8}$"

/// After a spell's name: it is there already, or comes later.
let private otherTime =
    pattern
        @"^(?:\s+(?:is|was|were|has|had|he|she|they|could|can|would|will|from)\b|\s+\w+n['’]t\b|[^,]*\b(?:already|still|later|next\s+(?:turn|round|time))\b)"

/// Before a spell: somebody else's act ("the cultist who cast hex", "before he can hex").
let private others =
    pattern
        @"\b(?:(?:who|which|so|before|until)\b|that\s+(?:cast|had|\w+s)\b|(?:as|while)\s+(?:he|she|they|the|an?)\b)[^,]*$"

/// Before a blow, when it is the hero's next act: the start of the clause, or a word that joins it to what they did.
let private joined =
    pattern @"(?:^\W*(?:[\w'’-]+\s+)?|[,:+&-]\s*|\b(?:and|then|also|I)\s+)(?:(?:I|also|then|now|just|\w+ly)\s+){0,2}$"

/// Between a spell and a blow: words that may bring in somebody else ("so he can strike", "everyone else attacks").
let private somebody =
    pattern @"\b(?:so|who|which|he|she|they|every(?:one|body)|some(?:one|body)|others?|before|until)\b"

let private questions = pattern @"[^.!?;\r\n]*\?"

/// Spells whose names are everyday words: only "casts sanctuary" is the spell.
let private everyday = set [ "sanctuary"; "magic-weapon"; "jump" ]

let private casting = pattern @"\bcast(?:s|ing)?\s+(?:(?:his|her|their|my|an?)\s+)?$"

let private shots =
    pattern @"\b(?:shoots?|shooting|shot|fir(?:es?|ing)|loos(?:es?|ing)|arrows?|bolts?)\b"

let private byOther = pattern @"^\s+by\b"

let private blasts = pattern @"\bblast(?:s|ing)?\b"

/// Where the words after a spell or a blow turn to something else.
let private turns = pattern @"[,:]|\b(?:and|then|but|while|before|after)\b"

let private pronounFoe =
    pattern @"^(?:him|her|it|them)\b(?=\s*(?:[,.]|and\b|then\b|but\b|with\b|as\b|for\b|$))"

let private prey = pattern @"^(?:his|her|their|my|its)\s+(?:target|quarry|prey|foe)\b"

/// Words that say a spell without its name.
let private verbs =
    Map
        [ "hunters-mark", pattern @"\bmark(?:s|ing)?\s+(?!(?:how|where|when|what|which|who|that|why)\b)"
          "hex", pattern @"\bhex(?:es|ing)\s+" ]

let private nameOf (spell: Spells.SpellData) =
    spell.Name.Split ' '
    |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?").Replace("Eldritch", "Eldrit?ch"))
    |> String.concat @"\s*"
    |> fun words -> pattern $@"\b{words}\b"

let private segment (words: string) =
    let turn = turns.Match words
    if turn.Success then words.Substring(0, turn.Index) else words

let private isFoe (person: Character) = person.Kind = NonPlayer && person.Attitude = Hostile && person.Life = Alive

let private foesHere (world: World) = World.present world |> List.filter isFoe

/// The foes these words name, by their name or by what they are ("the skeleton").
let private foesIn (world: World) (words: string) =
    foesHere world
    |> List.filter (fun foe ->
        Cues.namesSomeone foe.Name (Id.character foe.Id) words
        || foe.StatBlock
           |> Option.exists (fun block -> Cues.hasWord (block.Replace('-', ' ')) (words.ToLowerInvariant())))
    |> List.map _.Id

/// The foe meant: the one these words name, else `otherwise`.
let private aimed (world: World) (otherwise: CharacterId option) (words: string) =
    match foesIn world words, otherwise with
    | [], _ -> otherwise
    | named, Some foe when List.contains foe named -> otherwise
    | [ one ], _ -> Some one
    // Two, and nothing else to go by: the one named first; of two alike ("the wolf"), the one whose whole name is said.
    | first :: _, None ->
        let spoken = words.ToLowerInvariant()
        let name id = (World.characterName world id).ToLowerInvariant()

        let nearest =
            [ for word in Regex.Matches(words, @"\S+") -> foesIn world (words.Substring(0, word.Index + word.Length)) ]
            |> List.tryFind (_.IsEmpty >> not)
            |> Option.defaultValue [ first ]

        nearest
        |> List.filter (fun id -> Cues.hasWord (name id) spoken)
        |> List.sortByDescending (fun id -> (name id).Length)
        |> List.tryHead
        |> Option.orElse (List.tryHead nearest)
    | _ -> None

/// The hero's own part of the player's words, clause by clause. "I", or nobody named, is the hero when no other hero knows the
/// spell or has the power. A question is no order.
let private ownWords (world: World) (input: string) (hero: Character) (isAble: Character -> bool) =
    let isOnlyKnower =
        World.heroes world |> List.forall (fun other -> other.Id = hero.Id || not (isAble other))

    CastChoice.told world (questions.Replace(Cues.outsideQuotes input, " "))
    |> List.choose (fun (who, words) ->
        match who with
        | CastChoice.Member id when id = hero.Id -> Some words
        | CastChoice.Speaker when isOnlyKnower -> Some words
        | _ -> None)

let private knows (spell: Spells.SpellData) (hero: Character) =
    hero.Spells |> Option.exists (fun known -> known.Contains spell.Key)

/// Where these words cast this spell now: the clause, and what follows the spell.
let private said (world: World) (spell: Spells.SpellData) (words: string) =
    let isMeant (at: int) (rest: string) =
        let before = words.Substring(0, at)

        not (notNow.IsMatch before || others.IsMatch before || otherTime.IsMatch rest)
        && (not (everyday.Contains spell.Key) || casting.IsMatch before)

    let named =
        if (Spellcasting.namedSpells words).Contains spell.Key then
            Some((nameOf spell).Match words)
        else
            None
        |> Option.filter _.Success

    let byVerb =
        verbs.TryFind spell.Key
        |> Option.bind (fun verb ->
            verb.Matches words
            |> Seq.tryFind (fun found ->
                let rest = words.Substring(found.Index + found.Length)
                pronounFoe.IsMatch rest || prey.IsMatch rest || not (foesIn world (segment rest)).IsEmpty))

    named
    |> Option.orElse byVerb
    |> Option.map (fun found -> found.Index, words.Substring(found.Index + found.Length))
    |> Option.filter (fun (at, rest) -> isMeant at rest)
    |> Option.map (fun (_, rest) -> words, rest)

/// The spells of this hero that take a Bonus Action and that the words cast now, each with its clause and what follows it.
let private bonusSpells (world: World) (input: string) (hero: Character) =
    let isHeld (spell: Spells.SpellData) = hero.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)

    hero.Spells
    |> Option.defaultValue Set.empty
    |> Set.toList
    |> List.filter (fun key -> isBonusCast (Cast(SpellId key, [])))
    |> List.choose Spells.tryFind
    |> List.filter (isHeld >> not)
    |> List.choose (fun spell ->
        ownWords world input hero (knows spell)
        |> List.tryPick (said world spell)
        |> Option.map (fun (words, rest) -> spell, words, rest))

let private self = pattern @"\b(?:my|him|her|them)sel(?:f|ves)\b|\b(?:on|to|for)\s+me\b"

/// Whom the spell is cast on. None: the words leave it in doubt.
let private targetsOf (world: World) (hero: Character) (foe: CharacterId option) (spell: Spells.SpellData) words rest =
    let friends (text: string) =
        World.present world
        |> List.filter (fun person ->
            person.Id <> hero.Id
            && person.Life <> Dead
            && (List.contains person.Id world.Party || person.Attitude = Friendly)
            && Cues.namesSomeone person.Name (Id.character person.Id) text)
        |> List.map _.Id

    let friend =
        match friends (segment rest), friends words with
        | [ one ], _ -> Some one
        | [], _ when self.IsMatch(segment rest: string) -> Some hero.Id
        | [], [ one ] -> Some one
        | _ -> None

    match spell.Key with
    | "mass-healing-word" ->
        World.heroes world
        |> List.filter (fun other -> other.Life <> Dead && other.Hp.Current < other.Hp.Max)
        |> List.truncate 6
        |> function
            | [] -> None
            | hurt -> Some(hurt |> List.map _.Id)
    | "hunters-mark"
    | "hex"
    | "spiritual-weapon" when (friends (segment rest)).IsEmpty ->
        aimed world foe (segment rest)
        // "Curses the robber with a hex": the foe stands before the spell.
        |> Option.orElseWith (fun () -> foesIn world words |> List.tryExactlyOne)
        |> Option.map List.singleton
    | "hunters-mark"
    | "hex"
    | "spiritual-weapon" -> None
    | _ when spell.Effect.IsHealing -> friend |> Option.map List.singleton
    | _ when spell.Targets = Spells.SelfOnly -> Some [ hero.Id ]
    | _ -> friend |> Option.defaultValue hero.Id |> List.singleton |> Some

/// The first of the hero's words that match and are theirs to do now: the clause, and what follows. `isTheirs` reads what stands
/// before it.
let private deed (kind: Regex) (isTheirs: string -> bool) (clauses: string list) =
    clauses
    |> List.tryPick (fun words ->
        kind.Matches words
        |> Seq.tryPick (fun found ->
            let before = words.Substring(0, found.Index)
            let rest = words.Substring(found.Index + found.Length)

            if notNow.IsMatch before || somebody.IsMatch before || byOther.IsMatch rest || not (isTheirs before) then
                None
            else
                Some(words, rest)))

/// The cantrip these words throw: one named, or for "blasts" Eldritch Blast, or the hero's only one that strikes.
let private cantripIn (hero: Character) (clauses: string list) =
    let striking =
        hero.Spells
        |> Option.defaultValue Set.empty
        |> Set.toList
        |> List.choose Spells.tryFind
        |> List.filter (fun spell -> spell.Level = 0 && spell.CastingTime = Spells.Action && Spells.harms spell)

    let named =
        striking
        |> List.tryPick (fun spell ->
            clauses
            |> List.tryPick (fun words ->
                let found = (nameOf spell).Match words

                if found.Success && not (notNow.IsMatch(words.Substring(0, found.Index))) then
                    Some(spell, words.Substring(found.Index + found.Length))
                else
                    None))

    let blasting =
        match striking |> List.filter (fun spell -> spell.Key = "eldritch-blast") with
        | [] -> striking |> List.filter _.Effect.IsSpellAttack
        | known -> known

    match named, blasting with
    | Some _, _ -> named
    | None, [ only ] -> deed blasts joined.IsMatch clauses |> Option.map (fun (_, rest) -> only, rest)
    | _ -> None

/// The hero's own weapon, or an arrow, going at somebody: "mace for the robber", "sends an arrow after him".
let private swung (world: World) (hero: Character) (clauses: string list) =
    let weapons =
        AttackChoice.offeredWeapons world hero
        |> List.collect (Cues.ownName >> Cues.namingWords)
        |> List.map Regex.Escape
        |> fun own -> String.concat "|" (own @ [ "arrow"; "bolt" ])

    let going = pattern $@"\b(?:{weapons})\s+(?:down\s+)?(?:for|on|at|into|through|against|after)\s+"

    deed going (fun _ -> true) clauses
    |> Option.filter (fun (_, rest) -> pronounFoe.IsMatch rest || not (foesIn world (segment rest)).IsEmpty)

/// The weapon that these words strike with: one of the hero's that they name, one that shoots for a shot, else the one in hand.
let private weaponFor (world: World) (hero: Character) (words: string) =
    let own = AttackChoice.offeredWeapons world hero

    let shoots (item: Item) =
        match item.Kind with
        | Weapon key -> Srd.tryWeapon key |> Option.exists _.Ranged
        | _ -> false

    own
    |> List.tryFind (Cues.namesThing words)
    |> Option.orElse (if shots.IsMatch words then List.tryFind shoots own else None)
    |> Option.map _.Id
    |> Option.orElse (Mechanics.weaponInHand world hero)

/// The act that goes with a Bonus Action spell given alone, at the foe named, else at the one the spell is on, else at the only
/// one here.
let private actBeside (world: World) (hero: Character) clauses (order: PlannedAction) (targets: CharacterId list) =
    let foes = foesHere world |> List.map _.Id
    let marked = targets |> List.tryFind (fun id -> List.contains id foes)
    let atFoe rest = aimed world (marked |> Option.orElse (List.tryExactlyOne foes)) (segment rest)

    let act told kind =
        Some
            { order with
                Intent = told
                Kind = kind }

    match cantripIn hero clauses with
    | Some(cantrip, rest) ->
        atFoe rest
        |> Option.bind (fun foe ->
            act
                $"{hero.Name} casts {cantrip.Name} at {World.characterName world foe}"
                (Cast(SpellId cantrip.Key, [ foe ])))
    | None ->
        deed LetGo.strikes joined.IsMatch clauses
        |> Option.orElse (swung world hero clauses)
        |> Option.bind (fun (words, rest) -> atFoe rest |> Option.map (fun foe -> words, foe))
        |> Option.bind (fun (words, foe) ->
            // The player's words with it: they tell a throw from a blow.
            act
                $"{hero.Name} attacks {World.characterName world foe}: {words.Trim()}"
                (Attack(foe, weaponFor world hero words)))

/// The spell that the hero's words cast now, as an order. `foe`: the one it is for when the words name none.
let private spellOrder world input (hero: Character) foe (action: PlannedAction) =
    bonusSpells world input hero
    |> List.tryPick (fun (spell, words, rest) ->
        targetsOf world hero foe spell words rest
        |> Option.map (fun targets ->
            let on =
                match targets with
                | [ one ] when one = hero.Id -> ""
                | targets -> $" on {targets |> List.map (World.characterName world) |> Names.joinAnd}"

            { action with
                Intent = $"{hero.Name} casts {spell.Name}{on}"
                Kind = Cast(SpellId spell.Key, targets) }))

/// The orders with the half that the Interpreter left out: a Bonus Action spell beside an attack or a cantrip, or the attack
/// beside a Bonus Action spell. Only for a hero with one act and a free Bonus Action, and only what Core would play now.
let private addHalf (world: World) (input: string) (actions: PlannedAction list) =
    let half (hero: Character) (action: PlannedAction) =
        let added kept (order: PlannedAction) = if Mechanics.isUsable world order then kept order else [ action ]

        let withSpell foe =
            spellOrder world input hero foe action |> Option.map (added (fun order -> [ order; action ]))

        match action.Kind with
        | Attack(foe, _) -> withSpell (Some foe)
        | Cast(SpellId key, targets) when isBonusCast action.Kind ->
            bonusSpells world input hero
            |> List.tryFind (fun (spell, _, _) -> spell.Key = key)
            |> Option.bind (fun (spell, _, _) ->
                actBeside world hero (ownWords world input hero (knows spell)) action targets)
            |> Option.map (added (fun order -> [ action; order ]))
        | Cast(SpellId key, targets) when Spells.tryFind key |> Option.exists (fun spell -> spell.Level = 0) ->
            withSpell (targets |> List.tryFind (fun id -> world.Characters.TryFind id |> Option.exists isFoe))
        | _ -> None

    let isAlone (action: PlannedAction) =
        actions
        |> List.forall (fun other ->
            other = action || other.Actor <> action.Actor || isWithBlow other.Kind || isFree other.Kind)

    actions
    |> List.collect (fun action ->
        match world.Characters.TryFind action.Actor with
        | Some hero when List.contains hero.Id world.Party && isAlone action ->
            half hero action |> Option.defaultValue [ action ]
        | _ -> [ action ])

/// Core's own words for a spell that the hero cannot cast (`Spellcasting.unknownReason`).
let private trueReason =
    pattern @"\(a level \d|\bdoes(?:\s+not|n['’]t)\s+know\b|\bcasts\s+no\s+spells\b"

/// A refusal that is about the casting ("cannot cast two spells in one round"), not about something else in the words.
let private ofCasting =
    Cues.wholeWords [ "cast(?:s|ing)?"; "spells?"; "magic"; "actions?"; "rounds?"; "turn"; "slots?" ]

/// Just before a spell's name, when the words order it: "casts", "speaks a", "Odo:", or the start of the clause.
let private ordering =
    pattern
        @"(?:^\W*(?:[\w'’-]+\W+)?|:\s*|\b(?:cast|speak|call|whisper|say|pray|utter|give|send|use|put|lay|shout|sing|murmur)(?:s|ing)?\s+(?:out\s+|on\s+)?(?:(?:an?|the|his|her|their|my)\s+)?)$"

/// A refusal, or an easy check in a fight, that stands where the hero's own words cast a Bonus Action spell becomes the cast
/// (#614): "Vane cannot cast two spells in one round" for one Hex cost him the turn. Only a spell that Core would play now: a
/// true refusal stands, also one about another spell.
let private unrefuse (world: World) (input: string) (actions: PlannedAction list) =
    let foeOf (hero: Character) =
        actions
        |> List.tryPick (fun other ->
            match other.Kind with
            | Attack(foe, _)
            | Cast(_, foe :: _) when other.Actor = hero.Id -> Some foe
            | _ -> None)
        |> Option.orElse (foesHere world |> List.map _.Id |> List.tryExactlyOne)

    let isOrdered hero (spell: Spells.SpellData) =
        ownWords world input hero (knows spell)
        |> List.exists (fun words ->
            let found = (nameOf spell).Match words
            found.Success && ordering.IsMatch(words.Substring(0, found.Index)))

    let stoodFor (hero: Character) (spell: Spells.SpellData) (action: PlannedAction) =
        match action.Kind with
        | Impossible reason ->
            // "Cannot cast Fireball": about that spell. Only just after "cast", for "command" and "shield" are spells too.
            let isAboutAnother =
                Spells.spells
                |> List.exists (fun other ->
                    not (knows other hero)
                    && reason.Contains($"cast {other.Name}", System.StringComparison.OrdinalIgnoreCase))

            (nameOf spell).IsMatch reason
            || (ofCasting.IsMatch reason && not isAboutAnother && not (trueReason.IsMatch reason))
        | Check(_, asked, (VeryEasy | Easy), _, _) when world.Combat.IsSome ->
            let isInItsPlace =
                match asked with
                | SkillCheck(Religion | Arcana) -> true
                | SkillCheck Medicine
                | AbilityCheck Wisdom -> spell.Effect.IsHealing
                | _ -> false

            isInItsPlace && isOrdered hero spell
        | _ -> false

    /// The cast in place of this order, and the hero's other orders that it answers too.
    let mend (action: PlannedAction) =
        option {
            let! hero = world.Characters.TryFind action.Actor
            let isTheirs = List.contains hero.Id world.Party

            let isCast = actions |> List.exists (fun other -> other.Actor = hero.Id && isBonusCast other.Kind)
            do! Some() |> Option.filter (fun () -> isTheirs && not isCast)
            let! order = spellOrder world input hero (foeOf hero) action

            let! spell =
                match order.Kind with
                | Cast(SpellId key, _) -> Spells.tryFind key
                | _ -> None

            let! first = actions |> List.tryFind (fun other -> other.Actor = hero.Id && stoodFor hero spell other)
            do! Some() |> Option.filter (fun () -> Mechanics.isUsable world order)

            return!
                if obj.ReferenceEquals(first, action) then Some [ order ]
                elif action.Kind.IsImpossible && stoodFor hero spell action then Some []
                else None
        }

    actions |> List.collect (fun action -> mend action |> Option.defaultValue [ action ])

/// The words that name a power used with a blow (#614). "Stunned", "the stun" and "the robber's reckless swing" name none.
let private namings =
    [ "stunning-strike",
      pattern @"\bstunn?ing\s+(?:strike|blow|fist|palm|hit)\b|(?<!\b(?:the|an?|that|this)\s+)\bstuns?\b"
      "reckless-attack",
      pattern
          @"\brec?kless?ly\b|(?<!['’]s\s+|\bthe\s+)\breckless\s+(?:attack|swing|blow|strike|abandon)s?\b|\b(?:goes|going|go)\s+reckless\b"
      "rage",
      pattern
          @"\brages\b|\b(?:into|enters?|starts?|giv(?:es?|ing)\s+in\s+to|flies\s+in)\s+(?:(?:an?|her|his|their|my)\s+)?(?:(?!its\b)\w+\s+)?rage\b|(?:^\W*(?:(?!(?:her|his|their|my|the|its|in|with)\b)[\w-]+\W+)?|\b(?:I|and|then)\s+)rage\b(?=\s*(?:[,:!+]|and\b))"
      "steady-aim", pattern @"\bstead(?:y|ys|ies|ying)\s+(?:\w+\s+){0,2}aim\b" ]

/// Before a power's name: not done, or somebody else's. Shorter than `notNow`: to stand still, or "if it lands", is part of it.
let private notUsed =
    pattern
        @"(?:\b(?:not|cannot|never|no|without|sav(?:es?|ing)|keep(?:s|ing)?|holds?\s+(?:back|off)|instead\s+of|rather\s+than|refus\w+|avoid\w*|unless|until|could|would|might|already|ask\w*|tells?|meant|attempts?|shak(?:es?|ing)\s+off|sees|watch(?:es|ing)|duck(?:s|ing)|dodg(?:es|ing))|n['’]t)\s+(?:(?!(?:and|then|but|as|while)\b)[\w'’]+\s+){0,8}$"

/// After a power's name: another time.
let private usedLater = pattern @"^[^,]*\b(?:later|(?:last|next)\s+(?:turn|round|time))\b"

/// The powers that a hero's own words name beside their attack, when the Interpreter gave the blow alone.
let private withPowers (world: World) (input: string) (actions: PlannedAction list) =
    let named (hero: Character) (key: string, naming: Regex) =
        let entry = (Features.tryUsable key).Value
        let has (other: Character) = Features.canUse other.Class other.Level entry
        let order = UseFeature(FeatureId key, None)

        let isGiven =
            actions |> List.exists (fun other -> other.Actor = hero.Id && usableOf other.Kind = Some entry)

        let isNamed () =
            ownWords world input hero has
            |> List.exists (fun words ->
                naming.Matches words
                |> Seq.exists (fun found ->
                    let before = words.Substring(0, found.Index)

                    // "The robber tries to stun Shen": the foe does it.
                    let doer = Regex.Match(before, @"^\W*[\w'’-]+(?:\s+[\w'’-]+)?").Value

                    (foesIn world doer).IsEmpty
                    && not (notUsed.IsMatch before || others.IsMatch before)
                    && not (usedLater.IsMatch(words.Substring(found.Index + found.Length)))))

        // "Rages on" with none left, or in a rage already, is the blow alone. A Focus Point that is spent is told.
        let isOver =
            entry.Feature = Features.Rage && (Sheet.raging hero || (Mechanics.featureReady hero entry).IsError)

        if has hero && not isGiven && not isOver && isNamed () then Some order else None

    let isFirstBlow (action: PlannedAction) =
        actions
        |> List.tryFind (fun other -> other.Actor = action.Actor && other.Kind.IsAttack)
        |> Option.exists (fun first -> obj.ReferenceEquals(first, action))

    actions
    |> List.collect (fun action ->
        match action.Kind, world.Characters.TryFind action.Actor with
        | Attack _, Some hero when List.contains hero.Id world.Party && isFirstBlow action ->
            action
            :: (namings |> List.choose (named hero) |> List.map (fun kind -> { action with Kind = kind }))
        | _ -> [ action ])

/// What the hero's own words tell and the Interpreter's orders leave out or refuse: a Bonus Action spell in place of a false
/// refusal, the other half of a spell and a blow, and the powers named beside an attack.
let add (world: World) (input: string) (actions: PlannedAction list) =
    actions |> unrefuse world input |> addHalf world input |> withPowers world input
