/// A reward that was paid is not paid again on a later page (#430, docs/design/paid-twice.md). The promise is closed then, but
/// new coin needs none behind it. Code finds the answer: somebody here has paid the party since it last moved, and the heroes
/// get coin or treasure again. A closed question on the player's words then says whether they only speak of that payment.
/// A job is not asked about: once it is over it pays nothing more (`JobClosed`).
module RPGGen.Core.PaidAgain

/// The rewards in coin that the people here have paid since the party last moved. `gold`: all of each.
let paid (world: World) : (Promise * Character * int) list =
    let jobs = JobClosed.settledWith world (World.present world) |> List.map _.Asker

    world.Promises
    |> List.choose (fun promise ->
        match world.PaidHere.TryFind promise.Id with
        | Some gold when gold > 0 && not promise.Open && not (List.contains promise.From jobs) ->
            World.present world
            |> List.tryFind (fun person ->
                person.Id = promise.From && not (List.contains person.Id world.Party) && Sheet.canAct person)
            |> Option.map (fun person -> promise, person, gold)
        | _ -> None)

/// The rewards that an answer may pay again: those of `paid`, when it brings the heroes coin or treasure.
let asked (world: World) (ops: Op list) =
    let gains = ops |> List.mapi (fun index op -> index, op, world) |> Rewards.gains
    if gains.IsEmpty then [] else paid world

/// OTHER leaves the answer as written, as NEW does. The words must be in Engine/AnswerWords.fs (#417).
let answers = [ "NEW"; "ENDED"; "OTHER" ]

/// A false ENDED takes an honest gain away, which costs more than a reward paid twice.
let isEnded (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 answers "ENDED" odds

/// What a payer says no with, for the repair.
let reason (name: string) (gold: int) =
    $"{name} has already paid the heroes this reward, {gold} gold, on an earlier page, and the player's words only speak of that payment: nobody gives them coin or treasure for it again. Leave this out, and write the Beat, the Reply and the Summary anew, so that {name} answers in words only and no coin changes hands"

/// The gains of an answer whose page only speaks of a payment that is done (`Denials.Finished`), by position, each with its
/// reason. `accepted`: as `Promises.duplicates` takes them.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) : (int * string) list =
    match denials.Finished with
    | Some why -> Rewards.gains accepted |> List.map (fun gain -> gain.At, why)
    | None -> []
