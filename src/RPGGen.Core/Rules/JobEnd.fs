/// Where a job ends whose thing the party is to bring to the one who asked (#334, docs/design/jobs-in-play.md section 4k): code
/// knows who has the thing and who is there, so no question is needed.
module RPGGen.Core.JobEnd

open System.Text.RegularExpressions

/// An open job to bring something to its asker.
type private Errand =
    { Quest: QuestId
      Asker: Character
      Place: JobPlace }

let private errands (world: World) : Errand list =
    world.Hooks
    |> List.filter (World.isOpenJob world)
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken, hook.Place with
        | ContactPerson who, Some(quest, _), Some place when place.Fetch.IsSome ->
            World.tryCharacter who world
            |> Option.map (fun asker ->
                { Quest = quest
                  Asker = asker
                  Place = place })
        | _ -> None)

/// In front of the party, or where the answer takes them.
let isMet (world: World) (ops: Op list) (who: CharacterId) =
    World.present world |> List.exists (fun other -> other.Id = who)
    || World.tryCharacter who world
       |> Option.exists (fun person -> ops |> List.contains (MoveParty person.Location))

/// An answer that ends such a job with the asker away, or that only takes the party back to them with the thing, leaves it open:
/// the journal says what is still to do. The end that somebody stops (`held`) is refused as it is, and a dead asker stops
/// none, or the job could never end. `proven`: from `finish`.
let inFront (world: World) (held: Set<QuestId>) (proven: Set<QuestId>) (ops: Op list) : Op list =
    let isCarried (errand: Errand) =
        errand.Place.Fetch = Some JustBring
        && errand.Place.Thing
           |> Option.bind world.Items.TryFind
           |> Option.bind (World.keeperOf world)
           |> Option.exists (fun who -> List.contains who world.Party)

    let errands =
        errands world
        |> List.filter (fun errand ->
            not (held.Contains errand.Quest || proven.Contains errand.Quest)
            && errand.Asker.Life <> Dead
            && not (isMet world [] errand.Asker.Id)
            && (isCarried errand || not (isMet world ops errand.Asker.Id)))

    let isKnown quest note = World.tryQuest quest world |> Option.exists (fun quest -> List.contains note quest.Notes)

    ops
    |> List.choose (fun op ->
        match op with
        | CompleteQuest(quest, _) ->
            match errands |> List.tryFind (fun errand -> errand.Quest = quest) with
            | None -> Some op
            | Some errand ->
                let note = $"It still has to be brought to {errand.Asker.Name}."
                if isKnown quest note then None else Some(UpdateQuest(quest, note))
        | _ -> Some op)

/// The thing of an open job that the party has not got yet.
type private Wanted =
    {
        Thing: Item
        /// As the job's own words call it: "the other half of the will" for "the lower half of a will".
        Called: string
        Asker: string
        /// Somebody stops the party from having it on this page.
        IsHeld: bool
    }

/// What was to be brought, in the job's own words.
let private called (asker: string) (place: JobPlace) =
    let brought = Regex.Replace(place.Done, @"^.*\bbrought\s+", "")
    if asker = "" then brought else brought.Replace(asker, " ")

/// The things of the open jobs that the party is at, or that the answer takes them to.
let private wanted (world: World) (held: Set<QuestId>) (ops: Op list) : Wanted list =
    let isInParty who = List.contains who world.Party

    world.Hooks
    |> List.filter (fun hook ->
        World.isOpenJob world hook
        && (World.isAtJob world hook
            || hook.Place |> Option.exists (fun place -> List.contains (MoveParty place.At) ops)))
    |> List.choose (fun hook ->
        match hook.Taken, hook.Place, hook.Place |> Option.bind _.Thing |> Option.bind world.Items.TryFind with
        | Some(quest, _), Some place, Some thing when
            not (thing.Tags.Contains "destroyed") && not (World.keeperOf world thing |> Option.exists isInParty)
            ->
            let asker =
                match hook.Holder with
                | ContactPerson who -> World.tryCharacter who world |> Option.map _.Name
                | ContactPlace _ -> None
                |> Option.defaultValue ""

            Some
                { Thing = thing
                  Called = called asker place
                  Asker = asker
                  IsHeld = held.Contains quest }
        | _ -> None)

