/// The named-target check (#132; docs/design/code-vs-model.md, move 2). The Interpreter and the orders call pick a
/// target from an id enum, so words that name a creature who is not here ("the goblin chief") are mapped onto someone
/// who is. Code refuses that attack: when the player's words name a creature nobody here answers to, and do not name
/// the chosen target, the act is Impossible. Pronouns, "the nearest one" and group words ("the wolves", "them") name
/// nobody, so they pass. The matching is conservative: it refuses only when the words clearly name someone absent.
module RPGGen.Core.Targets

open System.Text.RegularExpressions

/// Creature words (singular only: "the wolves" is a group word). The names of the stat blocks on offer, less the words that also
/// describe ("Brown Bear", "Giant Rat"), are titles ("Bandit Captain") or are loose words for people: "the guard" was
/// a Hooded Watchman in a 9 Dec story run (`-114132-merged-dev`), so guard, noble, priest and commoner name nobody.
/// Plus common monsters with no stat block yet.
let kinds =
    let fromBlocks =
        Srd.offeredBlocks |> List.collect (fun block -> Cues.words block.Name |> Set.toList) |> Set.ofList

    let loose =
        set
            [ "brown"
              "giant"
              "captain"
              "warrior"
              "scout"
              "acolyte"
              "guard"
              "noble"
              "priest"
              "commoner" ]

    Set.difference fromBlocks loose
    |> Set.union (
        set
            [ "goblin"
              "hobgoblin"
              "bugbear"
              "kobold"
              "orc"
              "troll"
              "gnoll"
              "dragon"
              "spider"
              "snake"
              "boar"
              "ghoul"
              "ghost"
              "wraith"
              "vampire"
              "werewolf"
              "harpy" ]
    )

/// Title words. Beside a creature word ("the goblin chief") or in a capitalised name ("Harbourmaster Corvo") they
/// name someone; alone ("the leader") they may be what an earlier page called someone here, so they name nobody.
let titles =
    set
        [ "captain"
          "chief"
          "chieftain"
          "boss"
          "leader"
          "lookout"
          "guard"
          "archer"
          "warrior"
          "scout"
          "acolyte"
          "sergeant"
          "harbourmaster"
          "harbormaster"
          "mayor"
          "sheriff"
          "lord"
          "lady"
          "king"
          "queen"
          "shaman" ]

/// Words that lead a creature word: "the goblin", "that wolf".
let private determiners = set [ "the"; "a"; "an"; "that"; "this" ]

/// Words that end a noun phrase before its creature word: "the rope and the wolf" is not one phrase.
let private breaks =
    set
        [ "and"
          "or"
          "but"
          "of"
          "with"
          "to"
          "at"
          "in"
          "on"
          "by"
          "from"
          "for"
          "while"
          "then"
          "as"
          "it"
          "him"
          "her"
          "them" ]

/// Verbs (and "at") after which a capitalised name is what the act is aimed at: "strikes Old Tam", "fires at Corvo".
let private aimed =
    Cues.wholeWords
        [ @"attack\w*"
          @"strikes?"
          @"stabs?"
          @"shoots?"
          @"hits?"
          @"slash\w*"
          @"punch\w*"
          @"kicks?"
          @"charges?"
          @"shoves?"
          @"grapples?"
          @"tackles?"
          @"smites?"
          @"cuts?"
          "at" ]

type private Token =
    {
        Lower: string
        Capital: bool
        /// First word of a sentence: its capital says nothing.
        Initial: bool
        Start: int
        Length: int
    }

/// A creature the words name: its words that must all be found in a character's words, in the text's order.
type Mention =
    { Phrase: string
      Keys: Set<string>
      Start: int
      Length: int }

let private tokens (text: string) =
    Regex.Matches(text, @"[A-Za-z][A-Za-z0-9]*(?:['’][A-Za-z]+)?")
    |> Seq.map (fun found ->
        // "chief's" is "chief"; "o'clock" stays as it is.
        let word = Regex.Replace(found.Value, @"['’][sS]$", "")
        let before = text.Substring(0, found.Index).TrimEnd()

        { Lower = word.ToLowerInvariant()
          Capital = System.Char.IsUpper word[0]
          Initial = before.Length = 0 || ".!?:;\"“".Contains before[before.Length - 1]
          Start = found.Index
          Length = word.Length })
    |> Array.ofSeq

