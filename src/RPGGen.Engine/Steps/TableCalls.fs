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

/// Three moves for a hesitating reader (#43). `prompt` is TablePrompts.suggestUser over the players' view only. Never part
/// of a turn: nothing is stored or logged as a page, and the call is not queued in `engine.Calls` (turn timings).
let suggest (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.Suggestions> engine.Suggester "suggestions" Schema.suggestions prompt ct

        return
            result
            |> Result.map (fun (moves: Schema.Suggestions) ->
                { moves with
                    Bold = TablePrompts.tidyMove moves.Bold
                    Careful = TablePrompts.tidyMove moves.Careful
                    Strange = TablePrompts.tidyMove moves.Strange })
            // The first line is for the reader; the page shows no chips on any failure anyway.
            |> Result.mapError firstLine
    }

/// A title for a chapter that has just begun (#113). `prompt` is TablePrompts.chapterTitleUser over the players' view only.
/// Returns the model's words as written (the caller tidies and checks them: TablePrompts.tidyChapterTitle); never part of a
/// turn, and the call is not queued in `engine.Calls`.
let titleChapter (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.ChapterTitle> engine.ChapterTitler "chaptertitle" Schema.chapterTitle prompt ct

        return result |> Result.map (fun (reply: Schema.ChapterTitle) -> reply.Title) |> Result.mapError firstLine
    }

/// The chronicler's answer to `prompt` (TablePrompts.chronicleUser, #29), as written; the caller tidies it
/// (TablePrompts.tidyChronicle). Never part of a turn, and the call is not queued in `engine.Calls`.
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
/// is due (TablePrompts.chronicleDue). Else the entry, with why the answer was not kept when code wrote it instead
/// (TablePrompts.foldedChronicle, #269), or why there is none at all. A `write` that throws writes nothing.
let chronicleEntry
    (write: string -> CancellationToken -> Threading.Tasks.Task<Result<Schema.ChronicleReply, string>>)
    (title: string)
    (pages: Page list)
    (ct: CancellationToken)
    =
    task {
        if not (TablePrompts.chronicleDue pages) then
            return None
        else
            let world = Evolve.ofPages pages
            let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name
            let! reply = write (TablePrompts.chronicleUser title party pages) ct

            match reply |> Result.bind (TablePrompts.tidyChronicle pages) with
            | Ok entry -> return Some(Ok(entry, None))
            | Error reason ->
                let account = reply |> Result.toOption |> Option.map _.ThesePages

                return
                    match TablePrompts.foldedChronicle pages account with
                    | Some entry -> Some(Ok(entry, Some reason))
                    | None -> Some(Error reason)
    }

/// A new world and party from one line the reader wrote (#42): `prompt` is TablePrompts.rollWorldUser. The answer only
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

/// The DM's answer to a player's question between pages (#120). `prompt` is TablePrompts.askUser over the players' view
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
                            Answer = TablePrompts.tidyAnswer told.Answer }
                | Schema.NeedsCheck needed ->
                    Schema.NeedsCheck
                        { needed with
                            Answer = TablePrompts.tidyAnswer needed.Answer })
            // The first line is for the reader; the rest went to the logs with the call.
            |> Result.mapError firstLine
    }
