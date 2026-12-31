/// Is the storyteller's model there? (docs/design/cold-start.md) The page asks before a word is typed. And nothing is asked of a
/// model that is not loaded: LM Studio would load it by itself, with settings of its own that are too small for a page.
module RPGGen.Server.Storyteller

open System
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

type Look = CancellationToken -> Task<Llm.Readiness>

/// GET /api/ready: `Waiting`, why no page can be written yet and what to do, or nothing when the storyteller is there.
let ready (look: Look) : HttpHandler =
    fun next ctx ->
        task {
            let! readiness = look ctx.RequestAborted

            let waiting =
                match readiness with
                | Llm.Ready -> None
                | Llm.Unloaded why
                | Llm.Lacking why -> Some why

            return! json {| Waiting = waiting |} next ctx
        }

let endpoints (look: Look) = [ GET [ route "/api/ready" (ready look) ] ]

/// Whether a request asks the model something: these routes and no other, so a new route that is code alone is never refused.
/// `/missed` too: a page is read aloud only after the model has said who speaks.
let asksModel (request: HttpRequest) =
    let path = request.Path.Value |> Option.ofObj |> Option.defaultValue ""

    if HttpMethods.IsGet request.Method then
        path.EndsWith "/suggestions"
    else
        path = "/api/stories"
        || path = "/api/creation/roll"
        || path.StartsWith "/api/creation/brief"
        || path.StartsWith "/api/stories/"
           && ([ "/turns"; "/ask"; "/sequel"; "/missed" ] |> List.exists (fun route -> path.EndsWith route))

/// As middleware, ahead of the routes: 503 for what would ask a model that is not loaded. Of a model that is off, or answers no
/// list, the request itself finds out.
let guard (look: Look) (app: IApplicationBuilder) =
    app.Use(
        Func<HttpContext, RequestDelegate, Task>(fun ctx next ->
            task {
                let! readiness = if asksModel ctx.Request then look ctx.RequestAborted else Task.FromResult Llm.Ready

                match readiness with
                | Llm.Unloaded why ->
                    let! _ =
                        problem
                            503
                            $"the storyteller is not there yet. {why}"
                            (fun ctx -> Task.FromResult(Some ctx))
                            ctx

                    ()
                | Llm.Ready
                | Llm.Lacking _ -> do! next.Invoke ctx
            })
    )
