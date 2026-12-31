/// A band is several once it fights (docs/design/gangs.md): "The Toll-Takers", or one creature of a page that told of three.
/// Until then it is one person or creature, and the party can talk to it as one. Pure; no model call.
module RPGGen.Core.Bands

open System.Text.RegularExpressions

/// At most this many combatants in a fight (docs/combat-rounds.md §6): every role list stays well under the schema's 16-item
/// cap.
let maxCombatants = 8

// ---------- how many ----------

/// The most of one band by the story's difficulty.
let private mostAt (difficulty: StoryDifficulty option) =
    match difficulty with
    | Some StoryDifficulty.Gentle -> 2
    | Some StoryDifficulty.Hard -> 4
    | Some StoryDifficulty.Normal
    | None -> 3

/// What one more of these weighs. A guard has a bandit's XP and a goblin's armour: three of them won 63% of the fights with
/// four heroes that three bandits won 17% of. Wolves fight as a pack at Hard: three of them won 84% there.
let private weight (difficulty: StoryDifficulty option) (foe: Character) =
    match foe.StatBlock, difficulty with
    | Some "guard", _ -> 50
    | Some "wolf", Some StoryDifficulty.Hard -> 75
    | _ -> max 1 (Encounter.xp foe)

/// How many of this foe stand in the fight, itself among them: never more than were told of, than the difficulty has, than
/// the heroes who stand, or than what is fair to the party with the other foes there.
let size
    (difficulty: StoryDifficulty option)
    (world: World)
    (others: Character list)
    (told: int option)
    (foe: Character)
    =
    let heroes =
        World.heroes world
        |> List.filter (fun hero -> hero.Life = Alive && hero.Location = world.PartyLocation)

    let fair =
        let limit = Dangers.limit world

        if difficulty = Some StoryDifficulty.Hard then 3 * limit / 2 else limit

    let fitting = (fair - (others |> List.sumBy Encounter.xp)) / weight difficulty foe
    let room = maxCombatants - world.Party.Length - others.Length

    let most =
        [ Option.defaultValue maxCombatants told
          mostAt difficulty
          (if heroes.Length <= 2 && Menaces.onlyCasters world then 1 else heroes.Length)
          fitting
          room ]
        |> List.min

    max 1 most

// ---------- who ----------

/// A word for one of them, and what sets them apart to the eye.
let private people =
    [ "Tall", "tall, and long in the arm"
      "Scarred", "an old scar across the face"
      "Young", "young, barely grown, quick on their feet"
      "Grey", "grey-haired, lined and steady"
      "Broad", "broad in the shoulder, with a thick neck"
      "Lean", "lean, with hollow cheeks" ]

let private creatures =
    [ "Scarred", "marked all over by old wounds"
      "Lean", "lean, and quicker than the others"
      "Pale", "paler than the others"
      "Young", "the smallest of them"
      "Dark", "darker than the others"
      "Crooked", "one side lower than the other when it moves" ]

/// What the band wears, as its look has it: the only part of the look that its people share.
let private clothes =
    Regex(
        @"\b(?:in|wearing|clad in|dressed in)\s+(?<worn>(?:[\w-]+,?\s+){0,3}(?:coats|cloaks|leathers?|aprons|robes|furs|hoods|masks|armou?r|jackets|rags|mail|tunics|uniforms|livery|tabards))\b",
        RegexOptions.IgnoreCase
    )

/// "Bandit" of a bandit captain's block, "Goblin" of a goblin warrior's, "Rat" of a giant rat's.
let private blockNoun (foe: Character) =
    match foe.StatBlock |> Option.bind Srd.tryStatBlock with
    | None -> "Ruffian"
    | Some block when block.Key = Srd.commoner.Key -> "Ruffian"
    | Some block ->
        let words = block.Name.Split ' '

        words
        |> Array.tryFind (fun word -> Targets.kinds.Contains(word.ToLowerInvariant()))
        |> Option.defaultValue (Array.last words)

let private noThe (name: string) = Regex.Replace(name, "^(?:the|an?) ", "", RegexOptions.IgnoreCase)

