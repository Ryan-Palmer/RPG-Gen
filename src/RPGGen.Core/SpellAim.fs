/// Whom a spell lands on (docs/design/magic-read.md). The Interpreter gives ids from a list, and gives too many, the caster,
/// a bystander for a spell on a thing, or nobody. What is refused here costs no slot.
module RPGGen.Core.SpellAim

open System.Text.RegularExpressions

/// Told spells that work on a thing or a place: a person in the answer is only who stands there.
let private onThings =
    set
        [ "light"
          "dancing-lights"
          "mage-hand"
          "mending"
          "minor-illusion"
          "prestidigitation"
          "thaumaturgy"
          "druidcraft"
          "elementalism"
          "fog-cloud"
          "goodberry" ]

let private ofTheMind = set [ Blinded; Charmed; Frightened; Incapacitated; Paralyzed; Unconscious ]

/// Works on a creature alone: with nobody to work on it does nothing. Fire burns a crate, and a web fills a passage.
let private needsCreature (spell: Spells.SpellData) =
    match spell.Effect with
    | Spells.ForcedSave { Damage = Some damage } -> damage.Type = Psychic
    | Spells.ForcedSave save -> save.OnFail |> List.exists ofTheMind.Contains
    | _ -> false

/// Never more than one creature, from any slot.
let private onOne (spell: Spells.SpellData) =
    match spell.Targets, spell.Effect with
    | _, Spells.SpellAttack attack -> attack.Rays = 1 && spell.Scaling <> Spells.ExtraRay
    | Spells.Creatures 1, (Spells.ForcedSave _ | Spells.Healing _) -> spell.Scaling <> Spells.ExtraTarget
    | _ -> false

/// The spell's name as an act writes it, "Hunter's Mark" or "hunters-mark", and that it is cast at something.
let private castAt (spell: Spells.SpellData) =
    let name =
        spell.Name.Split ' '
        |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?"))
        |> String.concat @"[\s-]+"

    $@"{name}\s+(?:straight\s+)?(?:on|upon|at|against)\s+"

/// The act says at what or on whom the spell is cast.
let private isAimed (spell: Spells.SpellData) (intent: string) =
    (Cues.wholeWords [ castAt spell + @"\w+" ]).IsMatch intent

/// What stands straight after the spell's name: "Cure Wounds on ...", "Guiding Bolt at the ...". A name or a "herself" anywhere else
/// in the act shows nothing of whom the spell is for.
let private isStraightAt (spell: Spells.SpellData) (whom: string) (intent: string) =
    (Cues.wholeWords [ $@"{castAt spell}(?:(?:the|an?|this|that)\s+)?(?:{whom})(?!['’])" ]).IsMatch intent

let private isOnSelf (spell: Spells.SpellData) = isStraightAt spell "herself|himself|themself|themselves|itself|myself"

/// After a name, no more of one: "at the guard dog" is not at the guard.
let private nameEnds =
    @"(?=\s*(?:$|[.,;:!?)]|(?:and|or|but|who|while|as|to|with|for|in|on|at|from|by|before|after|until|when|so|over|near|behind)\b))"

/// By the whole name, or by a word of it that is not in the caster's.
let isOn (actor: Character) (spell: Spells.SpellData) (intent: string) (person: Character) =
    let own = Cues.words actor.Name

    let words =
        Cues.namingWords person.Name
        |> List.ofSeq
        |> List.filter (fun word -> not (own.Contains(word.ToLowerInvariant())))

    let name = person.Name :: words |> List.map Regex.Escape |> String.concat "|"

    // A foe struck by half a name is a foe all the same.
    let ending = if person.Kind = NonPlayer && person.Attitude <> Hostile then nameEnds else ""

    isStraightAt spell $"(?:{name}){ending}" intent

/// Is somebody who is here named after the spell: "Cure Wounds on Lysa and then on Bram"?
let namesAfter (world: World) (text: string) (spell: Spells.SpellData) (actor: CharacterId) =
    let after =
        Regex.Match(text, castAt spell + "(?<rest>.*)$", RegexOptions.IgnoreCase ||| RegexOptions.Singleline)

    World.present world
    |> List.exists (fun person ->
        person.Id <> actor
        && Cues.namesSomeone person.Name (Id.character person.Id) after.Groups["rest"].Value)

