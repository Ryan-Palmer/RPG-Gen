/// The quill's slash commands (#89): what each command can name right now, for autocomplete (part B draws it).
module RPGGen.Server.Quill

open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// GET /api/stories/{id}/commands: the verbs and their arguments' choices from the players' view of the world
/// (Commands.completions: exits from here but never hidden ones, live items, people present, the party, skills), and
/// never what the DM's arc made before a page names it (PlayersView.world, #238).
let commands (stories: Store.StoriesRoot) (id: string) : HttpHandler =
    fun next ctx ->
        match opened stories id with
        | Ok story -> json (Commands.completions (Strangers.known story.Pages story.World)) next ctx
        | Error error -> problem 404 error next ctx

/// The body of a command check: the quill's words.
type CheckRequest = { Input: string option }

/// POST /api/stories/{id}/commands/check: would this command be refused now? 200 `{ ok }` when it fits the world (or
/// is free text, which the Interpreter reads); 400 with the reason when it does not. The quill asks before it turns
/// the page, so a refused command keeps its words in the quill with the reason beside them, and no draft page flips
/// in and out. The turn itself still parses again (the world could change in between) and refuses the same way.
let check (stories: Store.StoriesRoot) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! request = bodyOf<CheckRequest> ctx

            let input =
                request |> Option.bind _.Input |> Option.map _.Trim() |> Option.filter (fun text -> text <> "")

            match opened stories id, input with
            | Error error, _ -> return! problem 404 error next ctx
            | Ok _, None -> return! problem 400 "say what the party does" next ctx
            | Ok story, Some input ->
                match
                    Commands.ofInputAfter
                        (Commands.lastDoer story.Pages)
                        (Strangers.known story.Pages story.World)
                        input
                with
                | Some(Error reason) -> return! problem 400 reason next ctx
                | _ -> return! json {| ok = true |} next ctx
        }
