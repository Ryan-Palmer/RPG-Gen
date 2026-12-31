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

/// The intent with this person's name added, which every later guard reads.
let withName (action: PlannedAction) (other: Character) = $"{action.Intent.TrimEnd().TrimEnd('.')} {mark other}"

/// Beaten or tied up by the party, and no enemy or friend since; in a fight, a foe who gave up.
let isSpent (world: World) (person: Character) =
    let hasYielded =
        world.Combat
        |> Option.exists (_.Order >> List.exists (fun one -> one.Id = person.Id && one.Side = FoeSide))

    (world.PaidFoes.Contains person.Id || World.isBound world person || hasYielded)
    && person.Attitude = Indifferent
    && person.Life <> Dead
    && not (List.contains person.Id world.Party)

/// The words do not say that the blow is at this spent person: neither the player gives the name, nor has the question
/// (`AttackChoice.yieldedWords`) put it in the intent.
let isUnsaid (world: World) (input: string) (intent: string) (person: Character) =
    isSpent world person && not (givesName input person) && not (intent.Contains(mark person))

/// Words that mean a prisoner, not a free foe.
let private ofPrisoners =
    Cues.wholeWords [ "prisoners?|captives?|tied|bound|roped|surrendered|yielded|gave up|given up" ]

/// The beaten and bound who are here and whom the player's words mean, by name or as a prisoner. A fight's orders offer them
/// beside the foes who fight.
let spentMeant (world: World) (input: string) =
    let voice = Cues.outsideQuotes input

    world.Characters.Values
    |> Seq.filter (fun person ->
        // Struck and still tied up, a prisoner is Hostile.
        (isSpent world person || World.isBound world person)
        && person.Life = Alive
        && person.Location = world.PartyLocation
        && (givesName voice person || ofPrisoners.IsMatch voice))
    |> Seq.map _.Id
    |> List.ofSeq

/// Words that mean a friend, not a foe of the same name.
let private ofFriends = Cues.wholeWords [ "friendly|peaceful|allied|innocent|harmless|our own" ]

/// Words that mean a dead body.
let private ofTheDead =
    Cues.wholeWords [ @"(?:the|a|his|her|their) dead|dead (?:body|man|men|woman|one)|corpses?|bodies|carcass" ]

/// The free foe here who is meant when the act aims at somebody dead, absent or spent: of the same name, or of a name
/// that shares a word with it ("bandit") and that the player's words name, when those do not name the other. Of two with one name,
/// a friend and a foe, the foe.
let private instead (world: World) (input: string) (actor: Character) (target: Character) =
    let isOut =
        target.Location <> actor.Location
        || (target.Life = Dead && not (ofTheDead.IsMatch input))
        || (isSpent world target && not (ofPrisoners.IsMatch input))

    let isNoFoe =
        target.Attitude <> Hostile
        && not (ofPrisoners.IsMatch input || ofFriends.IsMatch input)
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

    foes
    |> List.tryFind (fun foe -> foe.Name = target.Name)
    |> Option.orElseWith (fun () ->
        foes
        |> List.tryFind (fun foe ->
            isOut
            && sharesWord foe
            && not (tellsApart foe)
            && not (givesName input target)
            && Cues.namesSomeone foe.Name (Id.character foe.Id) (Cues.outsideQuotes input)))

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
        | _ -> action)
