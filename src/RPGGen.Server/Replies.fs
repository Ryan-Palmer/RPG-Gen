/// HTTP replies shared by the handlers, and the guard for story ids taken from URLs.
module RPGGen.Server.Replies

open System.IO
open Microsoft.AspNetCore.Http
open Giraffe
open RPGGen.Engine

let json (value: 'T) : HttpHandler =
    fun _ ctx ->
        task {
            ctx.Response.ContentType <- "application/json; charset=utf-8"
            do! ctx.Response.WriteAsync(Json.serialize value)
            return Some ctx
        }

/// The request's JSON body, or None when it is missing or does not read.
let bodyOf<'Body> (ctx: HttpContext) =
    task {
        try
            let! body = ctx.BindJsonAsync<'Body>()

            return
                match box body with
                | null -> None
                | _ -> Some body
        with _ ->
            return None
    }

let problem status (message: string) : HttpHandler = setStatusCode status >=> json {| error = message |}

/// The request's body as text.
let textOf (ctx: HttpContext) =
    task {
        use reader = new StreamReader(ctx.Request.Body)
        return! reader.ReadToEndAsync()
    }

/// The story `id` with its opening page written. One without (its opening failed) cannot be shown or played.
let openedTold (stories: Store.StoriesRoot) (id: string) =
    Store.loadTold (Log.write "Store") stories id
    |> Result.mapError (Failures.ofError "a story was not opened")
    |> Result.bind (fun (story, missing) ->
        if story.Pages.IsEmpty then
            Error $"story '{id}' has no opening page (its opening failed)"
        else
            Ok(story, missing))

let opened (stories: Store.StoriesRoot) (id: string) = openedTold stories id |> Result.map fst

/// The opening page is lost (#599), and with it the heroes and their world.
let tellNoOpening =
    "the opening page of this story was damaged, and the heroes and their world went with it: it can be read, but not played on."

/// Whether the story lost its opening page.
let lostOpening (story: Store.Story) = story.Pages |> List.tryHead |> Option.exists Store.isLost

/// Run `handler` only for an id with the shape Store gives (Store.isStoryId). Anything else is a 404 before a
/// scribe is started or a path is built from it.
let storyId (handler: string -> HttpHandler) (id: string) : HttpHandler =
    if Store.isStoryId id then handler id else problem 404 "no such story"

/// The answer for a scribe's refusal.
let refused (refusal: Scribe.Refusal) : HttpHandler =
    match refusal with
    | Scribe.Busy -> problem 409 "a turn is already being written"
    | Scribe.NotAnswering -> problem 503 "the story is not answering; try again"
    | Scribe.Failed message -> problem 400 message

/// Why a turn (or a suggestion) on a story whose whole party is dead is refused (#126).
let tellEnded =
    "the tale has ended: the whole party is dead. Tear out the last page, or tell it another way from an earlier one."

/// The book closed after the story's ending (#211).
let tellClosed =
    "the book is closed: the story has reached its end. Begin the next book, tear out the last page, or tell it another way from an earlier one."

/// Why a turn or a tear-out from a tab that is behind the story is refused (#324).
let tellMovedOn =
    "the story has moved on in another tab, so nothing was done here: this is its latest page"

/// The longest turn the quill sends (#153), in characters after trimming: a long paragraph of what the party does.
let maxInput = 2000