/// The nouns that a phrase is about: "jar" and "buttons" in "a big jar of horn buttons", "boots" in "the boots with his mark".
let private nouns (phrase: string) : Set<string> =
    let about = Regex.Split(phrase, @",|\b(?:with|in|on|for|that|from|by|and|round)\b")[0]
    Regex.Split(about, @"\bof\b") |> Seq.map Objects.headWords |> Set.unionMany

/// This is the same thing: it has one of its nouns, and no word that is not in what it is called, unless it is said to be the
/// asker's ("Marked Boots", with Nolmola's mark on them: 334-stories-third).
let private isSame (wanted: Wanted) (made: NewItem) =
    let name = made.Name
    let known = Objects.words $"{wanted.Thing.Name} {wanted.Called}"

    let isKnown (word: string) = known.Contains word || word.EndsWith "ed" && known.Contains word[.. word.Length - 3]

    let isTheirs =
        wanted.Asker <> "" && Cues.namesSomeone wanted.Asker wanted.Asker $"{name} {made.Description}"

    (isTheirs || Objects.words name |> Set.forall isKnown)
    && not (
        Set.isEmpty (
            Set.intersect (Objects.headWords name + nouns name) (nouns wanted.Thing.Name + nouns wanted.Called)
        )
    )

/// Words that say a thing is no true one, or not the one that was asked for.
let private isFalse =
    Regex(
        @"\b(?:fake[ds]?|false|forged|forger(?:y|ies)|counterfeit|cop(?:y|ies|ied)|replicas?|imitations?|dyed|duplicates?|another|broken|empty)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// By its name and description this is plainly the job's own thing (docs/design/same-goal.md): no word that the job does not use for
/// it, and every word of the thing's name or of what the job calls it. Stricter than `isSame`, for nothing else speaks for it.
let private isPlainly (asker: string) (place: JobPlace) (thing: Item) (name: string) (description: string) =
    let called = called asker place
    let core = Regex.Split(called, @",|\b(?:with|in|on|for|that|from|by|and|round)\b")[0]
    let said, own, asked = Objects.words name, Objects.words thing.Name, Objects.words core

    let isWhole (words: Set<string>) = not words.IsEmpty && Set.isSubset words said

    Set.isSubset said (own + Objects.words called)
    && (isWhole own || isWhole asked)
    && (isFalse.IsMatch thing.Name || not (isFalse.IsMatch $"{name} {description}"))

/// Each job of a place that still waits for its thing, taken or only offered, where neither the party nor the asker has it.
let private waiting (world: World) : (Hook * JobPlace * Item * string) list =
    world.Hooks
    |> List.choose (fun hook ->
        match hook.Place, hook.Place |> Option.bind _.Thing |> Option.bind world.Items.TryFind with
        | Some place, Some thing when
            (hook.Taken.IsNone || World.isOpenJob world hook) && not (thing.Tags.Contains "destroyed")
            ->
            let asker =
                match hook.Holder with
                | ContactPerson who -> Some who
                | ContactPlace _ -> None

            match World.keeperOf world thing with
            | Some keeper when List.contains keeper world.Party || Some keeper = asker -> None
            | _ ->
                let name = asker |> Option.bind (fun who -> World.tryCharacter who world) |> Option.map _.Name

                Some(hook, place, thing, Option.defaultValue "" name)
        | _ -> None)

/// The storyteller's own copy of a job's thing, laid at the job's place while the thing is still there, is not made: from the page
/// that tells of the job on, wherever the party is.
let unmade (world: World) (ops: Op list) : Op list =
    let isThere (place: JobPlace) (thing: Item) =
        Denials.restsAt world Set.empty (Id.item thing.Id) = Some place.At
        || World.keeperOf world thing
           |> Option.bind (fun who -> World.tryCharacter who world)
           |> Option.exists (fun keeper -> keeper.Location = place.At)

    let isMoved (made: NewItem) =
        ops
        |> List.exists (function
            | TransferItem(item, _) -> item = ItemId(Slug.ofName made.Name)
            | _ -> false)

    let waiting = waiting world

    ops
    |> List.filter (function
        | CreateItem made when not (isMoved made) ->
            waiting
            |> List.exists (fun (_, place, thing, asker) ->
                let (Destination target) = made.Destination

                (target = Id.location place.At
                 || world.PartyLocation = place.At && Denials.atTheirFeet world made.Destination)
                && isThere place thing
                && isPlainly asker place thing made.Name made.Description)
            |> not
        | _ -> true)

/// The world for the rules of the jobs: where the party has a copy of a job's thing that the storyteller made, or has brought it to
/// the asker, that copy is the job's thing. Only one that was made at the job's place and that a hero took from there.
let withCopies (pages: Page list) (world: World) : World =
    let isMember who = List.contains who world.Party

    let copyOf (hook: Hook, place: JobPlace, thing: Item, asker: string) =
        let isAskers who = hook.Holder = ContactPerson who

        world.Items.Values
        |> Seq.filter (fun item ->
            item.Id <> thing.Id
            && not (item.Tags.Contains "destroyed")
            && World.keeperOf world item |> Option.exists (fun who -> isMember who || isAskers who)
            && isPlainly asker place thing item.Name item.Description)
        |> Seq.tryFind (fun item ->
            let events = pages |> List.collect Evolve.pageEvents

            let isMadeThere =
                events
                |> List.exists (function
                    | ItemCreated made -> made.Id = item.Id && made.Holder = InLocation place.At
                    | _ -> false)

            let isTaken =
                events
                |> List.exists (function
                    | ItemTransferred(moved, HeldBy who) -> moved = item.Id && isMember who
                    | _ -> false)

            isMadeThere && isTaken)
        |> Option.map (fun copy -> hook.Key, copy.Id)

    match waiting world |> List.choose copyOf |> Map.ofList with
    | copies when copies.IsEmpty -> world
    | copies ->
        { world with
            Hooks =
                world.Hooks
                |> List.map (fun hook ->
                    match copies.TryFind hook.Key with
                    | Some copy ->
                        { hook with
                            Place = hook.Place |> Option.map (fun place -> { place with Thing = Some copy }) }
                    | None -> hook) }

/// What the answer makes at a job's place under the name of the job's own thing is that thing: given to a member it is handed
/// over, and else it is there already (334-stories-second made a second will, and the first stayed with its keeper).
/// `isAllowed`: the rules let it be handed over; where they do not, the answer stands as written.
let itself (world: World) (held: Set<QuestId>) (isAllowed: Op -> bool) (ops: Op list) : Op list =
    let wanted = wanted world held ops

    if wanted.IsEmpty then
        ops
    else
        let isMember target =
            Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

        /// The made thing's id in this answer, and what its making becomes.
        let copies =
            ops
            |> List.choose (function
                | CreateItem made ->
                    wanted
                    |> List.tryFind (fun wanted -> isSame wanted made)
                    |> Option.bind (fun wanted ->
                        let (Destination target) = made.Destination
                        let handedOver = TransferItem(wanted.Thing.Id, made.Destination)

                        if not (isMember target) then Some(None, wanted)
                        elif wanted.IsHeld || isAllowed handedOver then Some(Some handedOver, wanted)
                        else None)
                    |> Option.map (fun (becomes, wanted) -> made, becomes, wanted.Thing.Id)
                | _ -> None)

        ops
        |> List.choose (fun op ->
            match op with
            | CreateItem made ->
                match copies |> List.tryFind (fun (copy, _, _) -> copy = made) with
                | Some(_, becomes, _) -> becomes
                | None -> Some op
            | TransferItem(item, target) ->
                copies
                |> List.tryFind (fun (copy, _, _) -> ItemId(Slug.ofName copy.Name) = item)
                |> Option.map (fun (_, _, thing) -> TransferItem(thing, target))
                |> Option.orElse (Some op)
            | _ -> Some op)

/// A thing that the party brings to the one who asked for it, and that is all of the job.
type Handover =
    { Quest: QuestId
      Asker: Character
      Thing: Item }

let private isMember (world: World) who = List.contains who world.Party

/// The open jobs that are done once their asker has the thing, each with where the thing is.
let private bringing (world: World) : (Handover * CharacterId option) list =
    errands world
    |> List.choose (fun errand ->
        match errand.Place.Fetch, errand.Place.Thing |> Option.bind world.Items.TryFind with
        | Some JustBring, Some thing when errand.Asker.Life <> Dead && not (thing.Tags.Contains "destroyed") ->
            Some(
                { Quest = errand.Quest
                  Asker = errand.Asker
                  Thing = thing },
                World.keeperOf world thing
            )
        | _ -> None)

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private sentencesOf (text: string) = Regex.Split(text, @"(?<=[.!?;])\s+")

/// A take that is told as done: "to snatch it" is only meant.
let private taking =
    Regex(
        @"(?<!\bto\s)\b(?:snatch(?:es|ed|ing)|grab(?:s|bed|bing)|seiz(?:es|ed|ing)|clutch(?:es|ed|ing)|pocket(?:s|ed|ing)|grip(?:s|ped|ping)|tak(?:es|en|ing)|took|pull(?:s|ed|ing)\s+(?:out|up|free|loose|down)|pr(?:ies|ied|ying)|lift(?:s|ed|ing)|secur(?:es|ed|ing)|retriev(?:es|ed|ing)|recover(?:s|ed|ing)|holds|held|holding|swip(?:es|ed|ing)|scoop(?:s|ed|ing)|receiv(?:es|ed|ing)|accept(?:s|ed|ing)|collect(?:s|ed|ing)|pluck(?:s|ed|ing)|pick(?:s|ed|ing)\s+up|carr(?:ies|ied|ying)|clos(?:e|es|ed|ing)\s+(?:around|on|over))\b",
        options
    )

/// Words with which a take is not told as done.
let private doubtful =
    Regex(
        @"n['’]t\b|\b(?:not|never|without|cannot|fail\w*|attempt\w*|tr(?:y|ies|ied|ying)|nearly|almost|unable|slips?|slipped|refus\w*|wants?|hop(?:e|es|ing)|asks?|demand\w*|offers?|would|could|might|if|unless|until|before)\b",
        options
    )

let private pronoun = Regex(@"^\W*(?:with\s+)?(?:he|she|they|his|her|their)\b", options)

/// Where the words for what is taken end: "holds the lantern up to the stamp" takes no stamp.
let private notTaken =
    @"[,:;“”""]|\b(?:to|at|towards?|near|from|by|beside|behind|over|above|under|against|with|in|on|for|while|as|and|before)\b"

/// Who has the thing after a page that tells of it: whoever takes or holds it in one of its sentences, by name or as the one
/// person named in the sentence before.
let private taker (people: Character list) (nouns: Set<string>) (text: string) : CharacterId option =

    let namedIn (part: string) =
        people |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) part)

    /// Whoever the words speak of last.
    let lastNamed (part: string) =
        let at (person: Character) =
            Cues.namingWords person.Name
            |> List.map (fun word -> part.LastIndexOf(word, System.StringComparison.OrdinalIgnoreCase))
            |> List.append [ -1 ]
            |> List.max

        match namedIn part with
        | [] -> None
        | named -> Some(List.maxBy at named)

    let sentences = sentencesOf text |> Array.toList

    List.zip ("" :: List.truncate (sentences.Length - 1) sentences) sentences
    |> List.tryPick (fun (before, sentence) ->
        if doubtful.IsMatch sentence then
            None
        else
            taking.Matches sentence
            |> Seq.tryPick (fun found ->
                let rest = sentence[found.Index + found.Length ..]
                let clause = Regex.Split(rest, notTaken, options)[0]

                if Set.isEmpty (Set.intersect (Objects.words clause) nouns) then
                    None
                else
                    match lastNamed sentence[.. found.Index - 1], namedIn before with
                    | Some person, _ -> Some person
                    | None, [ person ] when pronoun.IsMatch sentence -> Some person
                    | _ -> None))
    |> Option.map _.Id