/// Every word a character answers to: name, id, concept, looks, description, stat block and class.
let wordsOf (character: Character) =
    [ character.Name
      Id.character character.Id
      character.Concept
      character.Visual
      character.Description
      character.StatBlock |> Option.defaultValue ""
      character.Class |> Option.defaultValue "" ]
    |> String.concat " "
    |> Cues.words

let private answers (character: Character) (mention: Mention) = Set.isSubset mention.Keys (wordsOf character)

let private mentionOf (found: Token array) =
    { Phrase = found |> Array.map _.Lower |> String.concat " "
      Keys = found |> Array.map _.Lower |> Set.ofArray
      Start = found[0].Start
      Length = (Array.last found).Start + (Array.last found).Length - found[0].Start }

/// "the scarred wolf", "the goblin chief", "a bandit captain": a determiner, at most two words, a creature word and
/// an optional title after it. The word before the creature word counts only when it is a title, or when it tells
/// apart a character the world knows ("scarred" for the Scarred Wolf); "the snarling wolf" and "the nearest goblin"
/// are just "wolf" and "goblin".
let private creatureMentions (world: World) (words: Token array) =
    let known = world.Characters.Values |> List.ofSeq

    let tellsApart (modifier: string) (kind: string) =
        titles.Contains modifier
        || known
           |> List.exists (fun character ->
               (Cues.words character.Name).Contains modifier && (wordsOf character).Contains kind)

    words
    |> Array.mapi (fun index token -> index, token)
    |> Array.filter (fun (_, token) -> determiners.Contains token.Lower)
    |> Array.choose (fun (index, _) ->
        [ index + 1 .. min (index + 3) (words.Length - 1) ]
        |> List.takeWhile (fun position ->
            not (breaks.Contains words[position].Lower || determiners.Contains words[position].Lower))
        |> List.tryFind (fun position -> kinds.Contains words[position].Lower)
        |> Option.map (fun position ->
            let kind = words[position].Lower

            let before =
                if position - 1 > index && tellsApart words[position - 1].Lower kind then
                    [ words[position - 1] ]
                else
                    []

            let after =
                if position + 1 < words.Length && titles.Contains words[position + 1].Lower then
                    [ words[position + 1] ]
                else
                    []

            mentionOf (Array.ofList (before @ [ words[position] ] @ after))))
    |> List.ofArray

/// The words of each known place's and thing's name.
let private placesAndThings (world: World) =
    [ for location in world.Locations.Values -> location.Name
      for item in world.Items.Values -> item.Name ]
    |> List.map Cues.words

/// A capitalised name of up to three words, not at a sentence start, that holds a title or creature word
/// ("Harbourmaster Corvo") or follows an attack word ("strikes Old Tam"). A known place or thing is not a creature.
let private properMentions (world: World) (text: string) (words: Token array) =
    let placesAndThings = placesAndThings world

    let isName (token: Token) = token.Capital && not token.Initial && token.Lower <> "i"

    words
    |> Array.mapi (fun index token -> index, token)
    |> Array.filter (fun (index, token) -> isName token && (index = 0 || not (isName words[index - 1])))
    |> Array.choose (fun (index, _) ->
        let run = words[index .. min (index + 2) (words.Length - 1)] |> Array.takeWhile isName

        let keyWords = run |> Array.filter (fun token -> token.Lower <> "the" && token.Lower <> "of")
        let lowers = keyWords |> Array.map _.Lower |> Set.ofArray
        let before = text.Substring(0, run[0].Start)

        let titled = lowers |> Set.exists (fun word -> titles.Contains word || kinds.Contains word)
        let afterAttack = aimed.IsMatch(Regex.Match(before, @"(\S+)\s*$").Value)
        let placeOrThing = placesAndThings |> List.exists (Set.isSubset lowers)

        if keyWords.Length > 0 && (titled || afterAttack) && not placeOrThing then
            Some(mentionOf keyWords)
        else
            None)
    |> List.ofArray

