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

/// Do the player's own words give this person's name (#477): the whole name in any case ("kaelen"), or one of its identifying
/// words written as the name writes it ("Tam" for Old Tam), for one or many ("the Watcher" for Watchers in the Dark, #478)?
/// Stricter than `Cues.namesSomeone`: "the boy" does not name Lost Boy, whom "defends the boy" would otherwise have
/// struck, nor "the nearest gull" the gang called The Gulls.
let givesName (input: string) (target: Character) =
    let inWords options (words: string) = Regex.IsMatch(input, Cues.boundedPattern @"\p{L}0-9" words, options)
    let whole = Regex.Replace(target.Name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

    inWords RegexOptions.IgnoreCase whole
    || Cues.ownNamingWords target.Name |> List.collect oneOrMany |> List.exists (inWords RegexOptions.None)

let private mark (other: Character) = $"(at {other.Name})"

/// The intent with this person's name added, which every later guard reads.
let withName (action: PlannedAction) (other: Character) = $"{action.Intent.TrimEnd().TrimEnd('.')} {mark other}"

/// Beaten or tied up by the party, and no enemy or friend since.
let isSpent (world: World) (person: Character) =
    (world.PaidFoes.Contains person.Id || World.isBound world person)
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

/// The free foe here who is meant when the act aims at somebody dead, absent or spent: of the same name, or of a name
/// that shares a word with it ("bandit") and that the player's words name, when those do not give the other's name.
let private instead (world: World) (input: string) (actor: Character) (target: Character) =
    let isOut =
        target.Location <> actor.Location
        || target.Life = Dead
        || (isSpent world target && not (ofPrisoners.IsMatch input))

    let foes =
        if not isOut then
            []
        else
            world.Characters.Values
            |> Seq.filter (fun foe ->
                foe.Kind = NonPlayer
                && foe.Location = actor.Location
                && foe.Life = Alive
                && foe.Attitude = Hostile
                && not (foe.Tags.Contains "hidden")
                && not (World.isCaptive foe || World.isBound world foe))
            |> Seq.sortBy (fun foe -> Id.character foe.Id)
            |> List.ofSeq

    // Not anybody whom the line speaks of: another hero may be busy with them.
    let sharesWord (foe: Character) =
        let words (person: Character) = Cues.ownNamingWords (person.Name.ToLowerInvariant()) |> Set.ofList
        not (Set.intersect (words foe) (words target)).IsEmpty

    foes
    |> List.tryFind (fun foe -> foe.Name = target.Name)
    |> Option.orElseWith (fun () ->
        foes
        |> List.tryFind (fun foe ->
            sharesWord foe
            && not (givesName input target)
            && Cues.namesSomeone foe.Name (Id.character foe.Id) (Cues.outsideQuotes input)))

/// Is this a spell that harms whom it is cast on?
let harms (SpellId key) = Spells.tryFind key |> Option.exists Spells.harms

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
            { action with
                Kind = Attack(meant actor target, weapon) }
        | Cast(spell, targets), Some actor when List.contains actor.Id world.Party && harms spell ->
            { action with
                Kind = Cast(spell, targets |> List.map (meant actor) |> List.distinct) }
        | _ -> action)