/// The leader's own name: "Toll-Taker Leader", "Leader of Vane's Men", "Largest Wolf". One whose name is one person's keeps it.
let private leaderName (noun: string) (foe: Character) =
    let foe =
        if BandWords.isName foe.Name then
            { foe with
                Name = BandWords.bare foe.Name }
        else
            foe

    let talks = Srd.talks foe.StatBlock

    // "Wild Dogs", where the page counts dogs.
    let isCounted = BandWords.one (BandWords.head foe.Name) = Some noun

    let isGroupsName = foe.Name.StartsWith "The " || (BandWords.one (BandWords.head foe.Name)).IsSome

    if
        not (BandWords.isName foe.Name || isCounted || isGroupsName && BandWords.isLook foe.Concept)
        || foe.Name.Contains "Leader"
    then
        foe.Name
    elif not talks then
        $"Largest {noun}"
    elif (BandWords.one (BandWords.head foe.Name)).IsNone && not (BandWords.isName foe.Name) then
        // "The Black Tide" is the band, but "Hooded Smuggler" is somebody.
        if foe.Name.StartsWith "The " then $"{noThe foe.Name} Leader" else foe.Name
    else
        match BandWords.noun foe.Name with
        | Some noun when foe.Name.EndsWith(BandWords.head foe.Name) ->
            let front = foe.Name[.. foe.Name.Length - (BandWords.head foe.Name).Length - 1]
            $"{noThe (front + noun)} Leader"
        | _ -> (if foe.Name.Contains "'" then $"Leader of {noThe foe.Name}" else $"Leader of the {noThe foe.Name}")

/// A name that nobody in the story has had, and the look that goes with it.
let private somebodyNew (rng: Rng) (world: World) (foe: Character) (noun: string) (count: int) =
    let looks = if Srd.talks foe.StatBlock then people else creatures
    let first = rng.Next looks.Length - 1

    let taken = world.Characters.Values |> Seq.map (_.Name >> Names.nameKey) |> Set.ofSeq

    [ for index in 0 .. looks.Length - 1 -> looks[(first + index) % looks.Length] ]
    |> List.map (fun (word, look) -> $"{word} {noun}", look)
    |> List.filter (fun (name, _) -> not (taken.Contains(Names.nameKey name)))
    |> List.truncate count

let private madeBeside (world: World) (foe: Character) (name: string, look: string) =
    let look =
        match clothes.Match foe.Visual with
        | found when found.Success -> $"""{look}, in {found.Groups["worn"].Value.ToLowerInvariant()} like the others"""
        | _ -> look

    Decide.newNpc
        world
        { Name = name
          Pronouns = (if Srd.talks foe.StatBlock then Some Pronouns.They else Some Pronouns.It)
          Concept = $"one of {foe.Name}"
          Visual = look
          Description = look
          StatBlock = foe.StatBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }
        foe.Location
        (CharacterId(Slug.unique (World.idTaken world) (Slug.ofName name)))

// ---------- when ----------

/// The words of the page that made somebody; None when nothing is told of it (the opening's own people). `beat`: the page that
/// is being written.
let private toldAt (pages: Page list) (beat: string) (id: CharacterId) =
    let isMade (page: Page) =
        Evolve.pageEvents page
        |> List.exists (function
            | CharacterCreated made -> made.Id = id
            | _ -> false)

    pages
    |> List.tryFind isMade
    |> Option.map (fun page -> $"{page.Beat}\n{page.Narration}")
    |> Option.defaultValue beat

/// Somebody who has fought alone is alone.
let private hasFought (pages: Page list) (id: CharacterId) =
    pages
    |> List.exists (
        Evolve.pageEvents
        >> List.exists (function
            | FightBegan fight -> fight.Order |> List.exists (fun one -> one.Id = id)
            | CombatantJoined joined -> joined.Id = id
            | _ -> false)
    )

/// May this foe stand for several: no swarm, nobody's prisoner, not hurt, and the only one of its kind there.
let private mayStand (world: World) (foe: Character) =
    let isLikeIt (other: Character) =
        other.Id <> foe.Id
        && other.Kind = NonPlayer
        && other.StatBlock = foe.StatBlock
        && other.Location = foe.Location
        && (other.Attitude = Hostile || other.Life <> Alive)
        && not (World.isBound world other || World.isCaptive other)

    foe.Kind = NonPlayer
    && foe.Joined.IsNone
    && foe.Life = Alive
    && foe.Location = world.PartyLocation
    && foe.Hp.Current >= foe.Hp.Max
    && not (
        foe.StatBlock |> Option.exists _.StartsWith("swarm")
        || foe.Name.Contains("swarm", System.StringComparison.OrdinalIgnoreCase)
    )
    && not (World.isBound world foe || World.isCaptive foe)
    && (World.bandOf world foe.Id).IsNone
    && not (world.Characters.Values |> Seq.exists isLikeIt)

