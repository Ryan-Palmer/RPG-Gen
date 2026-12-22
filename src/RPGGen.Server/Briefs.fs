/// The quest builder's routes (#222, docs/design/quest-builder.md): the page asks code's questions, sends each answer to be
/// read, and at the end the whole talk for its brief. Nothing is stored: the page holds the talk, and the brief comes back
/// with the new-story request.
module RPGGen.Server.Briefs

open System
open System.IO
open FsToolkit.ErrorHandling
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// One answer to read. `Gap`: the words answer this follow-up, not the topic's question.
type AnswerRequest =
    { Topic: Brief.Topic
      Words: string option
      Gap: Brief.Gap option }

type FollowUp = { Gap: Brief.Gap; Question: string }

/// At most one of the two; neither: the talk goes on.
type AnswerReply =
    {
        /// The nearest fantasy form of an answer that does not fit.
        Offer: string option
        FollowUp: FollowUp option
    }

let private body<'T> (what: string) (ctx: Microsoft.AspNetCore.Http.HttpContext) =
    task {
        use reader = new StreamReader(ctx.Request.Body)
        let! text = reader.ReadToEndAsync()

        return
            Json.deserialize<'T> text
            |> Result.mapError (fun error ->
                Failures.ofError $"{what} was unreadable" $"the request could not be read (unreadable JSON)\n{error}")
    }

/// The answer's words, or why they are refused.
let wordsOf (request: AnswerRequest) =
    match Brief.oneLine (request.Words |> Option.defaultValue "") with
    | _ when request.Gap |> Option.exists (fun gap -> not (List.contains gap (Brief.gaps request.Topic))) ->
        Error "that follow-up belongs to another question"
    | "" -> Error "say something, or leave it to the storyteller"
    | words when words.Length > Brief.maxWords -> Error $"the answer is longer than {Brief.maxWords} characters"
    | words -> Ok words

/// Run a call of the builder once any picture being drawn is done (as a turn would): 502 with a line for the reader when
/// it fails; a reader who leaves cancels it.
let private asking (pictures: Pictures.Engraver) (what: string) work : HttpHandler =
    fun next ctx ->
        task {
            try
                do! (Pictures.settled pictures).WaitAsync(ctx.RequestAborted)

                match! work ctx.RequestAborted with
                | Ok reply -> return! json reply next ctx
                | Error error -> return! problem 502 (Failures.ofError what error) next ctx
            with
            | :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested -> return Some ctx
            | error -> return! problem 502 (Failures.ofException what error) next ctx
        }

/// POST /api/creation/brief/answer.
let answer (backend: Backend.Backend) (pictures: Pictures.Engraver) : HttpHandler =
    fun next ctx ->
        task {
            let! request = body<AnswerRequest> "a quest builder answer" ctx

            match
                request |> Result.bind (fun request -> wordsOf request |> Result.map (fun words -> request, words))
            with
            | Error reason -> return! problem 400 reason next ctx
            | Ok(request, words) ->
                let work ct =
                    task {
                        let! reading = BriefStep.read backend.Builder request.Topic request.Gap words ct

                        return
                            reading
                            |> Result.map (fun reading ->
                                { Offer = reading.Offer
                                  FollowUp =
                                    reading.FollowUp
                                    |> Option.map (fun gap ->
                                        { Gap = gap
                                          Question = Brief.followUp gap }) })
                    }

                return! asking pictures "an answer could not be read" work next ctx
        }

/// POST /api/creation/brief: a `Brief.Talk`, answered with its `QuestBrief`.
let write (backend: Backend.Backend) (pictures: Pictures.Engraver) : HttpHandler =
    fun next ctx ->
        task {
            let! talk = body<Brief.Talk> "a quest builder talk" ctx

            match talk with
            | Error reason -> return! problem 400 reason next ctx
            | Ok talk ->
                match Brief.talkProblems talk with
                | [] -> return! asking pictures "no brief was written" (BriefStep.write backend.Builder talk) next ctx
                | problems -> return! problem 400 (String.concat "; " problems) next ctx
        }