/// Words that hand something over or let it be seen.
let private giving =
    Regex(
        @"\b(?:show(?:s|ing)?|g[ia]v(?:e|es|ing)|hand(?:s|ed|ing)?|present(?:s|ing)?|deliver(?:s|ing)?|return(?:s|ing)?|br(?:ing|ings|inging|ought)|offer(?:s|ing)?|here(?:['’]?s|\s+(?:is|are|it\s+is|they\s+are|you\s+(?:are|go))))\b",
        options
    )

/// Words that do so only when the asker is named beside them.
let private layingDown =
    Regex(
        @"\b(?:pass(?:es|ing)?|produc(?:e|es|ing)|put(?:s|ting)?|set(?:s|ting)?|lay(?:s|ing)?|plac(?:e|es|ing)|hold(?:s|ing)?\s+(?:out|up)|(?:tak|pull)(?:e|es|s|ing)?\s+out)\b",
        options
    )

/// Words that may mean the opposite: then the answer says what comes of it, as on any other page.
let private withholding =
    Regex(
        @"n['’]t\b|\b(?:not|never|instead|unless|until|only\s+if|hid(?:e|es|ing|den)?|keep(?:s|ing)?|pocket\w*|(?:into|in|inside)\s+(?:his|her|their|my|our|the|a)\s+(?:pack|bag|satchel|sleeve)|(?:put|tuck|stow|pack)\w*\s+(?:\w+\s+){0,5}away|sell\w*|refus\w*|withh\w*|pretend\w*|fake\w*|false|copy|forg(?:e|es|ed|ing|ery))\b",
        options
    )