/// A word of a known person's name, as the name writes it (Cues.namingWords: "Corvin" or "Hale" for Corvin Hale, not
/// "Old" for Old Tam), wherever it stands (#247): "sneaks up on Corvin" names Corvin though it is neither titled nor
/// after an attack word. A word that is also a word of a known place's or thing's name is not one ("Vale" in "Vale
/// Road"), as `properMentions` leaves a place or a thing out.
let private nameMentions (world: World) (voice: string) =
    let placesAndThings = Set.unionMany (placesAndThings world)

    world.Characters.Values
    |> Seq.collect (fun character -> Cues.namingWords character.Name)
    |> Seq.distinct
    |> Seq.filter (fun word -> not (placesAndThings.Contains(word.ToLowerInvariant())))
    |> Seq.collect (fun word ->
        Regex.Matches(voice, Cues.boundedPattern "A-Za-z0-9" word)
        |> Seq.map (fun found ->
            { Phrase = word.ToLowerInvariant()
              Keys = Set.singleton (word.ToLowerInvariant())
              Start = found.Index
              Length = found.Length }))
    |> List.ofSeq

/// The creatures the player's own words (not a quoted line) name: creature words, titled or attacked names, then a
/// bare word of a known person's name.
let mentions (world: World) (input: string) =
    let voice = Cues.outsideQuotes input
    let words = tokens voice
    creatureMentions world words @ properMentions world voice words @ nameMentions world voice

/// Who counts as here: in a fight the party and the combatants, otherwise everyone at the party's place whom the
/// players can see (as PlayersView.present: the party, and anyone not tagged hidden; the Interpreter passes its view's
/// world, where what the arc made and no page named is tagged hidden too, #247). Not the dead. Anyone else still counts
/// as known, so words that name a hidden person name someone absent.
let private here (world: World) =
    let ids =
        match world.Combat with
        | Some fight -> fight.Order |> List.map _.Id |> List.append world.Party |> Set.ofList
        | None ->
            World.present world
            |> List.filter (fun character ->
                List.contains character.Id world.Party || not (character.Tags.Contains "hidden"))
            |> List.map _.Id
            |> Set.ofList

    world.Characters.Values
    |> Seq.filter (fun character -> ids.Contains character.Id && character.Life <> Dead)
    |> List.ofSeq

/// Space-separated lower-case words, padded, for phrase search.
let private flat (text: string) = " " + Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9]+", " ").Trim() + " "

/// The mentions that name nobody here. One that no known character answers to and that the story text (`story`,
/// the state slice the call saw) already uses is a title from an earlier page, not clearly absent.
let absent (world: World) (story: string) (input: string) =
    let present = here world
    let known = world.Characters.Values |> List.ofSeq
    let told = flat story

    mentions world input
    |> List.filter (fun mention ->
        not (present |> List.exists (fun character -> answers character mention))
        && (known |> List.exists (fun character -> answers character mention)
            || not (told.Contains(" " + mention.Phrase + " "))))

/// The creature that the words name and who is not here, when they do not name the target (outside that creature's
/// words: "the goblin chief" does not name the Goblin Lookout).
let private missed (world: World) (story: string) (input: string) (target: CharacterId) =
    match absent world story input, world.Characters.TryFind target with
    | [], _
    | _, None -> None
    | missing, Some chosen ->
        let voice = Cues.outsideQuotes input

        let blanked =
            missing
            |> List.fold
                (fun (text: string) mention ->
                    text.Substring(0, mention.Start)
                    + System.String(' ', mention.Length)
                    + text.Substring(mention.Start + mention.Length))
                voice

        // Read with the absent mentions blanked: "Vale" inside an absent "Orrin Vale" does not name Mara Vale (#247).
        let named =
            mentions world blanked |> List.exists (answers chosen)
            || Cues.namesSomeone chosen.Name (Id.character chosen.Id) blanked

        if named then None else Some missing.Head

let private noneHere (mention: Mention) = $"there is no {mention.Phrase} here to attack"

/// Why an attack or contest on `target` is Impossible, if it is (`missed`).
let refusal (world: World) (story: string) (input: string) (target: CharacterId) =
    missed world story input target |> Option.map noneHere

/// Why nobody here can be aimed at somebody whom the party left behind (#544): where they were left. A bare "not here" made
/// the model tell that they had fled, and every later page kept to it. Only when the party last met them (`met`) where they
/// still are: else nobody can know it. None too for the dead and the hidden.
let private leftBehind (met: Map<CharacterId, LocationId>) (world: World) (person: Character) =
    if
        person.Location = world.PartyLocation
        || person.Life = Dead
        || person.Tags.Contains "hidden"
        || met.TryFind person.Id <> Some person.Location
    then
        None
    else
        world.Locations.TryFind person.Location
        |> Option.map (fun place -> $"{person.Name} was left behind at {place.Name} and did not follow")

