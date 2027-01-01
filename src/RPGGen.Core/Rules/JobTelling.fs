/// A job that asks the party to come and tell somebody ends when they are told (docs/design/told-jobs.md): finding out is a step.
module RPGGen.Core.JobTelling

open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

/// Whom a goal has the party tell: "the clerk" in "tell the clerk that Wend may go".
let private toTell =
    Regex(
        @"\b(?:tell|inform|report\s+(?:back\s+)?to)\s+(.+?)(?=\s+(?:that|what|where|who|which|how|why|if|whether|all)\b|[,.;]|$)",
        options
    )

type private Errand =
    {
        Quest: QuestId
        Asker: Character
        /// The party has found out what it was sent for, and the journal says so.
        IsFoundOut: bool
    }

let private note (asker: string) = $"{asker} has still to be told."

/// The open jobs whose asker is to be told, and is alive to hear it.
let private errands (world: World) : Errand list =
    world.Hooks
    |> List.filter (World.isOpenJob world)
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken, hook.Place with
        | ContactPerson who, Some(quest, _), Some _ ->
            World.tryCharacter who world
            |> Option.filter (fun asker ->
                asker.Life <> Dead
                && toTell.Matches hook.Goal
                   |> Seq.exists (fun told -> Cues.namesSomeone asker.Name (Id.character who) told.Groups[1].Value))
            |> Option.map (fun asker ->
                { Quest = quest
                  Asker = asker
                  IsFoundOut =
                    World.tryQuest quest world
                    |> Option.exists (fun quest -> List.contains (note asker.Name) quest.Notes) })
        | _ -> None)

/// Words that tell somebody something.
let private telling =
    Regex(
        @"\b(?:tell(?:s|ing)?|told|report(?:s|ing)?|explain(?:s|ing)?|inform(?:s|ing)?|describ(?:e|es|ing)|(?:share|bring|give)s?\s+(?:\w+\s+){0,4}(?:news|answer|names?)|let(?:s|ting)?\s+\w+\s+know)\b",
        options
    )

/// Words that keep it back, put it off or make it hang on something: then the answer says what comes of it.
let private withholding =
    Regex(
        @"\?|n['’]t\s+(?:tell|say|let|report|explain)|\b(?:not|never|without)\s+(?:tell|say|let|report|explain)\w*|\b(?:if|unless|until|once|first|after|before|later|tomorrow|will|would|could|might|refus\w*|withh\w*|promis\w*|offers?|lie[sd]?|lying|pretend\w*|keep\w*\s+(?:it|that|this)\s+(?:secret|quiet|back)|says?\s+nothing|tells?\s+\w+\s+nothing)\b",
        options
    )

/// Do the player's words tell this person? By name, or they are in the scene (`scene`: what the last page and this one tell) and nobody
/// else who is there is named.
let private tells (world: World) (scene: string) (errand: Errand) (input: string) =
    let asker = errand.Asker

    let isNamed (text: string) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) text

    let isToOther () =
        World.present world
        |> List.exists (fun person ->
            person.Id <> asker.Id && not (List.contains person.Id world.Party) && isNamed input person)

    telling.IsMatch input
    && not (withholding.IsMatch input)
    && (isNamed input asker || isNamed scene asker && not (isToOther ()))

let private isMet (world: World) (input: string) (told: string) (ops: Op list) (errand: Errand) =
    let asker = errand.Asker

    JobEnd.isMet world ops asker.Id
    || ops
       |> List.exists (function
           | MoveCharacter(who, Place place) ->
               who = asker.Id && (place = "here" || place = Id.location world.PartyLocation)
           | _ -> false)
    // The log may have the party elsewhere than the page.
    || Cues.namesSomeone asker.Name (Id.character asker.Id) input
       && tells world told errand input
       && Cues.namesSomeone asker.Name (Id.character asker.Id) told

let private ends quest op =
    match op with
    | CompleteQuest(ended, _) -> ended = quest
    | _ -> false

/// The answer with the end of each such job whose asker is told on this page, and those jobs, which need no question: what they
/// were to find out is found. `held`: somebody stops these. `scene`: what the last page tells. `told`: the answer's own words.
let finish
    (world: World)
    (held: Set<QuestId>)
    (scene: string)
    (input: string)
    (told: string)
    (ops: Op list)
    : Op list * Set<QuestId> =
    let finished =
        errands world
        |> List.filter (fun errand ->
            errand.IsFoundOut
            && not (held.Contains errand.Quest)
            && not (
                ops
                |> List.exists (function
                    | FailQuest(failed, _) -> failed = errand.Quest
                    | _ -> false)
            )
            && isMet world input told ops errand
            && (ops |> List.exists (ends errand.Quest) || tells world $"{scene} {told}" errand input))

    // Once it is found out, no question is asked again while they are away: it waits for them.
    let isWaiting op =
        errands world
        |> List.exists (fun errand ->
            errand.IsFoundOut
            && not (held.Contains errand.Quest)
            && ends errand.Quest op
            && not (isMet world input told ops errand))

    let added =
        finished
        |> List.filter (fun errand -> not (ops |> List.exists (ends errand.Quest)))
        |> List.map (fun errand -> CompleteQuest(errand.Quest, $"{errand.Asker.Name} has been told."))

    (ops |> List.filter (isWaiting >> not)) @ added, finished |> List.map _.Quest |> Set.ofList

/// An answer that ends such a job with its asker away takes the step alone. `refused`: the jobs that are not done anyway.
let waiting (world: World) (refused: Set<QuestId>) (input: string) (told: string) (ops: Op list) : Op list =
    let away =
        errands world
        |> List.filter (fun errand -> not (refused.Contains errand.Quest || isMet world input told ops errand))

    ops
    |> List.map (fun op ->
        match away |> List.tryFind (fun errand -> ends errand.Quest op) with
        | None -> op
        | Some errand -> UpdateQuest(errand.Quest, note errand.Asker.Name))

/// What the page says of the jobs that end on it with their asker not there, and of a step that is taken.
let told (before: World) (events: Event list) (after: World) : string list =
    let isHere who = World.present after |> List.exists (fun person -> person.Id = who)

    [ for event in events do
          match event with
          | QuestEnded(quest, Completed _) ->
              for hook in before.Hooks do
                  match hook.Holder, hook.Taken, hook.Place with
                  | ContactPerson who, Some(taken, _), Some place when
                      taken = quest && World.isOpenJob before hook && not (isHere who)
                      ->
                      match World.tryCharacter who after with
                      | Some asker when asker.Life <> Dead -> $"The job for {asker.Name} is done: {place.Done}."
                      | _ -> ()
                  | _ -> ()
          | QuestNoted(quest, text) ->
              for errand in errands before do
                  if errand.Quest = quest && not errand.IsFoundOut && text = note errand.Asker.Name then
                      text
          | _ -> () ]