/// A sentence that gives only on a condition.
let private bargaining = Regex(@"\b(?:if|once|first|when|after)\b", options)

/// Do these words give or show this thing to its asker? Without the asker's name they must be in the scene (`scene`: what the
/// last page tells) and nobody else may be the one who gets it: a town is one place, and one hero may hand the thing to another.
let private isGiven (world: World) (scene: string) (handover: Handover) (called: string) (text: string) =
    let isNamed (part: string) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) part

    let isAsker = isNamed text handover.Asker

    let others =
        world.Characters.Values |> Seq.filter (fun person -> person.Id <> handover.Asker.Id) |> List.ofSeq

    let gives (sentence: string) =
        let said = Objects.words sentence

        let isThing = not (Set.isEmpty (Set.intersect said (nouns handover.Thing.Name + nouns called)))

        let given = giving.Match sentence

        let isToOther () =
            others
            |> List.exists (fun person ->
                if isMember world person.Id then isNamed sentence[given.Index ..] person else isNamed text person)

        let isWritten =
            if isAsker then
                given.Success || layingDown.IsMatch sentence
            else
                given.Success && isThing && isNamed scene handover.Asker && not (isToOther ())

        isWritten
        && not (bargaining.IsMatch sentence)
        && (isThing || Regex.IsMatch(sentence, @"\b(?:it|them)\b", options))

    not (withholding.IsMatch text) && sentencesOf text |> Array.exists gives