/// What the act says the spell is cast at, up to the next clause or place, each thing or person of a list on its own: "at the
/// guard and Nan while the wolf sleeps" gives "the guard" and "Nan". Each as its words, whose it is left out.
let private aimedAt (spell: Spells.SpellData) (intent: string) : string list list =
    let after = Regex.Match(intent, castAt spell + @"(?<aim>[^.;:!?]*)", RegexOptions.IgnoreCase)

    let clause =
        Regex.Split(
            after.Groups["aim"].Value,
            @"\b(?:while|as|to|but|who|whom|whose|that|which|where|so|before|after|until|when|near|behind|beside|over|by|with|for|in|on|at|from|of|under|above|inside|outside|across|through|past|between|around)\b",
            RegexOptions.IgnoreCase
        )

    Regex.Split(clause[0], @",|\band\b|\bor\b")
    |> Array.map (fun part ->
        Regex.Matches(part.ToLowerInvariant(), @"[a-z0-9]+(?:['’]s?)?") |> Seq.map _.Value |> List.ofSeq)
    |> Array.filter (List.isEmpty >> not)
    |> List.ofArray

/// The act says that the spell is cast at them, alone or in a list: "at the frightened guard", not "at the guard's lantern" nor
/// "at the lock while the guard looks away".
let private isAimedAt (actor: Character) (spell: Spells.SpellData) (intent: string) (person: Character) =
    let own = Cues.words actor.Name

    let names =
        Cues.namingWords (person.Name.ToLowerInvariant())
        |> List.ofSeq
        |> List.filter (own.Contains >> not)
        |> List.collect (fun word -> [ word; word + "s"; word + "es" ])

    RightTarget.isMarked intent person
    || isOn actor spell intent person
    || aimedAt spell intent |> List.exists (fun aim -> List.contains (List.last aim) names)

/// The caster is in the list of whom it is cast on: "on Bram and herself".
let private isWithSelf (actor: Character) (spell: Spells.SpellData) (intent: string) =
    let own =
        Cues.words actor.Name + set [ "herself"; "himself"; "themself"; "themselves"; "itself"; "myself" ]

    aimedAt spell intent |> List.exists (fun aim -> own.Contains(List.last aim))

/// Words for somebody, beside the kinds and roles of `Names.isGeneric`.
let private somebody =
    set
        [ "him"
          "her"
          "them"
          "it"
          "everyone"
          "everybody"
          "someone"
          "somebody"
          "anyone"
          "people"
          "crowd"
          "men"
          "women"
          "child"
          "children"
          "boy"
          "girl"
          "foe"
          "enemy"
          "enemies"
          "attacker"
          "leader" ]

/// The act says that the spell is cast at a thing: at nobody of this story, and at no word for a person.
let private isAtThing (world: World) (actor: Character) (spell: Spells.SpellData) (intent: string) =
    let isPerson (word: string) =
        [ word; word.TrimEnd 's' ]
        |> List.exists (fun word -> somebody.Contains word || Names.isGeneric word)

    let aims = aimedAt spell intent

    not aims.IsEmpty
    && not (isPerson (List.last aims.Head))
    && not (world.Characters.Values |> Seq.exists (isAimedAt actor spell intent))

/// Who only stands by in the act, wherever it names them: "as the guard turns", "beside the guard".
let private standsBy (person: Character) (intent: string) =
    let names =
        person.Name :: List.ofSeq (Cues.namingWords person.Name)
        |> List.map Regex.Escape
        |> String.concat "|"

    let count (pattern: string) = (Cues.wholeWords [ pattern ]).Matches(intent).Count
    let by = count $@"(?:while|as|when|before|until|behind|beside|near|past)\s+(?:the\s+)?(?:{names})"
    by > 0 && by = count $"(?:{names})"

let private named (person: Character) (intent: string) = Cues.namesSomeone person.Name (Id.character person.Id) intent

let private ofFriend =
    Cues.wholeWords [ "(?:his|her|their|the|a) (?:own )?(?:friend|companion|ally|comrade)s?" ]

