/// A spell that takes a Bonus Action and the attack in the same breath (#614, docs/design/bonus-acts.md): "marks the wolf and
/// shoots it" comes from the Interpreter as one order, and code adds the other half from the hero's own words. In doubt nothing
/// is added.
module RPGGen.Core.BonusActs

open System.Text.RegularExpressions

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Before a spell or a blow: not done, or not now ("saves his healing word", "doesn't shoot", "asks Vane to hex").
let private notNow =
    pattern
        @"(?:\b(?:not|cannot|never|no|without|sav(?:es?|ing)|keep(?:s|ing)?|hold(?:s|ing)?|instead\s+of|rather\s+than|refus\w+|avoid\w*|if|unless|until|could|would|might|already|still|next|later|wants?|wish\w*|plans?|ask\w*|tells?|begs?|ready|read(?:ies|ying)|prepar\w*)|n['’]t)\s+(?:(?!(?:and|then|but)\b)[\w'’]+\s+){0,3}$"

/// After a spell's name: it is there already, or comes later.
let private otherTime =
    pattern
        @"^(?:\s+(?:is|was|were|has|had|he|she|they|could|can|would|from)\b|[^,]*\b(?:already|still|later|next\s+(?:turn|round|time))\b)"

/// Before a word for a blow: a thing or somebody else's act ("the shot", "as the robber swings", "before she strikes").
let private notTheirs =
    pattern
        @"(?:\b(?:the|an?|his|her|its|their|my|this|that|every|each)\s+(?:(?!(?:and|then|but|or)\b)[\w'’-]+\s+){0,2}|\b(?:he|she|they|it|who|which|that|to\s+be|being|be)\s+)$"

let private byOther = pattern @"^\s+by\b"

let private blasts = pattern @"\bblast(?:s|ing)?\b"

/// Where the words after a spell or a blow turn to something else.
let private turns = pattern @"[,:]|\b(?:and|then|but|while|before|after)\b"

let private pronounFoe =
    pattern @"^(?:him|her|it|them)\b(?=\s*(?:[,.]|and\b|then\b|but\b|with\b|as\b|for\b|$))"

let private prey = pattern @"^(?:his|her|their|my|its)\s+(?:target|quarry|prey|foe)\b"

/// Words that say a spell without its name.
let private verbs =
    Map [ "hunters-mark", pattern @"\bmark(?:s|ing)?\s+"; "hex", pattern @"\bhex(?:es|ing)\s+" ]

let private nameOf (spell: Spells.SpellData) =
    spell.Name.Split ' '
    |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?"))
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
    | _ -> None

/// The hero's own part of the player's words, clause by clause. "I", or nobody named, is the hero when no other hero knows the
/// spell.
let private ownWords (world: World) (input: string) (hero: Character) (spell: Spells.SpellData) =
    let isOnlyKnower =
        World.heroes world
        |> List.forall (fun other ->
            other.Id = hero.Id || other.Spells |> Option.forall (fun known -> not (known.Contains spell.Key)))

    CastChoice.told world input
    |> List.choose (fun (who, words) ->
        match who with
        | CastChoice.Member id when id = hero.Id -> Some words
        | CastChoice.Speaker when isOnlyKnower -> Some words
        | _ -> None)

/// Where these words cast this spell now: the clause, and what follows the spell.
let private said (world: World) (spell: Spells.SpellData) (words: string) =
    let isMeant (at: int) (rest: string) = not (notNow.IsMatch(words.Substring(0, at)) || otherTime.IsMatch rest)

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
        ownWords world input hero spell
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
    | "spiritual-weapon" -> aimed world foe (segment rest) |> Option.map List.singleton
    | _ when spell.Effect.IsHealing -> friend |> Option.map List.singleton
    | _ when spell.Targets = Spells.SelfOnly -> Some [ hero.Id ]
    | _ -> friend |> Option.defaultValue hero.Id |> List.singleton |> Some

/// The first of the hero's words that match and are theirs to do now, with what follows.
let private deed (kind: Regex) (clauses: string list) =
    clauses
    |> List.tryPick (fun words ->
        kind.Matches words
        |> Seq.tryPick (fun found ->
            let before = words.Substring(0, found.Index)
            let rest = words.Substring(found.Index + found.Length)

            if notNow.IsMatch before || notTheirs.IsMatch before || byOther.IsMatch rest then
                None
            else
                Some rest))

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
    | None, [ only ] -> deed blasts clauses |> Option.map (fun rest -> only, rest)
    | _ -> None

/// The hero's own weapon, or an arrow, going at somebody: "mace for the robber", "sends an arrow after him".
let private swung (world: World) (hero: Character) (clauses: string list) =
    let weapons =
        AttackChoice.offeredWeapons world hero
        |> List.collect (Cues.ownName >> Cues.namingWords)
        |> List.map Regex.Escape
        |> fun own -> String.concat "|" (own @ [ "arrow"; "bolt" ])

    let going = pattern $@"\b(?:{weapons})\s+(?:down\s+)?(?:for|on|at|into|through|against|after)\s+"

    clauses
    |> List.tryPick (fun words ->
        going.Matches words
        |> Seq.tryPick (fun found ->
            let rest = words.Substring(found.Index + found.Length)

            if
                notNow.IsMatch(words.Substring(0, found.Index))
                || not (pronounFoe.IsMatch rest) && (foesIn world (segment rest)).IsEmpty
            then
                None
            else
                Some rest))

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
        deed LetGo.strikes clauses
        |> Option.orElse (swung world hero clauses)
        |> Option.bind atFoe
        |> Option.bind (fun foe ->
            act $"{hero.Name} attacks {World.characterName world foe}" (Attack(foe, Mechanics.weaponInHand world hero)))

/// The orders with the half that the Interpreter left out: a Bonus Action spell beside an attack or a cantrip, or the attack
/// beside a Bonus Action spell. Only for a hero with one act and a free Bonus Action, and only what Core would play now.
let add (world: World) (input: string) (actions: PlannedAction list) =
    let half (hero: Character) (action: PlannedAction) =
        let added kept (order: PlannedAction) = if Mechanics.isUsable world order then kept order else [ action ]

        let withSpell foe =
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
            |> Option.map (added (fun order -> [ order; action ]))

        match action.Kind with
        | Attack(foe, _) -> withSpell (Some foe)
        | Cast(SpellId key, targets) when isBonusCast action.Kind ->
            bonusSpells world input hero
            |> List.tryFind (fun (spell, _, _) -> spell.Key = key)
            |> Option.bind (fun (spell, _, _) -> actBeside world hero (ownWords world input hero spell) action targets)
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