let private calledIn (world: World) (quest: QuestId) =
    errands world
    |> List.tryFind (fun errand -> errand.Quest = quest)
    |> Option.map (fun errand -> called errand.Asker.Name errand.Place)
    |> Option.defaultValue ""

/// The jobs whose thing the party has and gives or shows, by the player's words: done as soon as the asker is with them.
let handing (world: World) (scene: string) (input: string) : Handover list =
    bringing world
    |> List.filter (fun (handover, keeper) ->
        keeper |> Option.exists (isMember world)
        && isGiven world scene handover (calledIn world handover.Quest) input)
    |> List.map fst

/// The answer with the end of each job whose asker has the thing, or is here while the party has it and gives or shows it, by
/// the player's words (`input`) or, where the answer ends the job, by its own (`told`); and those jobs, which need no question.
/// `scene`: what the last page tells. `held`: somebody stops these.
let finish
    (world: World)
    (held: Set<QuestId>)
    (scene: string)
    (input: string)
    (told: string)
    (ops: Op list)
    : Op list * Set<QuestId> =
    // Whoever the answer brings in is in the scene too: the page may take the party back and hand the thing over at once.
    let given = handing world $"{scene} {told}" input |> List.map _.Quest

    let isToldGiven (handover: Handover) =
        let called = calledIn world handover.Quest

        taker (handover.Asker :: World.present world) (nouns handover.Thing.Name + nouns called) told =
            Some handover.Asker.Id
        || sentencesOf told |> Array.exists (isGiven world told handover called)

    /// Who has the thing after the answer.
    let endsWith (thing: Item) keeper =
        ops
        |> List.fold
            (fun keeper op ->
                match op with
                | TransferItem(item, Destination target) when item = thing.Id ->
                    Denials.holderOf world Set.empty target
                | _ -> keeper)
            keeper

    let ends quest =
        ops
        |> List.exists (function
            | CompleteQuest(ended, _) -> ended = quest
            | _ -> false)

    let fails quest =
        ops
        |> List.exists (function
            | FailQuest(failed, _) -> failed = quest
            | _ -> false)

    let finished =
        bringing world
        |> List.filter (fun (handover, _) ->
            not (held.Contains handover.Quest)
            && not (fails handover.Quest)
            && isMet world ops handover.Asker.Id)
        |> List.choose (fun (handover, keeper) ->
            let keeper = endsWith handover.Thing keeper

            if keeper = Some handover.Asker.Id then
                Some(handover, true)
            elif
                keeper |> Option.exists (isMember world)
                && (List.contains handover.Quest given || ends handover.Quest && isToldGiven handover)
            then
                Some(handover, false)
            else
                None)

    let added =
        finished
        |> List.collect (fun (handover, hasIt) ->
            [ if not hasIt then
                  TransferItem(handover.Thing.Id, Destination(Id.character handover.Asker.Id))
              if not (ends handover.Quest) then
                  CompleteQuest(handover.Quest, $"{handover.Asker.Name} has {handover.Thing.Name}.") ])

    ops @ added, finished |> List.map (fst >> _.Quest) |> Set.ofList

