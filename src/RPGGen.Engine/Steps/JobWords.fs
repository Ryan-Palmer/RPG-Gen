/// What the player's words do about a job (#334, docs/design/jobs-in-play.md section 4p): do they turn it down, and does the
/// party go to its place or only say that it was there? Closed questions on the player's words alone, for a page may believe a
/// lie. Each holds only when it is clear in both orders.
module RPGGen.Engine.JobWords

open RPGGen.Core
open RPGGen.Engine.Shared

let private threshold = 0.8
let private words = [ "YES"; "NO" ]

let isRefusal (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "YES" odds

let isOnlyTold (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

let askRefusal (engine: Engine) asker goal scene input ct =
    askClosed
        engine
        "refusalcheck"
        WorkPrompts.refusalRule
        words
        isRefusal
        (WorkPrompts.refusalQuestion asker goal scene input)
        QuestionPrompts.yesNoOrders
        ct

let askGoing (engine: Engine) here place input ct =
    askClosed
        engine
        "goingcheck"
        WorkPrompts.goingRule
        words
        isOnlyTold
        (WorkPrompts.goingQuestion here place input)
        QuestionPrompts.yesNoOrders
        ct

/// A job that the player's words turn down.
type Refusing =
    { Quest: QuestId
      Asker: Character
      Goal: string }

/// The open jobs that the words turn down, and the calls. Asked only where the words can reach whoever asked: they are here, or are named.
let refusing (engine: Engine) (world: World) (scene: string) (input: string) ct =
    task {
        let here = World.present world |> List.map _.Id

        let! asked =
            world.Hooks
            |> List.filter (fun hook -> hook.Place.IsSome && World.isOpenJob world hook)
            |> List.choose (fun hook ->
                match hook.Holder, hook.Taken with
                | ContactPerson who, Some(quest, _) ->
                    World.tryCharacter who world
                    |> Option.filter (fun person ->
                        Sheet.canAct person
                        && (List.contains who here || Cues.namesSomeone person.Name (Id.character who) input))
                    |> Option.map (fun person ->
                        { Quest = quest
                          Asker = person
                          Goal = hook.Goal })
                | _ -> None)
            |> inOrder (fun job ->
                task {
                    let! answers = askRefusal engine job.Asker.Name job.Goal scene input ct
                    let isRefusal = answers |> List.map fst |> isRefusal

                    return
                        (if isRefusal then Some job else None),
                        (answers |> List.map snd)
                        @ [ marker "refusalasked" ]
                        @ markers "jobrefused" (if isRefusal then 1 else 0)
                })

        return asked |> List.choose fst, asked |> List.collect snd
    }

/// The answer with the end of each job turned down whose asker hears it on the page; it writes no other end for them.
let ended (world: World) (refusing: Refusing list) (ops: Op list) : Op list =
    refusing
    |> List.filter (fun job -> JobEnd.isMet world ops job.Asker.Id)
    |> List.fold
        (fun ops job ->
            let isEnd =
                function
                | CompleteQuest(quest, _)
                | FailQuest(quest, _) -> quest = job.Quest
                | _ -> false

            (ops |> List.filter (isEnd >> not))
            @ [ FailQuest(job.Quest, $"The party told {job.Asker.Name} that they will not do it.") ])
        ops

/// The place of an open job where the answer takes the party though the words only speak of it, and the calls. Asked only on
/// the first way there since the party took the job, and not when the map's button was pressed.
let onlyTold (engine: Engine) (world: World) (pages: Page list) (isPressed: bool) (input: string) (ops: Op list) ct =
    task {
        let isMemberTo place =
            function
            | MoveParty toward -> toward = place
            | MoveCharacter(who, Place toward) -> List.contains who world.Party && toward = Id.location place
            | _ -> false

        let place =
            world.Hooks
            |> List.tryPick (fun hook ->
                match hook.Place, hook.Taken with
                | Some place, Some(quest, _) when
                    not isPressed
                    && place.At <> world.PartyLocation
                    && ops |> List.exists (isMemberTo place.At)
                    && JobStory.since world pages quest |> Option.exists (_.HasGone >> not)
                    ->
                    Some place.At
                | _ -> None)

        match place with
        | None -> return None, []
        | Some place ->
            let! answers =
                askGoing engine (World.placeName world world.PartyLocation) (World.placeName world place) input ct

            let isTold = answers |> List.map fst |> isOnlyTold

            return
                (if isTold then Some place else None),
                (answers |> List.map snd) @ [ marker "goingasked" ] @ markers "goingtold" (if isTold then 1 else 0)
    }
