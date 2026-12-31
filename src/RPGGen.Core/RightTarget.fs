/// Whom a blow or a harmful spell is meant for (docs/design/right-target.md): a living, free foe here goes before the dead, the
/// absent and the prisoner of the same kind; somebody whom the party has beaten or tied up is struck only when the player's
/// own words mean them, for the Interpreter's rewording names whoever is here.
module RPGGen.Core.RightTarget

open System.Text.RegularExpressions

/// A word of a name as it is, for many and for one: "Guard" and "Guards", "Watchers" and "Watcher" (#478). "Boss" is one already.
let private oneOrMany (word: string) =
    [ word
      word + "s"
      if word.EndsWith 's' && not (word.EndsWith "ss") then
          word[.. word.Length - 2] ]

/// Names that are common verbs too: "Bram will strike" is not Will Harrow.
let private verbs = set [ "will"; "may"; "rose"; "mark"; "wade"; "chase" ]

/// A word of a name in small letters where a name stands: "stabs kael", not "the nearest gull" nor "defends the boy".
let private inSmall (input: string) (name: string) =
    let word = name.ToLowerInvariant()

    let determiner =
        @"\b(?i:the|an?|this|that|these|those|his|her|their|its|our|my|some|any|every|each|one|two|three|no|more|other|another|you)\s+(?:(?!(?:of|at|on|from|by|to|with)\b)[\w'’-]+\s+){0,2}"

    not (Names.isGeneric word || verbs.Contains word)
    && Regex.IsMatch(input, $@"(?<![\w-])(?<!{determiner}){Regex.Escape word}(?![\w-])")

