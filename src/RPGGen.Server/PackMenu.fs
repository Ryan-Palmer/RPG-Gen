/// The Party page's menu of a thing (#652): equip, put away, give, drop, by `Core.Handling`, with no page written.
module RPGGen.Server.PackMenu

open System
open FsToolkit.ErrorHandling
open Giraffe
open RPGGen.Core
open RPGGen.Core.Handling
open RPGGen.Engine
open RPGGen.Server.Replies

type Request =
    {
        /// "equip", "putaway", "give" or "drop".
        Act: string
        /// Whom it is given to.
        To: string option
        /// How many of a stack are given or dropped; all when left out.
        Count: int option
    }

let private wanted (request: Request) =
    match request.Act, request.To with
    | "equip", _ -> Ok Equip
    | "putaway", _ -> Ok PutAway
    | "drop", _ -> Ok Drop
    | "give", Some toward -> Ok(Give(CharacterId toward))
    | _ -> Error "say what to do with it"

/// POST /api/stories/{id}/things/{item}/handle. The pen is held, as for a deal at a counter, and the page's last steps are
/// waited for.
let handle (pictures: Pictures.Engraver) (stories: Store.StoriesRoot) (id: string, item: string) : HttpHandler =
    fun next ctx ->
        task {
            match! bodyOf<Request> ctx with
            | _ when not (Store.isStoryId id && Store.exists stories id) -> return! problem 404 "no such story" next ctx
            | None -> return! problem 400 "say what to do with it" next ctx
            | Some request ->
                try
                    do! (Pictures.pageSettled pictures).WaitAsync ctx.RequestAborted
                    let scribe = Scribe.forStory id

                    match! Scribe.claim scribe with
                    | Error refusal -> return! refused refusal next ctx
                    | Ok claim ->
                        try
                            let handled =
                                result {
                                    let! handling = wanted request
                                    let! story = opened stories id

                                    let! page =
                                        story.Pages |> List.tryLast |> Result.requireSome "There is no page yet."

                                    do! StoryArc.closed story.World |> Result.requireFalse "This story is over."
                                    let! entry = Handling.handle story.World (ItemId item) request.Count handling
                                    do! Store.appendCounter stories id page.Number entry
                                }

                            match handled with
                            | Ok() -> return! json {| Done = true |} next ctx
                            | Error reason -> return! problem 409 reason next ctx
                        finally
                            Scribe.release scribe claim
                with :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
                    return Some ctx
        }