/// Words that promise, or that speak of a part: "promises her the slice".
let private partOf =
    Regex(
        @"\b(?:promises?|promising|slices?|slivers?|wedges?|pieces?|chunks?|morsels?|crumbs?|bites?|tastes?|half|halves|quarters?|thirds?|(?<!\bfor\s+\w+\s+)parts?|portions?)\b",
        options
    )

/// A part of an open job's thing, or a promise, does not move the whole (docs/design/one-job-thing.md): what the answer gives of it to somebody
/// who is no hero and did not ask for it stays where it is. `input`: the player's words. Where a clause of them names the thing itself, the answer stands.
let partly (world: World) (input: string) (ops: Op list) : Op list =
    let things =
        world.Hooks
        |> List.filter (World.isOpenJob world)
        |> List.choose (fun hook ->
            hook.Place
            |> Option.bind (fun place ->
                place.Thing
                |> Option.bind world.Items.TryFind
                |> Option.map (fun thing -> thing, nouns thing.Name + nouns (called "" place), hook.Holder)))

    /// "Passes Pell the stamp, and promises to come back", and not "promises Pell the stamp".
    let isWhole (nouns: Set<string>) =
        Regex.Split(input, @"[.!?;,]|\b(?:and|but)\b")
        |> Array.exists (fun clause ->
            not (partOf.IsMatch clause) && not (Set.isEmpty (Set.intersect (Objects.words clause) nouns)))

    if not (partOf.IsMatch input) then
        ops
    else
        ops
        |> List.filter (function
            | TransferItem(item, Destination target) ->
                match
                    things |> List.tryFind (fun (thing, _, _) -> thing.Id = item),
                    Denials.holderOf world Set.empty target
                with
                | Some(thing, nouns, asker), Some who ->
                    isMember world who
                    || asker = ContactPerson who
                    // "A piece of chalk" is the thing itself.
                    || partOf.IsMatch thing.Name
                    || isWhole nouns
                | _ -> true
            | _ -> true)

/// Somebody stops the hero on the page, whatever the roll.
let private stopping =
    Regex(
        @"n['’]t\b|\b(?:cannot|can\s+not|intercept\w*|stop(?:s|ped)?|block(?:s|ed)?|step(?:s|ped)?\s+(?:in|forward|between)|refus\w*|catch(?:es)?|caught|fail\w*)\b",
        options
    )

