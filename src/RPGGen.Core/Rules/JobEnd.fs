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
                  Called = Regex.Replace(place.Done, @"^.*\bbrought\s+", "").Replace(asker, " ")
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
