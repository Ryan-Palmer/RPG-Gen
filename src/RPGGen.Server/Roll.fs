/// Roll a world (#42): "Surprise me" in the new-story wizard. One line the reader wrote ("a heist in a city of
/// canals") asks the world roller for a whole world and party as `Creation.WorldChoice`; the answer fills the form,
/// where the reader can change anything before beginning. Core checks it here as it checks any written world, and the
/// reasons it refuses come back with it. Nothing is stored.
module RPGGen.Server.Roll

open System
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// The request's body: the reader's line; missing, null or blank leaves the world to the roller.
/// `Taken`: the names that the form has already, of the talk's people and places and of who was picked from the library.
type Request =
    { Line: string option
      Taken: string list option }

/// What the page gets: the world to fill the form with, and every reason Core refuses it (none when it would begin).
type Reply =
    { World: Creation.WorldChoice
      Reasons: string list }

/// The reply for a rolled world: heroes with names of their own (NewNames.world), and Core's check (Creation.opening) beside it.
let reply (taken: string list) (world: Creation.WorldChoice) =
    let world = NewNames.world taken world

    { World = world
      Reasons =
        match Creation.opening world with
        | Ok _ -> []
        | Error reasons -> reasons }

/// The reader's line from a request body and the names it says are taken, or why it is refused: unreadable JSON or a line over `Creation.maxLine`.
let lineOf (body: string) : Result<string * string list, string> =
    if String.IsNullOrWhiteSpace body then
        Ok("", [])
    else
        Json.deserialize<Request> body
        |> Result.mapError (fun error ->
            Failures.ofError
                "a roll request was unreadable"
                $"the request could not be read (unreadable JSON)\n{error}")
        |> Result.bind (fun request ->
            let line = (request.Line |> Option.defaultValue "").Trim()

            if line.Length > Creation.maxLine then
                Error $"the line is longer than {Creation.maxLine} characters"
            else
                Ok(line, request.Taken |> Option.defaultValue []))

/// POST /api/creation/roll: a world for the wizard's form. 200 with the world and Core's reasons (a refused world is
/// still an answer: the reader edits the form), 400 for an unreadable request or a long line, 502 when the model gave
/// no readable world. A picture being drawn is waited for first, as a turn would; a reader who leaves cancels the
/// request, and with it the model call.
let roll (backend: Backend.Backend) (pictures: Pictures.Engraver) : HttpHandler =
    fun next ctx ->
        task {
            let! body = textOf ctx

            match lineOf body with
            | Error reason -> return! problem 400 reason next ctx
            | Ok(line, taken) ->
                let rolled: HttpHandler =
                    fun next ctx ->
                        task {
                            let! world = backend.RollWorld (TablePrompts.rollWorldUser line) ctx.RequestAborted
                            return! Asking.answered "no world was rolled" (Result.map (reply taken) world) next ctx
                        }

                return! Asking.afterPictures pictures "no world was rolled" rolled next ctx
        }