/// `leftBehind`; else, when the words name another place ("We go back to the cliff foot, and Mira shoots at Corvin"), only
/// that they are not here yet, since the act is judged before the walk.
let private elsewhere (met: Map<CharacterId, LocationId>) (world: World) (input: string) (person: Character) =
    let said = flat (Cues.outsideQuotes input)

    let isNamed (place: Location) =
        place.Id <> world.PartyLocation
        && said.Contains(flat (Regex.Replace(place.Name, "^the ", "", RegexOptions.IgnoreCase)))

    leftBehind met world person
    |> Option.orElseWith (fun () ->
        if
            person.Life <> Dead
            && not (person.Tags.Contains "hidden")
            && world.Locations.Values |> Seq.exists isNamed
        then
            Some $"{person.Name} is not here yet"
        else
            None)

/// The acts the check reads: an attack, or a shove or grapple (a contest of strength). Not a talking contest: "bribe
/// the guard" (Deception against a Hooded Watchman) loosely names the one it is aimed at.
let aimedAt (kind: ActionKind) =
    match kind with
    | Attack(target, _)
    | Contest(OfStrength, target, _) -> Some target
    // A feature that strikes a foe (#27: Flurry of Blows).
    | UseFeature(_, Some target) when usableOf kind |> Option.exists (fun entry -> entry.Aim = Features.Foe) ->
        Some target
    // A spell aimed against someone (#119): its first target.
    | Cast _ ->
        match harmfulCast kind with
        | Some(target :: _) -> Some target
        | _ -> None
    | _ -> None

/// The checks a hostile act with no target is written as: strength and agility (a shove, grapple or trip).
let private physical (kind: ActionKind) =
    match kind with
    | Check(_, (SkillCheck(Athletics | Acrobatics) | AbilityCheck(Strength | Dexterity)), _, _, _) -> true
    | _ -> false

/// The verbs of a hostile act (#256): a shove, grapple, trip or throw the Interpreter may write as a check with no
/// target, when the one it is aimed at is not among the ids it can pick. Only the forms an actor uses (base, -s,
/// -ing): "attacked" and "attacker" tell of someone else's act.
let private hostile =
    Cues.wholeWords
        [ "attack|attacks|attacking"
          "strike|strikes|striking"
          "stab|stabs|stabbing"
          "shoot|shoots|shooting"
          "hit|hits|hitting"
          "slash|slashes|slashing"
          "punch|punches|punching"
          "kick|kicks|kicking"
          "charge|charges|charging"
          "smite|smites|smiting"
          "cut|cuts|cutting"
          "shove|shoves|shoving"
          "push|pushes|pushing"
          "grab|grabs|grabbing"
          "grapple|grapples|grappling"
          "seize|seizes|seizing"
          "restrain|restrains|restraining"
          "disarm|disarms|disarming"
          "pin|pins|pinning"
          "trip|trips|tripping"
          "tackle|tackles|tackling"
          "knock|knocks|knocking"
          "drag|drags|dragging"
          "throw|throws|throwing"
          "hurl|hurls|hurling"
          "smash|smashes|smashing"
          "slam|slams|slamming"
          "bash|bashes|bashing"
          "ram|rams|ramming"
          "wrestle|wrestles|wrestling"
          "bowl|bowls|bowling"
          "choke|chokes|choking"
          "throttle|throttles|throttling" ]

/// What follows a hostile verb when the name after it is its object: nothing or an article ("trips Orrin", "slams the
/// Goblin Skulker"), or one thing driven into, onto or against them ("smashes her shield into Pell Ashdown").
let private objectGap =
    Regex(
        @"^\s+(?:(?:the|a|an)\s+)?$|^\s+(?:(?:her|his|their|its|my|a|an|the)\s+)?[A-Za-z]+\s+(?:into|onto|against)\s+(?:the\s+)?$",
        RegexOptions.IgnoreCase
    )

