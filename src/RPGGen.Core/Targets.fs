/// The named-target check (#132; docs/design/code-vs-model.md, move 2). The Interpreter and the orders call pick a
/// target from an id enum, so words that name a creature who is not here ("the goblin chief") are mapped onto someone
/// who is. Code refuses that attack: when the player's words name a creature nobody here answers to, and do not name
/// the chosen target, the act is Impossible. Pronouns, "the nearest one" and group words ("the wolves", "them") name
/// nobody, so they pass. The matching is conservative: it refuses only when the words clearly name someone absent.
module RPGGen.Core.Targets

open System.Text.RegularExpressions

/// Creature words (singular only: "the wolves" is a group word). The SRD stat-block names, less the words that also
/// describe ("Brown Bear", "Giant Rat"), are titles ("Bandit Captain") or are loose words for people: "the guard" was
/// a Hooded Watchman in a 9 Dec story run (`-114132-merged-dev`), so guard, noble, priest and commoner name nobody.
/// Plus common monsters with no stat block yet.
let kinds =
    let fromBlocks =
        Srd.statBlocks |> List.collect (fun block -> Cues.words block.Name |> Set.toList) |> Set.ofList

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
let private aimedWords =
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
      @"cuts?" ]

let private aimed = Cues.wholeWords (aimedWords @ [ "at" ])

/// The attack verbs and the verbs of a hostile act that need not be an attack (#256): a shove, grapple, trip or throw
/// the Interpreter may write as a check with no target, when the one it is aimed at is not among the ids it can pick.
let private hostile =
    Cues.wholeWords (
        aimedWords
        @ [ @"shov\w*"
            @"push\w*"
            @"grab\w*"
            @"grappl\w*"
            @"seiz\w*"
            @"restrain\w*"
            @"disarm\w*"
            @"pin|pins|pinn\w*"
            @"trip|trips|tripp\w*"
            @"tackl\w*"
            @"knocks?"
            @"drag|drags|dragg\w*"
            @"throws?"
            @"hurl\w*"
            @"smash\w*"
            @"slam\w*"
            @"bash\w*"
            @"ram|rams|ramm\w*"
            @"wrestl\w*"
            @"bowls?"
            @"chok\w*"
            @"throttl\w*" ]
    )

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

/// A capitalised name of up to three words, not at a sentence start, that holds a title or creature word
/// ("Harbourmaster Corvo") or follows one of `verbs` ("strikes Old Tam"). A known place or thing is not a creature.
let private properMentions (verbs: Regex) (world: World) (text: string) (words: Token array) =
    let placesAndThings =
        [ for location in world.Locations.Values -> location.Name
          for item in world.Items.Values -> item.Name ]
        |> List.map Cues.words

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
        let afterAttack = verbs.IsMatch(Regex.Match(before, @"(\S+)\s*$").Value)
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
    let placesAndThings =
        [ for location in world.Locations.Values -> location.Name
          for item in world.Items.Values -> item.Name ]
        |> List.map Cues.words
        |> Set.unionMany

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
/// bare word of a known person's name. A capitalised name counts after one of `verbs`.
let private mentionsBy (verbs: Regex) (world: World) (input: string) =
    let voice = Cues.outsideQuotes input
    let words = tokens voice
    creatureMentions world words @ properMentions verbs world voice words @ nameMentions world voice

/// The creatures the player's own words name; a capitalised name counts after an attack word.
let mentions (world: World) (input: string) = mentionsBy aimed world input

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
/// the state slice the call saw) already uses is a title from an earlier page, not clearly absent. A capitalised name
/// counts after one of `verbs`.
let private absentBy (verbs: Regex) (world: World) (story: string) (input: string) =
    let present = here world
    let known = world.Characters.Values |> List.ofSeq
    let told = flat story

    mentionsBy verbs world input
    |> List.filter (fun mention ->
        not (present |> List.exists (fun character -> answers character mention))
        && (known |> List.exists (fun character -> answers character mention)
            || not (told.Contains(" " + mention.Phrase + " "))))

/// The mentions that name nobody here (`absentBy` with the attack words).
let absent (world: World) (story: string) (input: string) = absentBy aimed world story input