/// Words for a foe that is not named, and not one that only stands by: "at the creature", not "at the barrel beside the creature".
let private ofAFoe =
    Regex(
        @"(?<!\b(?:while|as|when|before|until|behind|beside|near|past|from)\s+)\b(?:the|this|that|these|those)\s+(?:[\w-]+\s+)?(?:creature|monster|beast|horror|foe|attacker|intruder|assailant|enemy|enemie)s?\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The act's words cast the spell on the caster, or on a friend without a name.
let isOnFriend (spell: Spells.SpellData) (intent: string) = isOnSelf spell intent || ofFriend.IsMatch intent

/// The act's words cast the spell at a thing, on the caster or on a friend. `world`: with a new foe in it, whose name is no thing's.
let isAtNoFoe (world: World) (actor: Character) (spell: Spells.SpellData) (intent: string) =
    isOnFriend spell intent || isAtThing world actor spell intent

/// The act's words send a harmful spell at this one foe, whomever the answer lists: they name them, or say "the creature", and do
/// not say that it is cast at a thing, on the caster or on a friend, nor that the foe only stands by.
let isMeantFor (world: World) (actor: Character) (spell: Spells.SpellData) (intent: string) (foe: Character) =
    let isNamed = named foe intent && not (standsBy foe intent)

    (isNamed || ofAFoe.IsMatch intent) && not (isAtNoFoe world actor spell intent)

/// The words of a cast that say nothing of whom it is for.
let private ofCasting =
    set
        [ "a"
          "an"
          "the"
          "and"
          "cast"
          "casts"
          "casting"
          "uses"
          "spell"
          "heal"
          "heals"
          "healing"
          "on"
          "party"
          "everyone"
          "all" ]

/// The act says that the spell is cast, and nothing of whom it is for.
let private isPlain (actor: Character) (intent: string) (spell: Spells.SpellData) =
    (Cues.words intent - Cues.words actor.Name - Cues.words spell.Name - Cues.words spell.Key - ofCasting).IsEmpty

/// Whom healing is for when the answer names nobody: the caster ("on herself"), or, when the act says nothing of whom it is
/// for, those who are hurt, if the spell reaches them all. In doubt nobody, and the slot is kept.
let private inNeed (world: World) (actor: Character) (intent: string) (spell: Spells.SpellData) =
    let count =
        match spell.Targets with
        | Spells.Creatures count -> count
        | _ -> System.Int32.MaxValue

    let isHurt (person: Character) =
        person.Location = actor.Location && person.Life <> Dead && person.Hp.Current < person.Hp.Max

    let hurt = world.Party |> List.choose world.Characters.TryFind |> List.filter isHurt

    if isOnSelf spell intent then
        if isHurt actor then [ actor.Id ] else []
    elif isPlain actor intent spell && hurt.Length <= count then
        hurt |> List.map _.Id
    elif count = 1 then
        hurt
        |> List.filter (fun person -> person.Id <> actor.Id && isOn actor spell intent person)
        |> List.map _.Id
        |> List.truncate 1
    else
        []

/// The foes the caster can see here.
let private foes (world: World) (actor: Character) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Kind = NonPlayer
        && person.Location = actor.Location
        && person.Life = Alive
        && person.Attitude = Hostile
        && not (person.Tags.Contains "hidden" || World.isBound world person))
    |> List.ofSeq

/// The words of a spell that is thrown at whoever threatens the party: "to drive them back". Not "to push them open".
let private atFoes =
    Cues.wholeWords
        [ @"(?:drive|push|beat|fend|keep)(?:s|ing)?\s+(?:them|(?:the\s+)?(?:foes|enemies|attackers))\s+(?:back|off|away)"
          @"driving\s+(?:them|(?:the\s+)?(?:foes|enemies|attackers))\s+(?:back|off|away)"
          @"(?:repel(?:s|ling)?|fend(?:s|ing)?\s+off)\s+(?:them|(?:the\s+)?(?:foes|enemies|attackers))" ]

/// The foes that a spell is for when the answer names none: the one it is cast at, or all here but a captive when it drives the foes back or
/// the act says nothing of whom it is for. "Hold Person on the merchant" is not for the wolf.
let private meant (world: World) (actor: Character) (intent: string) (spell: Spells.SpellData) =
    let here = foes world actor

    match here |> List.filter (isOn actor spell intent) with
    | [] when isAimed spell intent -> []
    | [] when atFoes.IsMatch intent || isPlain actor intent spell -> here |> List.filter (World.isCaptive >> not)
    | some -> some
    |> List.map _.Id

let private nothingToAimAt: Result<CharacterId list, string> =
    Error "it needs somebody or something to aim at"