/// There is one of a job's thing (docs/design/one-job-thing.md). No op moved it, but a member has it now: the page says so (334-stories-second ran
/// off with a stamp that its keeper still had), or the player's words take it (`input`), that hero's roll for it is won, the answer
/// hands over or makes something in its place, and the page tells of nobody who stops them. It is handed to them. What the answer makes under its main word is not made, and another thing that it hands them, far away and
/// named by nobody, was meant for this one: the storyteller had no id for it. Not where somebody stops it, nor for a member whose try failed, nor where the rules refuse it.
let recorded
    (world: World)
    (held: Set<QuestId>)
    (isAllowed: Op -> bool)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    (input: string)
    (text: string)
    (ops: Op list)
    : Op list =
    let hasFailed who =
        rolls
        |> List.exists (function
            | Checked(roller, SkillCheck(Perception | Investigation), _, _, false) when roller = who -> false
            | Checked(roller, _, _, _, false)
            | Contested(roller, _, _, _, false) -> roller = who
            | _ -> false)

    let isMoved (thing: Item) =
        ops
        |> List.exists (function
            | TransferItem(item, _)
            | DestroyItem(item, _) -> item = thing.Id
            | _ -> false)

    let hasWon (nouns: Set<string>) who =
        rolls
        |> List.exists (function
            | Checked(roller, _, _, _, true)
            | Contested(roller, _, _, _, true) -> roller = who
            | _ -> false)
        && actions
           |> List.exists (fun action ->
               action.Actor = who && not (Set.isEmpty (Set.intersect (Objects.words action.Intent) nouns)))

    let words = Objects.words $"{input} {text}"

    /// It is somewhere else, and neither the player nor the page speaks of it.
    let isMistaken (item: ItemId) =
        world.Items.TryFind item
        |> Option.exists (fun item ->
            let place =
                match World.keeperOf world item with
                | Some who -> World.tryCharacter who world |> Option.map _.Location
                | None -> Denials.restsAt world Set.empty (Id.item item.Id)

            place <> Some world.PartyLocation && Set.isEmpty (Set.intersect words (Objects.headWords item.Name)))

    let wanted =
        wanted world held [] |> List.filter (fun wanted -> not (wanted.IsHeld || isMoved wanted.Thing))

    /// The answer hands a member something far away that nobody speaks of: the storyteller had no id for this thing.
    let isStray op =
        match op with
        | TransferItem(item, Destination target) ->
            isMistaken item && Denials.holderOf world Set.empty target |> Option.exists (isMember world)
        | _ -> false

    /// It makes the thing anew, and no wedge of it.
    let isAnew (nouns: Set<string>) op =
        match op with
        | CreateItem made ->
            not (partOf.IsMatch made.Name)
            && not (Set.isEmpty (Set.intersect (Objects.headWords made.Name) nouns))
        | _ -> false

    let taken =
        wanted
        |> List.choose (fun one ->
            let nouns = nouns one.Thing.Name + nouns one.Called
            let isAble who = isMember world who && not (hasFailed who)

            /// The player's line alone is not enough: the answer must move something too, and nobody on the page stops the hero.
            let isMeant who =
                isAble who
                && hasWon nouns who
                && ops |> List.exists (fun op -> isStray op || isAnew nouns op)
                && not (stopping.IsMatch text)

            taker (World.present world) nouns text
            |> Option.filter isAble
            |> Option.orElseWith (fun () -> taker (World.present world) nouns input |> Option.filter isMeant)
            |> Option.map (fun who -> TransferItem(one.Thing.Id, Destination(Id.character who)), nouns))
        |> List.filter (fst >> isAllowed)

    let isSameThing op = not taken.IsEmpty && (isStray op || taken |> List.exists (fun (_, nouns) -> isAnew nouns op))

    // First, for the answer may take the party away.
    List.map fst taken @ (ops |> List.filter (isSameThing >> not))

/// What becomes of the open jobs once the party knows that the one who asked is dead (it has been with the body: the dead are never
/// called back): a job to bring them something has failed, and any other goes on, with a line in the journal.
let bereft (pages: Page list) : Event list =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let world = List.last worlds

    let isWith (who: CharacterId) (world: World) =
        World.present world
        |> List.exists (fun person -> person.Id = who && not (person.Tags.Contains "hidden"))

    let isKnownDead (who: CharacterId) =
        worlds |> List.exists (fun world -> isWith who world && world.Characters[who].Life = Dead)

    world.Hooks
    |> List.filter (World.isOpenJob world)
    |> List.collect (fun hook ->
        match hook.Holder, hook.Taken, hook.Place with
        | ContactPerson who, Some(quest, _), Some place ->
            let asker = world.Characters[who].Name

            let note =
                if hook.Pay.IsUnpaid then
                    $"{asker} is dead."
                else
                    $"{asker} is dead, and nobody is left to pay for it."

            if isKnownDead who && place.Fetch.IsSome then
                [ QuestEnded(quest, Failed $"{asker} is dead: nobody is left to bring it to.") ]
            elif isKnownDead who && not (List.contains note world.Quests[quest].Notes) then
                [ QuestNoted(quest, note) ]
            else
                []
        | _ -> [])