/// The people the world knows, not in view, whom a hostile verb takes as its object (#256), each with the party member
/// named nearest before the verb, whose act it is. A line that names no member before the verb gives none ("I shove
/// Orrin" is not refused). Not a possessive of the person's name ("grabs Orrin's satchel", "kicks in Corvin Hale's
/// door", "takes Thomas' purse").
let private hostileTargets (world: World) (story: string) (input: string) =
    let voice = Cues.outsideQuotes input
    let known = world.Characters.Values |> List.ofSeq

    let members =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.collect (fun partyMember ->
            Cues.namingWords partyMember.Name
            |> Seq.collect (fun word ->
                Regex.Matches(voice, Cues.boundedPattern "A-Za-z0-9" word, RegexOptions.IgnoreCase))
            |> Seq.map (fun found -> found.Index, partyMember.Id)
            |> List.ofSeq)

    let actorBefore (index: int) =
        members
        |> List.filter (fun (start, _) -> start < index)
        |> List.sortBy fst
        |> List.tryLast
        |> Option.map snd

    // The rest of the person's name after the mention ("Hale" after "Corvin"), then 's, or a bare ' after an s.
    let possessive (mention: Mention) (person: Character) =
        let rest = voice.Substring(mention.Start + mention.Length)
        let nameWords = Cues.words person.Name

        let continued =
            Regex.Matches(rest, @"\G\s+([A-Za-z0-9]+)")
            |> Seq.takeWhile (fun found -> nameWords.Contains(found.Groups[1].Value.ToLowerInvariant()))
            |> List.ofSeq

        let lastWord, tail =
            match List.tryLast continued with
            | Some found -> found.Groups[1].Value, rest.Substring(found.Index + found.Length)
            | None -> voice.Substring(mention.Start, mention.Length), rest

        Regex.IsMatch(tail, @"^['’]s\b")
        || (lastWord.EndsWith("s", System.StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(tail, @"^['’](?![A-Za-z])"))

    let missing =
        absent world story input
        |> List.choose (fun mention ->
            known
            |> List.tryFind (fun character -> answers character mention)
            |> Option.filter (possessive mention >> not)
            |> Option.map (fun person -> mention, person))

    [ for verb in hostile.Matches voice do
          let after = verb.Index + verb.Length

          for mention, person in missing do
              if after <= mention.Start && objectGap.IsMatch(voice.Substring(after, mention.Start - after)) then
                  match actorBefore verb.Index with
                  | Some actor -> yield actor, person
                  | None -> () ]

/// The named-target check on a list of actions: an attack, shove or grapple on someone the words do not name, when
/// they name someone absent, becomes Impossible. So does a strength or agility check with no target when a hostile verb
/// in its actor's words takes a person the world knows, not in view, as its object (#256: "trips Orrin"; on round pages
/// too). Words about someone absent that aim nothing at them ("searches for Orrin's tracks", "recalls who attacked
/// Orrin") pass. Other acts, and acts already Impossible, are kept. `met`: where the party last met each person
/// (`PlayersView.lastMet`).
let refuseAbsent
    (met: Map<CharacterId, LocationId>)
    (world: World)
    (story: string)
    (input: string)
    (actions: PlannedAction list)
    =
    let targets = lazy (hostileTargets world story input)

    actions
    |> List.map (fun action ->
        let reason =
            match aimedAt action.Kind with
            | Some target ->
                missed world story input target
                |> Option.map (fun mention ->
                    // Whom the words mean: the one it is aimed at, else the only one of that name.
                    let meant =
                        world.Characters.Values |> Seq.filter (fun person -> answers person mention) |> List.ofSeq

                    meant
                    |> List.tryFind (fun person -> person.Id = target)
                    |> Option.orElse (List.tryExactlyOne meant)
                    |> Option.bind (elsewhere met world input)
                    |> Option.defaultValue (noneHere mention))
            | None when physical action.Kind ->
                targets.Force()
                |> List.tryFind (fst >> (=) action.Actor)
                |> Option.map (fun (_, person) ->
                    elsewhere met world input person |> Option.defaultValue $"{person.Name} is not here")
            | None -> None

        match reason with
        | Some reason -> { action with Kind = Impossible reason }
        | None -> action)

/// The acts still aimed at somebody left behind, once every question has picked its target ("We keep fighting", with the wolf
/// still at the last place): refused as the dice would refuse them, with where they were left (`leftBehind`). Hiding from
/// somebody is no act on them (#456).
let refuseLeftBehind (met: Map<CharacterId, LocationId>) (world: World) (actions: PlannedAction list) =
    actions
    |> List.map (fun action ->
        let target =
            match action.Kind with
            | Contest(SkillCheck Stealth, _, _) -> None
            | Contest(_, opponent, _) -> Some opponent
            | kind -> aimedAt kind

        target
        |> Option.bind world.Characters.TryFind
        |> Option.bind (leftBehind met world)
        |> Option.map (fun reason -> { action with Kind = Impossible reason })
        |> Option.defaultValue action)