/// Told spells that take no notice of whom the answer names: the beast spoken with, the friends who walk unheard.
let private forWhoever = set [ "speak-with-animals"; "pass-without-trace" ]

/// Boons that lie on one creature.
let private onOneFriend =
    set [ "guidance"; "shield-of-faith"; "barkskin"; "mage-armor"; "sanctuary"; "haste"; "magic-weapon" ]

/// Boons that a higher slot lays on more than one.
let private onFriends = set [ "invisibility"; "heroism" ]

/// The one a boon or healing is for: the friend it is cast on, though the answer names the caster, or nobody.
let private boonFor
    (world: World)
    (actor: Character)
    (intent: string)
    (spell: Spells.SpellData)
    (targets: CharacterId list)
    =
    let isHere (id: CharacterId) =
        world.Characters.TryFind id |> Option.exists (fun friend -> friend.Location = actor.Location)

    targets @ List.filter isHere world.Party
    |> List.filter ((<>) actor.Id)
    |> List.choose world.Characters.TryFind
    |> List.tryFind (isOn actor spell intent)
    |> Option.map (fun friend -> [ friend.Id ])
    |> Option.defaultValue targets

/// Whom the spell is cast on, of those the answer names, or why it is not cast. Only clear words change the answer.
let private aimAt
    (world: World)
    (actor: Character)
    (ally: Character -> bool)
    (intent: string)
    (spell: Spells.SpellData)
    (targets: CharacterId list)
    : Result<CharacterId list, string> =
    let found = List.choose world.Characters.TryFind
    let harms = Spells.harms spell

    // "Burning Hands at them": the answer lists one who is dead or away too, and the others are struck.
    let isOut (id: CharacterId) =
        world.Characters.TryFind id
        |> Option.exists (fun person ->
            person.Life = Dead || (person.Location <> actor.Location && not (named person intent)))

    let targets =
        match targets |> List.filter (isOut >> not) with
        | left when harms && spell.Targets = Spells.Area && left |> List.exists ((<>) actor.Id) -> left
        | _ -> targets

    let others =
        let all = targets |> List.filter ((<>) actor.Id)

        let isFoe id =
            world.Characters.TryFind id |> Option.exists (fun one -> one.Attitude = Hostile && not (ally one))

        // A companion whom the answer lists beside the foe, and at whom it is not cast, only stands there.
        let isBeside id =
            world.Characters.TryFind id
            |> Option.exists (fun one -> ally one && not (isAimedAt actor spell intent one))

        if harms && onOne spell && List.exists isFoe all then all |> List.filter (isBeside >> not) else all

    // A foe in the answer only stands by, when the boon is not cast on them.
    let boon () =
        if isOnSelf spell intent then
            [ actor.Id ]
        else
            boonFor world actor intent spell targets
            |> List.filter (fun id ->
                world.Characters.TryFind id
                |> Option.forall (fun one -> one.Attitude <> Hostile || isOn actor spell intent one))

    // Cast at a thing it goes off, and strikes nobody. With a foe near, whether the foe was meant is the player's to say.
    let atThing () =
        if not (isAtThing world actor spell intent) then nothingToAimAt
        elif needsCreature spell then Error $"{spell.Name} needs a creature here to work on"
        elif (foes world actor).IsEmpty then Ok []
        else nothingToAimAt

    match spell.Effect with
    // It circles the caster, who names whom it spares (SRD 5.2.1): every friend, whomever the answer lists.
    | _ when spell.Key = "spirit-guardians" ->
        foes world actor |> List.filter (World.isCaptive >> not) |> List.map _.Id |> Ok
    // It goes with a blow, which has its own guards.
    | Spells.OnHit _ -> Ok targets
    | Spells.Narrated when spell.Targets = Spells.SelfOnly ->
        // "Misty Step to send Bram over the wall" is refused (`CastSpell`). Past the guard is where the caster goes.
        let isFriend (person: Character) = ally person || person.Attitude = Friendly

        if not (forWhoever.Contains spell.Key) && found others |> List.exists isFriend then
            Ok targets
        else
            Ok []
    | Spells.Narrated when onThings.Contains spell.Key ->
        found targets |> List.filter (fun person -> person.Location = actor.Location) |> List.map _.Id |> Ok
    | Spells.Narrated when onOneFriend.Contains spell.Key ->
        let aimed = boon ()
        let wearer = found aimed |> List.tryHead |> Option.defaultValue actor

        // SRD 5.2.1 Mage Armor: "a willing creature who isn't wearing armor".
        if spell.Key = "mage-armor" && (Sheet.bodyArmor world wearer).IsSome then
            Error $"{wearer.Name} wears armour, and it does nothing over armour"
        else
            Ok aimed
    | Spells.Narrated when onFriends.Contains spell.Key && others.Length <= 1 && not (isWithSelf actor spell intent) ->
        Ok(boon ())
    | Spells.Narrated when Spells.curses.Contains spell.Key ->
        match found others |> List.tryFind ally with
        | Some companion -> Error $"{actor.Name} will not turn a spell on {companion.Name}, a companion"
        | None ->
            found others
            |> List.tryFind (fun person ->
                person.Attitude <> Hostile && person.Life <> Dead && not (named person intent))
            |> function
                | Some _ -> Error(Cues.nobodyMeant intent)
                | None when others.IsEmpty ->
                    match
                        meant world actor intent spell, foes world actor |> List.filter (fun foe -> named foe intent)
                    with
                    | [ one ], _ -> Ok [ one ]
                    // "Hunter's Mark, and shoots the wolf": a curse is never for a thing.
                    | _, [ one ] when not (isAimed spell intent) -> Ok [ one.Id ]
                    | _ -> nothingToAimAt
                | None -> Ok others
    | Spells.Healing _ when targets.IsEmpty -> Ok(inNeed world actor intent spell)
    // Two whom the act names, or two friends in the answer: whom to leave out is the player's to say.
    | Spells.Healing _ when onOne spell && others.Length <= 1 && not (isWithSelf actor spell intent) ->
        Ok(boonFor world actor intent spell targets)
    | _ when not harms -> Ok targets
    // The caster is where the spell comes from, not whom it is for.
    | _ when others.IsEmpty && not targets.IsEmpty ->
        match meant world actor intent spell with
        | [ one ] -> Ok [ one ]
        | _ :: _ as many when not (onOne spell) -> Ok many
        // A burst with no foe near clears a way. Not one cast at somebody, who may be here or not.
        | [] when
            spell.Range = Spells.Self
            && not (isAimed spell intent)
            && (foes world actor).IsEmpty
            && not (needsCreature spell)
            ->
            Ok []
        | [] -> atThing ()
        | _ -> nothingToAimAt
    | _ when others.IsEmpty ->
        if needsCreature spell then Error $"{spell.Name} needs a creature here to work on" else Ok []
    | _ when onOne spell && others.Length > 1 ->
        // The one it is cast at. Else it is refused: whom to leave out is the player's to say.
        match found others |> List.filter (isOn actor spell intent) with
        | [ one ] -> Ok [ one.Id ]
        // Two wolves, and it is cast at the wolf.
        | first :: rest when first :: rest |> List.forall (fun person -> person.Attitude = Hostile) -> Ok [ first.Id ]
        | _ -> Ok others
    // The answer lists whoever the act mentions, more so when the caster is in it: a bystander is struck only if the spell is cast
    // at them, or when the act tells of no other aim ("as the guard turns, at him") nor that they only stand by. One whom the
    // act does not name is left for the guard on people who are no foes (`Mechanics.castSpell`).
    | _ ->
        let listsAll = others.Length < targets.Length

        let isAtOther =
            isAtThing world actor spell intent || found others |> List.exists (isAimedAt actor spell intent)

        let isStruck (person: Character) =
            ally person
            || person.Attitude = Hostile
            || isAimedAt actor spell intent person
            || not listsAll
               && (not (named person intent) || not isAtOther && (isAimed spell intent || not (standsBy person intent)))

        match found others |> List.filter isStruck with
        | [] when (found others).IsEmpty -> Ok others
        | [] -> atThing ()
        | struck -> struck |> List.map _.Id |> Ok

