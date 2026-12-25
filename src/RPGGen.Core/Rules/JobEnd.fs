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

/// An answer that ends such a job with the asker away leaves it open: the journal says what is still to do. The end
/// that somebody stops (`held`) is refused as it is, and a dead asker stops none, or the job could never end.
let inFront (world: World) (held: Set<QuestId>) (ops: Op list) : Op list =
    let errands =
        errands world
        |> List.filter (fun errand ->
            not (held.Contains errand.Quest)
            && errand.Asker.Life <> Dead
            && not (isMet world ops errand.Asker.Id))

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
        /// Somebody stops the party from having it on this page.
        IsHeld: bool
    }

/// What was to be brought, in the job's own words.
let private called (asker: string) (place: JobPlace) =
    let brought = Regex.Replace(place.Done, @"^.*\bbrought\s+", "")
    if asker = "" then brought else brought.Replace(asker, " ")

/// The things of the open jobs that the party is at.
let private wanted (world: World) (held: Set<QuestId>) : Wanted list =
    let isInParty who = List.contains who world.Party

    world.Hooks
    |> List.filter (fun hook -> World.isOpenJob world hook && World.isAtJob world hook)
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
                  IsHeld = held.Contains quest }
        | _ -> None)

/// The nouns that a phrase is about: "jar" and "buttons" in "a big jar of horn buttons", "boots" in "the boots with his mark".
let private nouns (phrase: string) : Set<string> =
    let about = Regex.Split(phrase, @",|\b(?:with|in|on|for|that|from|by|and|round)\b")[0]
    Regex.Split(about, @"\bof\b") |> Seq.map Objects.headWords |> Set.unionMany

/// The names mean the same thing: one of its nouns, and no word that is not in what it is called.
let private isCalled (wanted: Wanted) (name: string) =
    let words = Objects.words name
    let known = Objects.words $"{wanted.Thing.Name} {wanted.Called}"

    Set.isSubset words known
    && not (
        Set.isEmpty (
            Set.intersect (Objects.headWords name + nouns name) (nouns wanted.Thing.Name + nouns wanted.Called)
        )
    )

/// What the answer makes at a job's place under the name of the job's own thing is that thing: given to a member it is handed
/// over, and else it is there already (334-stories-second made a second will, and the first stayed with its keeper).
/// `isAllowed`: the rules let it be handed over; where they do not, the answer stands as written.
let itself (world: World) (held: Set<QuestId>) (isAllowed: Op -> bool) (ops: Op list) : Op list =
    let wanted = wanted world held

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
                    |> List.tryFind (fun wanted -> isCalled wanted made.Name)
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

let private giving =
    Regex(
        @"\b(?:show(?:s|ing)?|g[ia]v(?:e|es|ing)|hand(?:s|ed|ing)?|present(?:s|ing)?|deliver(?:s|ing)?|return(?:s|ing)?|br(?:ing|ings|inging|ought)|offer(?:s|ing)?|pass(?:es|ing)?|produc(?:e|es|ing)|put(?:s|ting)?|set(?:s|ting)?|lay(?:s|ing)?|plac(?:e|es|ing)|hold(?:s|ing)?\s+(?:out|up)|(?:tak|pull)(?:e|es|s|ing)?\s+out)\b",
        options
    )

/// Words that may mean the opposite: then the answer says what comes of it, as on any other page.
let private withholding =
    Regex(
        @"n['’]t\b|\b(?:not|never|without|instead|unless|until|only\s+if|hid(?:e|es|ing|den)?|keep(?:s|ing)?|refus\w*|withh\w*|pretend\w*|fake\w*|false|copy|forg(?:e|es|ed|ing|ery))\b",
        options
    )

/// Do the player's words give or show this thing to its asker?
let private isGiven (handover: Handover) (called: string) (input: string) =
    let said = Objects.words input
    let isNamed = Cues.namesSomeone handover.Asker.Name (Id.character handover.Asker.Id) input

    let isThing = not (Set.isEmpty (Set.intersect said (nouns handover.Thing.Name + nouns called)))

    giving.IsMatch input
    && not (withholding.IsMatch input)
    && (isThing || isNamed && Regex.IsMatch(input, @"\b(?:it|them)\b", options))

let private calledIn (world: World) (quest: QuestId) =
    errands world
    |> List.tryFind (fun errand -> errand.Quest = quest)
    |> Option.map (fun errand -> called errand.Asker.Name errand.Place)
    |> Option.defaultValue ""

/// The jobs whose thing the party has and gives or shows, by the player's words: done as soon as the asker is with them.
let handing (world: World) (input: string) : Handover list =
    bringing world
    |> List.filter (fun (handover, keeper) ->
        keeper |> Option.exists (isMember world) && isGiven handover (calledIn world handover.Quest) input)
    |> List.map fst

/// The answer with the end of each job whose asker has the thing, or is here while the party has it and gives or shows it, or
/// while the answer ends the job; and those jobs, which need no question. `held`: somebody stops these.
let finish (world: World) (held: Set<QuestId>) (input: string) (ops: Op list) : Op list * Set<QuestId> =
    let given = handing world input |> List.map _.Quest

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
                && (ends handover.Quest || List.contains handover.Quest given)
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