/// The events by which each foe of a fight about to begin that stands for several is several: the others made, then
/// `BandGathered`. The foe keeps its id, for the plan is tied to it. None while a fight runs, so an older story's fight goes on
/// as it was. The dice for names are a stream of their own.
let gather
    (difficulty: StoryDifficulty option)
    (storySeed: uint64)
    (number: int)
    (pages: Page list)
    (beat: string)
    (world: World)
    (foes: CharacterId list)
    : Event list =
    let gathered (world: World) (foe: Character) =
        let telling = toldAt pages beat foe.Id

        // A monster that only the page had (`WhomBlow.made`) has its name for a concept and the page's sentences for a look:
        // "People run as the lizard drops from the roof" tells of one lizard. Its name says what it is, and is nobody's own; its
        // stat block is a guess. The storyteller's own words for a look count, though the page has them too.
        let isNewHere =
            foe.Visual <> ""
            && foe.Concept = foe.Name.ToLowerInvariant()
            && telling.Contains((Regex.Split(foe.Visual.Trim(), @"(?<=[.!?])\s+")[0]))

        let looks = if isNewHere then [ foe.Concept ] else [ foe.Visual; foe.Description; foe.Concept ]

        let isSomebody = not isNewHere && Names.isNamedPerson foe.Name && not (BandWords.isName foe.Name)

        let block = if isNewHere then None else foe.StatBlock

        // A page counts the men beside somebody with a name, not them.
        let page = if isSomebody then "" else telling
        let told = BandWords.told foe.Name looks block page

        if not told.IsMany || BandWords.areChildren (foe.Name :: looks) then
            []
        else
            let others =
                world.Characters.Values
                |> Seq.filter (fun other ->
                    other.Id <> foe.Id
                    && other.Location = world.PartyLocation
                    && other.Kind = NonPlayer
                    && other.Life = Alive
                    // A prisoner lying there fights nobody.
                    && not (World.isBound world other || World.isCaptive other)
                    && (other.Attitude = Hostile || List.contains other.Id foes))
                |> Seq.toList

            let count = size difficulty world others told.Count foe
            let noun = BandWords.nounIn foe.Name page |> Option.defaultValue (blockNoun foe)
            let rng = Rng.forKey storySeed number $"band:{Id.character foe.Id}"

            let after, made =
                somebodyNew rng world foe noun (count - 1)
                |> List.fold
                    (fun (there: World, events) one ->
                        let made = madeBeside there foe one
                        Evolve.fold there made, events @ made)
                    (world, [])

            let new' =
                made
                |> List.choose (function
                    | CharacterCreated one -> Some one.Id
                    | _ -> None)

            let name = leaderName noun foe

            let isTaken =
                after.Characters.Values
                |> Seq.exists (fun other -> other.Id <> foe.Id && Names.nameKey other.Name = Names.nameKey name)

            made
            @ [ BandGathered
                    { Called = foe.Name
                      Leader = foe.Id
                      LeaderCalled = (if isTaken then foe.Name else name)
                      Others = new'
                      HungBack =
                        match told.Count with
                        | Some count -> count > new'.Length + 1
                        | None -> new'.IsEmpty } ]

    if world.Combat.IsSome then
        []
    else
        foes
        |> List.fold
            (fun (now: World, events) id ->
                match now.Characters.TryFind id with
                | Some foe when mayStand now foe && not (hasFought pages id) ->
                    let coming = gathered now foe
                    Evolve.fold now coming, events @ coming
                | _ -> now, events)
            (world, [])
        |> snd

/// The others who came with these events.
let joining (events: Event list) =
    events
    |> List.collect (function
        | BandGathered band -> band.Others
        | _ -> [])

/// Blows and harmful spells at a band's member who has fallen or gone, at one who still stands here: "the nearest raider" is
/// a living one. Not when the words give the fallen one's own name.
let standIn (world: World) (input: string) (action: PlannedAction) : PlannedAction =
    let stands (one: Character) =
        one.Life = Alive
        && one.Location = world.PartyLocation
        && one.Attitude = Hostile
        && not (World.isBound world one)

    // "I kick the body", "I search the dead raider": the fallen one it is. Not "I step over the body and strike", nor "I
    // strike him dead".
    let isOfBody =
        Regex.IsMatch(
            input,
            @"(?<!\b(?:over|past|from|behind|beside|around|across|near|by|leave|leaving|ignore|ignoring)\s+(?:(?:the|his|her|their|its|that|a)\s+)?(?:\w+\s+)?)\b(?:bod(?:y|ies)|corpses?|carcass(?:es)?|(?:the|his|her|their|its|that|this|a)\s+(?:dead|fallen|slain)\s+[a-z]+)\b",
            RegexOptions.IgnoreCase
        )

    let meant (id: CharacterId) =
        match world.Characters.TryFind id, World.bandOf world id with
        | Some target, Some band when
            not (stands target)
            && not isOfBody
            // "cuts the prisoner's throat"
            && not (List.contains id (RightTarget.spentMeant world input))
            && not (input.Contains(target.Name, System.StringComparison.OrdinalIgnoreCase))
            ->
            World.bandMembers band
            |> List.tryFind (fun mate -> world.Characters.TryFind mate |> Option.exists stands)
            |> Option.defaultValue id
        | _ -> id

    match action.Kind with
    | Attack(target, weapon) ->
        { action with
            Kind = Attack(meant target, weapon) }
    // One who has yielded may be questioned; only the dead are not wrestled with.
    | Contest(check, opponent, opposing) when
        world.Characters.TryFind opponent |> Option.exists (fun one -> one.Life = Dead)
        ->
        { action with
            Kind = Contest(check, meant opponent, opposing) }
    | Cast(SpellId key, targets) when Spells.tryFind key |> Option.exists Spells.harms ->
        { action with
            Kind = Cast(SpellId key, targets |> List.map meant |> List.distinct) }
    | _ -> action

/// What a blow's words say that it is at.
type private Object =
    {
        /// "watchman", "nearest" of "strikes at the nearest watchman with her sword".
        Words: Set<string>
        /// Those of them that the player wrote.
        Said: Set<string>
        /// "the one behind him"
        IsOne: bool
    }

/// Nothing counts after what the blow is made with, or where on the body it lands.
let private objectOf (input: string) (intent: string) : Object =
    let wordsOf (text: string) =
        Regex.Matches(text.ToLowerInvariant(), "[a-z]+(?:-[a-z]+)*") |> Seq.map _.Value |> Set.ofSeq

    // "fires an arrow at the other wolf": the wolf, not the arrow.
    let start =
        if Regex.IsMatch(intent, @"\bat\b", RegexOptions.IgnoreCase) then
            @"\bat\b"
        else
            @"\b(?=(?:the|an?|another|one)\b)"

    let found =
        Regex.Match(
            intent,
            start
            + @"\s*(?<object>.*?)(?=$|[.,;:!?]|['’]s\b|\b(?:with|using|while|as|and|before|then|from|in|through|across|over|to|into)\b)",
            RegexOptions.IgnoreCase
        )

    let plain =
        set
            [ "the"
              "a"
              "an"
              "of"
              "one"
              "his"
              "her"
              "their"
              "its"
              "him"
              "them"
              "it"
              "he"
              "she"
              "they"
              "this"
              "that"
              "these"
              "those"
              "same"
              "also"
              "too"
              "again" ]

    let all = wordsOf found.Groups["object"].Value
    let words = Set.difference all plain

    { Words = words
      Said = Set.intersect words (wordsOf input)
      IsOne = all.Contains "one" }

/// "the other one", "the second": never the one who is struck first.
let private another = set [ "other"; "another"; "others"; "second"; "third"; "fourth"; "next"; "last" ]

/// "Bram strikes the nearest, Mira the one behind him": where the player's words set the foes of a band apart, each blow goes to a
/// foe of its own. The line was read while the band was still one, so every blow is at its leader. The leader keeps the blow
/// that names him. A blow whose words set nobody apart stays where it is, and so does one for which nobody is left.
let spread (world: World) (input: string) (gathered: Event list) (actions: PlannedAction list) : PlannedAction list =
    let targetOf (action: PlannedAction) =
        match action.Kind with
        | Attack(target, _) -> Some target
        | Cast(SpellId key, [ target ]) when
            Spells.tryFind key
            |> Option.exists (fun spell -> spell.Targets <> Spells.Area && Spells.harms spell)
            ->
            Some target
        | _ -> None

    let at (target: CharacterId) (action: PlannedAction) =
        match action.Kind with
        | Attack(_, weapon) ->
            { action with
                Kind = Attack(target, weapon) }
        | Cast(spell, _) ->
            { action with
                Kind = Cast(spell, [ target ]) }
        | _ -> action

    // Two names for one foe ("the zombie", "the creature") set nobody apart: the same noun must be told of in two ways.
    let areApart (one: Object) (other: Object) =
        let more = Set.difference one.Said other.Said
        let less = Set.difference other.Said one.Said

        let isSameNoun = one.IsOne || other.IsOne || not (Set.intersect one.Words other.Words).IsEmpty

        // "hits another", but not "delivers another heavy blow".
        let isOther (this: Object) (that: Object) =
            (Set.difference this.Said that.Said |> Set.exists another.Contains)
            && (isSameNoun || this.Words.IsSubsetOf another)

        let isLeader (this: Object) = this.Said.Contains "leader"

        (not more.IsEmpty && not less.IsEmpty && (isSameNoun || isLeader one <> isLeader other))
        || isOther one other
        || isOther other one

    let spreadBand (actions: PlannedAction list) (band: Band) =
        let blows =
            actions
            |> List.indexed
            |> List.filter (fun (_, action) ->
                List.contains action.Actor world.Party && targetOf action = Some band.Leader)
            |> List.map (fun (index, action) -> index, objectOf input action.Intent)

        let ofLeader =
            Regex.Matches(band.LeaderCalled.ToLowerInvariant(), "[a-z]+")
            |> Seq.map _.Value
            |> Seq.filter (fun word -> word = "leader" || word = "largest")
            |> Set.ofSeq

        // The leader's own first, "the other" last, and else in the words' order.
        let groups =
            blows
            |> List.sortBy (fun (_, words) ->
                if not (Set.intersect words.Said ofLeader).IsEmpty then 0
                elif (Set.intersect words.Said another).IsEmpty then 1
                else 2)
            |> List.fold
                (fun (groups: (Object * int list) list) (index, words) ->
                    match groups |> List.tryFindIndex (fun (theirs, _) -> not (areApart theirs words)) with
                    | Some place ->
                        groups
                        |> List.mapi (fun at (theirs, indices) ->
                            if at = place then theirs, index :: indices else theirs, indices)
                    | None -> groups @ [ words, [ index ] ])
                []

        let moved =
            List.zip
                (groups |> List.truncate (band.Others.Length + 1))
                (World.bandMembers band |> List.truncate groups.Length)
            |> List.collect (fun ((_, indices), foe) -> indices |> List.map (fun index -> index, foe))
            |> Map.ofList

        actions
        |> List.mapi (fun index action ->
            match moved.TryFind index with
            | Some foe -> at foe action
            | None -> action)

    gathered
    |> List.choose (function
        | BandGathered band when not band.Others.IsEmpty -> Some band
        | _ -> None)
    |> List.fold spreadBand actions

/// Those who take up the fight again because one of their band, who had given up as they had, is struck: they stand there, can act
/// and are nobody's prisoner. `events`: the round's so far.
let roused (before: World) (events: Event list) : CharacterId list =
    let after = Evolve.fold before events

    let struck =
        events
        |> List.choose (function
            | AttitudeChanged(who, Hostile) -> before.Characters.TryFind who
            | _ -> None)
        |> List.filter (fun one -> one.Kind = NonPlayer && one.Attitude <> Hostile)
        |> List.distinctBy _.Id

    struck
    |> List.collect (World.bandMates before)
    |> List.distinctBy _.Id
    |> List.choose (fun mate -> after.Characters.TryFind mate.Id)
    |> List.filter (fun mate ->
        mate.Kind = NonPlayer
        && mate.Joined.IsNone
        && mate.Attitude <> Hostile
        && mate.Location = after.PartyLocation
        && Sheet.canAct mate
        && not (World.isBound after mate || World.isCaptive mate))
    |> List.map _.Id

/// Code's own words for the page on which a band that had given up fights again. `before`: the world as the page began.
let toldRoused (before: World) (after: World) (events: Event list) : string list =
    match
        events
        |> List.choose (function
            | AttitudeChanged(who, Hostile) -> Some who
            | _ -> None)
        |> List.distinct
        |> List.filter (fun id ->
            before.Characters.TryFind id
            |> Option.exists (fun one -> one.Attitude <> Hostile && not (World.bandMates before one).IsEmpty)
            && after.Characters.TryFind id |> Option.exists (fun one -> one.Attitude = Hostile && one.Life = Alive))
    with
    | [] -> []
    | [ one ] -> [ $"{World.characterName after one} had given up, and now takes up the fight again." ]
    | several ->
        [ $"{several |> List.map (World.characterName after) |> Names.joinAnd} had given up, and now take up the fight again." ]

let private inWords count =
    match count with
    | 2 -> "Two"
    | 3 -> "Three"
    | _ -> string count

/// Code's own words for the page on which a band is several: who stands with the leader, and that the rest are gone.
let told (world: World) (events: Event list) : string list =
    [ for event in events do
          match event with
          | BandGathered band ->
              let leader = World.characterName world band.Leader
              let others = band.Others |> List.map (World.characterName world)

              match others with
              | [] -> ()
              | [ one ] -> $"One more stands with {leader}: {one}."
              | _ -> $"{inWords others.Length} more stand with {leader}: {Names.joinAnd others}."

              if band.HungBack then
                  $"The rest of those with {leader} hang back, and are soon gone."
          | _ -> () ]