/// Charm Person angers nobody, so it is no blow that starts a fight.
let angers (spell: Spells.SpellData) =
    match spell.Effect with
    | Spells.ForcedSave { Damage = None; OnFail = [ Charmed ] } -> false
    | _ -> Spells.harms spell

/// Whether this cast helps the roll of this act: Guidance the checks of the one it is on, Pass without Trace who sneaks.
let private helps (world: World) (cast: PlannedAction) (act: PlannedAction) =
    let skill =
        match act.Kind with
        | Check(_, kind, _, _, _)
        | Contest(kind, _, _) -> Some kind
        | _ -> None

    match cast.Kind, skill with
    | Cast(SpellId "guidance", targets), Some _ ->
        let targets =
            match world.Characters.TryFind cast.Actor, Spells.tryFind "guidance" with
            | Some caster, Some spell -> boonFor world caster cast.Intent spell targets
            | _ -> targets

        act.Actor = (targets |> List.tryHead |> Option.defaultValue cast.Actor)
    | Cast(SpellId "pass-without-trace", _), Some(SkillCheck Stealth) -> true
    | _ -> false

/// The page's acts, a boon before the first roll that it is cast for: "Bram climbs while Cass casts Guidance on him" may come
/// as the climb first. Not past another act of the caster's own,
/// but before their own roll that it is for, and not past a rest.
let boonsFirst (world: World) (actions: PlannedAction list) =
    let place (acts: PlannedAction list) (act: PlannedAction) =
        match acts |> List.tryFindIndex (helps world act) with
        | Some at when
            List.contains act.Actor world.Party
            && acts
               |> List.skip at
               |> List.forall (fun other ->
                   not other.Kind.IsTakeRest && (other.Actor <> act.Actor || helps world act other))
            ->
            List.insertAt at act acts
        | _ -> acts @ [ act ]

    let isRitual (act: PlannedAction) =
        match act.Kind with
        | Cast(spell, _) -> world.Combat.IsNone && Spells.rituals.Contains(Id.spell spell)
        | _ -> false

    let acts = actions |> List.fold place []

    // A ritual's ten minutes would end a minute's boon before the roll it was cast for.
    if acts |> List.exists _.Kind.IsTakeRest then
        acts
    else
        let rituals, others = acts |> List.partition isRitual
        others @ rituals

