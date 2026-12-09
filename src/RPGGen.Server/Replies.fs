/// HTTP replies shared by the handlers, and the guard for story ids taken from URLs.
module RPGGen.Server.Replies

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

let problem status (message: string) : HttpHandler =
    setStatusCode status >=> json {| error = message |}

/// Run `handler` only for an id with the shape Store gives (Store.isStoryId). Anything else is a 404 before a
/// scribe is started or a path is built from it.
let storyId (handler: string -> HttpHandler) (id: string) : HttpHandler =
    if Store.isStoryId id then handler id else problem 404 "no such story"
