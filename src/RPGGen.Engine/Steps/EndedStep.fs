/// The question behind a page: which facts and lore are no longer true (#394, docs/design/facts-that-end.md)? The model
/// picks from a numbered list; each pick is asked about alone, in both orders. Any failure keeps the line.
module RPGGen.Engine.EndedStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The step's calls: the picks from a list of `count` lines, and one line's odds in an option order.
type Calls =
    { Pick: int -> string -> CancellationToken -> Task<Result<int list, string>>
      Odds: string -> string -> CancellationToken -> Task<Map<string, float> option> }

/// The calls against the model. The record may hold the DM's secrets, so the question is a spoiler on the DM screen.
let calls (engine: Engine) : Calls =
    { Pick =
        fun count prompt ct ->
            task {
                use span = Telemetry.spoilerSpan "endedpick"

                let! result, _, _ =
                    Llm.runJson<Schema.EndedReply> engine.EndPicker "ended" (Schema.endedReply count) prompt ct

                return result |> Result.map (_.Ended >> List.map int) |> Result.mapError firstLine
            }
      Odds =
        fun rule question ct ->
            task {
                let! odds, _ = askSecretOdds engine "endedcheck" rule question [ Ended.still; Ended.ended ] ct
                return odds
            } }

/// One line picked, its odds in each order asked, and whether it comes off.
type Judged =
    { Line: Ended.Line
      Odds: Map<string, float> option list
      Ended: bool }

/// The picks after the last of `pages`, judged. A second order is asked only when the first says ENDED. Error: no pick could
/// be read, so nothing comes off.
let judge (calls: Calls) (pages: Page list) (ct: CancellationToken) : Task<Result<Judged list, string>> =
    task {
        match List.tryLast pages with
        | None -> return Ok []
        | Some last ->
            match Ended.asked (Evolve.ofPages pages) last with
            | [] -> return Ok []
            | lines ->
                try
                    let! picked = (calls.Pick lines.Length (QuestionPrompts.endedPick lines last) ct).WaitAsync ct

                    match picked with
                    | Error problem -> return Error problem
                    | Ok numbers ->
                        let! judged =
                            numbers
                            |> List.distinct
                            |> List.choose (fun number -> List.tryItem (number - 1) lines)
                            |> List.truncate Ended.maxPicks
                            |> inOrder (fun line ->
                                task {
                                    let ask order =
                                        task {
                                            try
                                                let question = QuestionPrompts.endedQuestion line last order
                                                return! (calls.Odds QuestionPrompts.endedRule question ct).WaitAsync ct
                                            with
                                            | :? OperationCanceledException when ct.IsCancellationRequested ->
                                                return raise (OperationCanceledException ct)
                                            | _ -> return None
                                        }

                                    let! first = ask [ Ended.still; Ended.ended ]

                                    if Ended.isEnded [ first ] then
                                        let! second = ask [ Ended.ended; Ended.still ]
                                        let odds = [ first; second ]

                                        return
                                            { Line = line
                                              Odds = odds
                                              Ended = Ended.isEnded odds }
                                    else
                                        return
                                            { Line = line
                                              Odds = [ first ]
                                              Ended = false }
                                })

                        return Ok judged
                with
                | :? OperationCanceledException when ct.IsCancellationRequested ->
                    return raise (OperationCanceledException ct)
                | error -> return Error $"transport: {error.Message}"
    }

/// The events that take off what has ended.
let events (judged: Judged list) = judged |> List.filter _.Ended |> List.map (_.Line >> Ended.event)