/// Do the player's own words give this person's name (#477): the whole name in any case ("kaelen"), or one of its identifying
/// words written as the name writes it ("Tam" for Old Tam), for one or many ("the Watcher" for Watchers in the Dark, #478), or in
/// small letters where a name stands (`inSmall`)?
/// Stricter than `Cues.namesSomeone`: "the boy" does not name Lost Boy, whom "defends the boy" would otherwise have
/// struck, nor "the nearest gull" the gang called The Gulls.
let givesName (input: string) (target: Character) =
    let inWords options (words: string) = Regex.IsMatch(input, Cues.boundedPattern @"\p{L}0-9" words, options)
    let whole = Regex.Replace(target.Name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

    inWords RegexOptions.IgnoreCase whole
    || Cues.ownNamingWords target.Name |> List.collect oneOrMany |> List.exists (inWords RegexOptions.None)
    || Cues.ownNamingWords target.Name
       // Not "pushes back" for Broken-Back.
       |> List.filter (fun word -> target.Name.Split ' ' |> Array.contains word)
       |> List.exists (inSmall input)

let private mark (other: Character) = $"(at {other.Name})"

/// Has a rule or a question put this person's name in the intent (`withName`)?
let isMarked (intent: string) (person: Character) = intent.Contains(mark person)

/// The intent with this person's name added, which every later guard reads.
let withName (action: PlannedAction) (other: Character) = $"{action.Intent.TrimEnd().TrimEnd('.')} {mark other}"

/// Tied up by the party, or beaten and no enemy or friend since; in a fight, a foe who gave up. One struck in his bonds is
/// Hostile, and as helpless as before.
let isSpent (world: World) (person: Character) =
    let hasYielded =
        world.Combat
        |> Option.exists (_.Order >> List.exists (fun one -> one.Id = person.Id && one.Side = FoeSide))

    (World.isBound world person
     || (world.PaidFoes.Contains person.Id || hasYielded) && person.Attitude = Indifferent)
    && person.Life <> Dead
    && not (List.contains person.Id world.Party)

/// The words do not say that the blow is at this spent person: neither the player gives the name, nor has the question
/// (`AttackChoice.yieldedWords`) put it in the intent.
let isUnsaid (world: World) (input: string) (intent: string) (person: Character) =
    isSpent world person && not (givesName input person) && not (isMarked intent person)

/// Before somebody whom the hero only passes or leaves alone: "I step over the body and strike", "past the prisoner".
let private passing =
    @"(?<!\b(?:over|past|from|behind|beside|around|across|near|by|with|(?:leav|ignor|guard|watch)(?:e|es|s|ing)?)\s+(?:(?:the|his|her|their|its|that|a|our|my)\s+)?(?:\w+\s+)?)"

let private aimedWords (words: string) = Regex($@"{passing}\b(?:{words})\b", RegexOptions.IgnoreCase)

let private prisonerWords = "prisoners?|captives?|tied|bound|roped|surrendered|yielded|gave up|given up"

let private ofPrisoners = aimedWords prisonerWords

/// "Past the prisoner", and not "over" or "beside" him, where a hero stands to strike him too.
let private leftAlone =
    Cues.wholeWords
        [ $@"(?:past|around|(?:leav|ignor|guard|watch)(?:e|es|s|ing)?)\s+(?:(?:the|his|her|their|that|a|our|my)\s+)?(?:\w+\s+)?(?:{prisonerWords})" ]

/// "The nearest raider", "the other one": somebody apart from the prisoner.
let private another =
    Cues.wholeWords [ $@"(?:nearest|closest|next|others?|another|rest|remaining)(?!\s+(?:\w+\s+)?(?:{prisonerWords}))" ]

/// After the prisoner: "and stabs the raider", not "and strikes with the pommel".
let private aThird =
    Regex(
        $@"\b(?:{prisonerWords})\b.*?(?<!\b(?:with|by|in|into|from|to|on|of|at)\s+)\b(?:the|an?|one of)\s+\w",
        RegexOptions.IgnoreCase
    )

/// The words mean a prisoner. One whom the hero only passes, or stands over, is meant too when they strike at nobody else.
let private meansPrisoner (words: string) =
    let speaksOf (pronouns: string) = Regex.IsMatch(words, $@"\b(?:{pronouns})\b", RegexOptions.IgnoreCase)

    let isAtAnother =
        another.IsMatch words
        || aThird.IsMatch words && not (speaksOf "him|her|them")
        || leftAlone.IsMatch words && not (speaksOf "him|her|them|his|their")

    ofPrisoners.IsMatch words
    || Regex.IsMatch(words, $@"\b(?:{prisonerWords})\b", RegexOptions.IgnoreCase) && not isAtAnother

/// The beaten and bound who are here and whom the player's words mean, by name or as a prisoner. A fight's orders offer them
/// beside the foes who fight.
let spentMeant (world: World) (input: string) =
    let voice = Cues.outsideQuotes input

    world.Characters.Values
    |> Seq.filter (fun person ->
        isSpent world person
        && person.Life = Alive
        && person.Location = world.PartyLocation
        && (givesName voice person || meansPrisoner voice))
    |> Seq.map _.Id
    |> List.ofSeq

/// Words that mean a friend, not a foe of the same name.
let private ofFriends = Cues.wholeWords [ "friendly|peaceful|allied|innocent|harmless|our own" ]

/// Words that mean a dead body.
let ofTheDead =
    aimedWords
        @"bod(?:y|ies)|corpses?|carcass(?:es)?|(?:the|a|his|her|their|its|that|this)\s+(?:dead|(?:fallen|slain)\s+[a-z]+)|dead\s+(?:man|men|woman|one)"

/// What the line says of this hero, when it gives the heroes acts of their own: "Fenn guards the prisoner while Mira stabs the
/// raider". All of it when it does not, or when their part is short or speaks of "him".
let private ownPart (world: World) (actor: Character) (input: string) =
    let voice = Cues.outsideQuotes input

    let starts =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.collect (fun hero ->
            Cues.ownNamingWords hero.Name
            |> List.collect (fun word ->
                Regex.Matches(voice, Cues.boundedPattern @"\p{L}0-9" word)
                |> Seq.map (fun found -> found.Index + found.Length, hero.Id)
                |> List.ofSeq))
        |> List.sortBy fst

    let ends = (starts |> List.map fst |> List.skip (min 1 starts.Length)) @ [ voice.Length ]

    let own =
        List.zip starts (List.truncate starts.Length ends)
        |> List.filter (fun ((_, id), _) -> id = actor.Id)
        |> List.map (fun ((from, _), until) -> voice.Substring(from, until - from))
        |> String.concat " "

    let isWhole =
        starts |> List.forall (fun (_, id) -> id = actor.Id)
        || (Cues.words own).Count < 4
        || Regex.IsMatch(own, @"\b(?:him|her|them|it|his|their)\b", RegexOptions.IgnoreCase)

    if isWhole then voice else own

/// The free foe here who is meant when the act aims at somebody dead, absent or spent: of the same name, one of the same band
/// (docs/design/gangs.md), or of a name that shares a word with it ("bandit") and that the player's words name, when those do not
/// name the other. Of two with one name, a friend and a foe, the foe.
let private instead (world: World) (input: string) (actor: Character) (target: Character) =
    let own = ownPart world actor input

    let isOut =
        target.Location <> actor.Location
        || (target.Life = Dead && not (ofTheDead.IsMatch own))
        || (isSpent world target && not (meansPrisoner own))

    let isNoFoe =
        target.Attitude <> Hostile
        && not (meansPrisoner own || ofFriends.IsMatch own)
        && target.Life <> Dead

    let isFighting id = world.Combat |> Option.forall (_.Order >> List.exists (fun one -> one.Id = id))

    let foes =
        if not (isOut || isNoFoe) then
            []
        else
            world.Characters.Values
            |> Seq.filter (fun foe ->
                foe.Kind = NonPlayer
                && foe.Location = actor.Location
                && foe.Life = Alive
                && foe.Attitude = Hostile
                && isFighting foe.Id
                && not (foe.Tags.Contains "hidden")
                && not (World.isCaptive foe || World.isBound world foe))
            |> Seq.sortBy (fun foe -> Id.character foe.Id)
            |> List.ofSeq

    // Not anybody whom the line speaks of: another hero may be busy with them.
    let words (person: Character) = Cues.ownNamingWords (person.Name.ToLowerInvariant()) |> Set.ofList
    let sharesWord (foe: Character) = not (Set.intersect (words foe) (words target)).IsEmpty

    // "The captain", of a Bandit Captain who is away: the Bandit here is another.
    let tellsApart (foe: Character) =
        not (Set.intersect (words target - words foe) (Cues.words (Cues.outsideQuotes input))).IsEmpty

    // "The nearest raider", when the answer has their leader, who is dead or tied up.
    let inBand () =
        World.bandOf world target.Id
        |> Option.filter (fun _ -> not (input.Contains(target.Name, System.StringComparison.OrdinalIgnoreCase)))
        |> Option.bind (fun band ->
            World.bandMembers band |> List.tryPick (fun mate -> foes |> List.tryFind (fun foe -> foe.Id = mate)))

    let byWord () =
        foes
        |> List.tryFind (fun foe ->
            isOut
            && sharesWord foe
            && not (tellsApart foe)
            && not (givesName input target)
            && Cues.namesSomeone foe.Name (Id.character foe.Id) (Cues.outsideQuotes input))

    foes
    |> List.tryFind (fun foe -> foe.Name = target.Name)
    |> Option.orElseWith inBand
    |> Option.orElseWith byWord

/// Is this a spell that harms whom it is cast on?
let harms (SpellId key) = Spells.tryFind key |> Option.exists Spells.harms

/// A feature that strikes somebody: Flurry of Blows.
let isStrike (kind: ActionKind) = usableOf kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// The player aims the burst at this person: "at the thugs and Old Tam", "even if it burns Tam". Not "at the thug beside Old
/// Tam", nor "at the thugs and Bram strikes".
let private isAimedBurst (input: string) (person: Character) =
    let names = person.Name :: Cues.ownNamingWords person.Name |> List.map Regex.Escape |> String.concat "|"

    (Cues.wholeWords
        [ $@"(?:at|on|upon|against|and|or|burns?|burning|hits?|hitting|strikes?|catch(?:es|ing)?|engulfs?|includ(?:es|ing))\s+(?:the\s+)?(?:{names})s?(?=\s*(?:$|[.,;!?]|(?:and|or|with|too|as well|together|alike)\b))"
          $@",\s*(?:the\s+)?(?:{names})s?(?=\s*(?:$|[.,;!?]|and\b))" ])
        .IsMatch(Cues.outsideQuotes input)

/// Whom a burst strikes: the friends whom the answer lists beside a foe only when the player aims it at them.
let private inBurst (world: World) (input: string) (SpellId key) (targets: CharacterId list) =
    let people = targets |> List.choose world.Characters.TryFind

    let isSpared (person: Character) =
        person.Attitude <> Hostile && not (isSpent world person || isAimedBurst input person)

    if
        Spells.tryFind key |> Option.exists (fun spell -> spell.Targets = Spells.Area)
        && people |> List.exists (fun person -> person.Attitude = Hostile && person.Life = Alive)
    then
        let spared = people |> List.filter isSpared |> List.map _.Id
        targets |> List.filter (fun id -> not (List.contains id spared))
    else
        targets

/// The act's words with the name of the one it goes to in place of the other's: a page is told from them.
let private renamed (world: World) (moved: (CharacterId * CharacterId) list) (intent: string) =
    (intent, moved)
    ||> List.fold (fun words (from, toward) ->
        match world.Characters.TryFind from, world.Characters.TryFind toward with
        | Some old, Some other when from <> toward ->
            let name = Cues.boundedPattern @"\p{L}0-9" old.Name
            Regex.Replace(words, name, (fun _ -> other.Name), RegexOptions.IgnoreCase)
        | _ -> words)

/// Each blow and harmful spell of a hero at the free foe here whom it is meant for, or as it was. `nextDoor`: the foes whom a blow
/// brings here (#541).
let settle (world: World) (nextDoor: CharacterId list) (input: string) (actions: PlannedAction list) =
    let meant actor id =
        world.Characters.TryFind id
        |> Option.filter (fun target -> not (List.contains target.Id nextDoor))
        |> Option.bind (instead world input actor)
        |> Option.map _.Id
        |> Option.defaultValue id

    actions
    |> List.map (fun action ->
        match action.Kind, world.Characters.TryFind action.Actor with
        | Attack(target, weapon), Some actor when List.contains actor.Id world.Party ->
            let foe = meant actor target

            { action with
                Intent = renamed world [ target, foe ] action.Intent
                Kind = Attack(foe, weapon) }
        | Cast(spell, targets), Some actor when List.contains actor.Id world.Party && harms spell ->
            let targets = inBurst world input spell targets
            let foes = targets |> List.map (meant actor)

            { action with
                Intent = renamed world (List.zip targets foes) action.Intent
                Kind = Cast(spell, List.distinct foes) }
        | UseFeature(feature, Some target), Some actor when List.contains actor.Id world.Party && isStrike action.Kind ->
            let foe = meant actor target

            { action with
                Intent = renamed world [ target, foe ] action.Intent
                Kind = UseFeature(feature, Some foe) }
        // One who has given up may be questioned or held; only the dead are not wrestled with.
        | Contest(check, opponent, opposing), Some actor when
            List.contains actor.Id world.Party
            && world.Characters.TryFind opponent |> Option.exists (fun one -> one.Life = Dead)
            ->
            let foe = meant actor opponent

            { action with
                Intent = renamed world [ opponent, foe ] action.Intent
                Kind = Contest(check, foe, opposing) }
        | _ -> action)