/// The player's own words with the absent mentions blanked: "Vale" inside an absent "Orrin Vale" does not name Mara
/// Vale (#247).
let private blank (missing: Mention list) (input: string) =
    missing
    |> List.fold
        (fun (text: string) mention ->
            text.Substring(0, mention.Start)
            + System.String(' ', mention.Length)
            + text.Substring(mention.Start + mention.Length))
        (Cues.outsideQuotes input)

/// Why an attack or contest on `target` is Impossible, if it is: the words name a creature who is not here and do
/// not name the target (outside that creature's words: "the goblin chief" does not name the Goblin Lookout).
let refusal (world: World) (story: string) (input: string) (target: CharacterId) =
    match absent world story input, world.Characters.TryFind target with
    | [], _
    | _, None -> None
    | missing, Some chosen ->
        let blanked = blank missing input

        let named =
            mentions world blanked |> List.exists (answers chosen)
            || Cues.namesSomeone chosen.Name (Id.character chosen.Id) blanked

        if named then None else Some $"there is no {missing.Head.Phrase} here to attack"

/// The acts the check reads: an attack, or a shove or grapple (an Athletics contest). Not a talking contest: "bribe
/// the guard" (Deception against a Hooded Watchman) loosely names the one it is aimed at.
let aimedAt (kind: ActionKind) =
    match kind with
    | Attack(target, _)
    | Contest(SkillCheck Athletics, target, _) -> Some target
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

/// What follows a hostile verb when the name after it is its object: nothing or an article ("trips Orrin", "slams the
/// Goblin Skulker"), or one thing driven into them ("smashes her shield into Pell Ashdown").
let private objectGap =
    Regex(
        @"^\s+(?:(?:the|a|an)\s+)?$|^\s+(?:(?:her|his|their|its|my|a|an|the)\s+)?[A-Za-z]+\s+(?:into|onto|against|at)\s+(?:the\s+)?$",
        RegexOptions.IgnoreCase
    )

/// The absent people a hostile verb takes as its object (#256), each with the party member nearest before the verb,
/// whose act it is (None when no member is named before it: "I shove Orrin"). Not a possessive ("grabs Orrin's
/// satchel", "kicks in Corvin Hale's door": the possessive ends the whole name). A hostile verb aims a name here
/// ("bowls Old Tam over"), as an attack verb does for every act.
let private hostileTargets (world: World) (story: string) (input: string) =
    let voice = Cues.outsideQuotes input

    let members =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.collect (fun partyMember ->
            Cues.namingWords partyMember.Name
            |> Seq.collect (fun word -> Regex.Matches(voice, Cues.boundedPattern "A-Za-z0-9" word))
            |> Seq.map (fun found -> found.Index, partyMember.Id)
            |> List.ofSeq)

    let actorBefore (index: int) =
        members
        |> List.filter (fun (start, _) -> start < index)
        |> List.sortBy fst
        |> List.tryLast
        |> Option.map snd

    let possessive (mention: Mention) =
        Regex.IsMatch(voice.Substring(mention.Start + mention.Length), @"^(?:\s+[A-Z][A-Za-z0-9]*)*['’]s\b")

    let missing = absentBy hostile world story input |> List.filter (possessive >> not)

    [ for verb in hostile.Matches voice do
          let after = verb.Index + verb.Length

          for mention in missing do
              if after <= mention.Start && objectGap.IsMatch(voice.Substring(after, mention.Start - after)) then
                  yield actorBefore verb.Index, mention ]

/// The named-target check on a list of actions: an attack, shove or grapple on someone the words do not name, when
/// they name someone absent, becomes Impossible. So does a strength or agility check with no target when a hostile verb
/// in its actor's words takes someone absent as its object (#256: "trips Orrin"; on round pages too). Words about
/// someone absent that aim nothing at them ("searches for Orrin's tracks", "recalls who attacked Orrin") pass. Other
/// acts, and acts already Impossible, are kept.
let refuseAbsent (world: World) (story: string) (input: string) (actions: PlannedAction list) =
    let targets = hostileTargets world story input

    actions
    |> List.map (fun action ->
        let reason =
            match aimedAt action.Kind with
            | Some target -> refusal world story input target
            | None when physical action.Kind ->
                targets
                |> List.tryFind (fun (actor, _) -> actor |> Option.forall ((=) action.Actor))
                |> Option.map (fun (_, mention) -> $"there is no {mention.Phrase} here to attack")
            | None -> None

        match reason with
        | Some reason -> { action with Kind = Impossible reason }
        | None -> action)
