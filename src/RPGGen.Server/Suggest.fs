/// Suggested moves under the quill (#43): three short moves for a hesitating reader (one bold, one careful, one
/// strange), from a cheap model call on the players' view of the story. The page asks only when the reader has turned
/// the setting on and no turn is running; nothing here is ever written into the story.
module RPGGen.Server.Suggest

open System
open Giraffe
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// The people with the party now, as the party saw them (the Bestiary's view: no concept, stats or hit points).
let private present (view: StoryView.StoryView) =
    view.People
    |> List.filter (fun person -> person.Fate = "here")
    |> List.map (fun person -> $"- {person.Name} ({person.Attitude}): {person.Description}")

/// The suggester's prompt, built only from the players' view (StoryView): the players' sheet, the people with the
/// party, the journal's summaries and the latest page's words. Never the model's state slice, the DM's notebook,
/// facts, lore, hidden places, the Resolver's beat or the dice seed, so a suggestion cannot give a secret away.
let prompt (view: StoryView.StoryView) =
    let latestPage = view.Pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
    TablePrompts.suggestUser view.Sheet (present view) (view.Journal |> List.map _.Summary) latestPage

/// The same players' view without the suggester's ask, for the options panel (#298, not in play).
let known (view: StoryView.StoryView) =
    let latestPage = view.Pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
    TablePrompts.playersKnow view.Sheet (present view) (view.Journal |> List.map _.Summary) latestPage

/// What the page gets: the three moves, and the page they were made for (a reply for an older page is dropped).
type Reply =
    { Page: int
      Bold: string
      Careful: string
      Strange: string }

/// GET /api/stories/{id}/suggestions: three moves for the latest page. 409 while a turn is being written or once the
/// whole party is dead (no model call goes out then), 502 when the model gave none (the page shows no chips). A picture being drawn is waited for first,
/// as a turn would; a reader who leaves or begins a turn meanwhile cancels the request, and with it the model call.
let suggestions
    (stories: Store.StoriesRoot)
    (backend: Backend.Backend)
    (pictures: Pictures.Engraver)
    (id: string)
    : HttpHandler =
    fun next ctx ->
        task {
            let writing () = Scribe.isWriting (Scribe.forStory id)

            if not (Store.exists stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                try
                    // The latest page's picture is drawn while its turn still holds the pen: wait for it first (the
                    // reader often pauses just then), then ask whether a turn is being written.
                    do! (Pictures.settled pictures).WaitAsync(ctx.RequestAborted)

                    match! writing () with
                    | true -> return! problem 409 "a turn is being written" next ctx
                    | false ->
                        match Store.load stories id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story when story.Pages.IsEmpty ->
                            return! problem 404 $"story '{id}' has no opening page (its opening failed)" next ctx
                        // The tale has ended (#126): no move is left to suggest, so no model call.
                        | Ok story when RPGGen.Core.World.partyDead story.World ->
                            return! problem 409 tellEnded next ctx
                        | Ok story when RPGGen.Core.StoryArc.closed story.World ->
                            return! problem 409 tellClosed next ctx
                        | Ok story ->
                            match! backend.Suggest (prompt (StoryView.ofStory story)) ctx.RequestAborted with
                            | Ok moves ->
                                return!
                                    json
                                        { Page = story.Pages.Length - 1
                                          Bold = moves.Bold
                                          Careful = moves.Careful
                                          Strange = moves.Strange }
                                        next
                                        ctx
                            | Error error -> return! problem 502 (Failures.ofError "no suggestions" error) next ctx
                with
                | :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested -> return Some ctx
                | error -> return! problem 502 (Failures.ofException "no suggestions" error) next ctx
        }