/// A word, and what it may be the plural of: "wolves" of a wolf.
let private singulars (word: string) =
    [ word
      if word.EndsWith "ves" then
          word[.. word.Length - 4] + "f"
      if word.EndsWith "ies" then
          word[.. word.Length - 4] + "y"
      if word.EndsWith "es" then
          word[.. word.Length - 3]
      if word.EndsWith 's' then
          word[.. word.Length - 2] ]

/// `aimAt`, for an answer that had to name somebody (docs/design/nobody-here.md): when a harmful spell's targets are all away,
/// dead or companions of the caster, and the act names none of them, it is read as an answer that names only the caster. So
/// it goes off at a thing, or finds the foe it is cast at; else nobody here is its target. No slot goes for nothing: a spell with one
/// goes off only at a thing that is here.
let aim
    (world: World)
    (actor: Character)
    (ally: Character -> bool)
    (intent: string)
    (spell: Spells.SpellData)
    (targets: CharacterId list)
    : Result<CharacterId list, string> =
    // "At the fighter" is at the companion who is one.
    let isDescribed (person: Character) =
        let words = Targets.wordsOf person
        aimedAt spell intent |> List.exists (fun aim -> words.Contains(List.last aim))

    let isNobody (id: CharacterId) =
        world.Characters.TryFind id
        |> Option.exists (fun person ->
            person.Id <> actor.Id
            && (person.Life = Dead || person.Location <> actor.Location || ally person)
            && not (named person intent || isDescribed person))

    if Spells.harms spell && not targets.IsEmpty && List.forall isNobody targets then
        // "At the wolves", of a wolf who is gone: at a creature, and at no thing.
        let isAtCreature =
            aimedAt spell intent
            |> List.collect (fun aim -> singulars (List.last aim))
            |> List.exists (fun word ->
                Targets.kinds.Contains word
                || (List.choose world.Characters.TryFind targets
                    |> List.exists (fun person -> (Cues.words person.Name).Contains word)))

        let isAtThingHere () = World.itemsAt actor.Location world |> List.exists (Cues.namesThing intent)

        aimAt world actor ally intent spell [ actor.Id ]
        |> Result.bind (function
            | [] when isAtCreature || (spell.Level > 0 && not (isAtThingHere ())) -> nothingToAimAt
            | aimed -> Ok aimed)
        |> Result.mapError (fun reason -> if Error reason = nothingToAimAt then Cues.nobodyMeant intent else reason)
    else
        aimAt world actor ally intent spell targets
