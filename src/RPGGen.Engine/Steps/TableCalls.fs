/// The table calls made between pages: suggestions, chapter titles, the chronicle, new worlds and questions.
module RPGGen.Engine.TableCalls

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// Three moves for a hesitating reader (#43). `prompt` is Prompts.suggestUser over the players' view only. Never part
/// of a turn: nothing is stored or logged as a page, and the call is not queued in `engine.Calls` (turn timings).
let suggest (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.Suggestions> engine.Suggester "suggestions" Schema.suggestions prompt ct

        return
            result
            |> Result.map (fun (moves: Schema.Suggestions) ->
                { moves with
                    Bold = Prompts.tidyMove moves.Bold
                    Careful = Prompts.tidyMove moves.Careful
                    Strange = Prompts.tidyMove moves.Strange })
            // The first line is for the reader; the page shows no chips on any failure anyway.
            |> Result.mapError firstLine
    }

/// A title for a chapter that has just begun (#113). `prompt` is Prompts.chapterTitleUser over the players' view only.
/// Returns the model's words as written (the caller tidies and checks them: Prompts.tidyChapterTitle); never part of a
/// turn, and the call is not queued in `engine.Calls`.
let titleChapter (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.ChapterTitle> engine.ChapterTitler "chaptertitle" Schema.chapterTitle prompt ct

        return result |> Result.map (fun (reply: Schema.ChapterTitle) -> reply.Title) |> Result.mapError firstLine
    }

/// The chronicler's answer to `prompt` (Prompts.chronicleUser, #29), as written; the caller tidies it
/// (Prompts.tidyChronicle). Never part of a turn, and the call is not queued in `engine.Calls`.
let chronicle (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        use span = Telemetry.span "chronicle"

        let! result, _, _ =
            Llm.runJson<Schema.ChronicleReply> engine.Chronicler "chronicle" Schema.chronicle prompt ct

        match result with
        | Error error -> span.Fail error
        | Ok _ -> ()

        return result |> Result.mapError firstLine
    }

/// The chronicle entry for the story told on `pages` (#29), written by `write` (`chronicle` or a fake): None when none
/// is due (Prompts.chronicleDue), else the entry or why there is none (then it is due again after the next page).
let chronicleEntry
    (write: string -> CancellationToken -> Threading.Tasks.Task<Result<Schema.ChronicleReply, string>>)
    (title: string)
    (pages: Page list)
    (ct: CancellationToken)
    =
    task {
        if not (Prompts.chronicleDue pages) then
            return None
        else
            let world = Evolve.ofPages pages
            let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name
            let! reply = write (Prompts.chronicleUser title party pages) ct
            return Some(reply |> Result.bind (Prompts.tidyChronicle pages))
    }

/// A new world and party from one line the reader wrote (#42): `prompt` is Prompts.rollWorldUser. The answer only
/// fills the wizard's form: Core checks it (Creation.opening) like any written world, and nothing is stored here.
let rollWorld (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Creation.WorldChoice>
                engine.WorldRoller
                "world"
                (Schema.worldChoice Illustrate.engraving)
                prompt
                ct

        // The first line is for the reader; the rest went to the logs with the call.
        return result |> Result.mapError firstLine
    }

/// The DM's answer to a player's question between pages (#120). `prompt` is Prompts.askUser over the players' view
/// only, `schema` is Schema.tableReply for the world. Never part of a turn: the caller settles and stores the answer
/// (Ask.settle, Store.appendAside), no time passes, and the call is not queued in `engine.Calls`.
let ask (engine: Engine) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ = Llm.runJson<Schema.TableReply> engine.Asker "answer" schema prompt ct

        return
            result
            |> Result.map (fun (reply: Schema.TableReply) ->
                match reply.Reply with
                | Schema.Told told ->
                    Schema.Told
                        { told with
                            Answer = Prompts.tidyAnswer told.Answer }
                | Schema.NeedsCheck needed ->
                    Schema.NeedsCheck
                        { needed with
                            Answer = Prompts.tidyAnswer needed.Answer })
            // The first line is for the reader; the rest went to the logs with the call.
            |> Result.mapError firstLine
    }
