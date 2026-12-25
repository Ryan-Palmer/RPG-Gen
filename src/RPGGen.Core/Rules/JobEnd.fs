/// Where a job ends whose thing the party is to bring to the one who asked (#334, docs/design/jobs-in-play.md section 4k): code
/// knows who has the thing and who is there, so no question is needed.
module RPGGen.Core.JobEnd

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
