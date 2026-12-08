module RPGGen.Server.Program

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Channels
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.Extensions.Hosting
open Microsoft.FSharp.Reflection
open FSharp.Control
open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine

type TurnRequest = { Input: string }

type StoryView =
    { Header: StoryHeader
      Pages: Page list
      Sheet: string } // Phase 1: the state slice as text; Phase 2 renders proper sheets

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then directory.FullName
    else
        match directory.Parent with
        | null -> Directory.GetCurrentDirectory()
        | parent -> findRoot parent

let repoRoot = findRoot (DirectoryInfo(AppContext.BaseDirectory))

let stories = Store.StoriesRoot(Path.Combine(repoRoot, "stories"))
let http = Cassette.httpClient Cassette.Live
let engine = Pipeline.create http Llm.defaults

/// One turn at a time per story.
let locks = ConcurrentDictionary<string, SemaphoreSlim>()
let lockFor id = locks.GetOrAdd(id, fun _ -> new SemaphoreSlim(1, 1))

let json (value: 'T) : HttpHandler =
    fun _ ctx ->
        task {
            ctx.Response.ContentType <- "application/json; charset=utf-8"
            do! ctx.Response.WriteAsync(Json.serialize value)
            return Some ctx
        }

let problem status (message: string) : HttpHandler =
    setStatusCode status >=> json {| error = message |}

let view (story: Store.Story) =
    { Header = story.Header
      Pages = story.Pages
      Sheet = Prompts.stateSlice story.World [] }

let listStories: HttpHandler = fun next ctx -> json (Store.list stories) next ctx

let getStory (id: string) : HttpHandler =
    fun next ctx ->
        match Store.load stories id with
        | Ok story -> json (view story) next ctx
        | Error error -> problem 404 error next ctx

/// The event's case name ("NarrationDelta"), which is also its JSON tag.
let private eventName (event: Pipeline.TurnEvent) =
    (fst (FSharpValue.GetUnionFields(event, typeof<Pipeline.TurnEvent>))).Name

/// Server-sent events: one `event: <Case>` + `data: <json>` per pipeline event.
let private sse (ctx: HttpContext) (run: (Pipeline.TurnEvent -> unit) -> Task<Result<Page, string>>) =
    task {
        ctx.Response.ContentType <- "text/event-stream"
        ctx.Response.Headers.CacheControl <- "no-cache"
        let channel = Channel.CreateUnbounded<Pipeline.TurnEvent>()

        let work =
            task {
                try
                    let! outcome = run (channel.Writer.TryWrite >> ignore)
                    match outcome with
                    | Error error -> channel.Writer.TryWrite(Pipeline.Failed error) |> ignore
                    | Ok _ -> ()
                with error ->
                    channel.Writer.TryWrite(Pipeline.Failed error.Message) |> ignore

                channel.Writer.Complete()
            }

        do!
            channel.Reader.ReadAllAsync(ctx.RequestAborted)
            |> TaskSeq.iterAsync (fun event ->
                task {
                    do! ctx.Response.WriteAsync($"event: {eventName event}\ndata: {Json.serialize event}\n\n")
                    do! ctx.Response.Body.FlushAsync()
                })

        do! work
    }

let createStory: HttpHandler =
    fun _ ctx ->
        task {
            let now = DateTimeOffset.Now

            let header =
                { LogVersion = Store.currentLogVersion
                  Id = Store.newStoryId Samples.compass.Bible.Title now
                  Title = Samples.compass.Bible.Title
                  Seed = uint64 (Random.Shared.NextInt64())
                  Created = now }

            Store.create stories header
            ctx.Response.Headers["X-Story-Id"] <- header.Id

            do!
                sse ctx (fun emit ->
                    task {
                        let! outcome = Pipeline.opening engine Samples.compass emit ctx.RequestAborted
                        outcome |> Result.iter (fun page -> Store.append stories header.Id page)
                        return outcome
                    })

            return Some ctx
        }

let takeTurn (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! request = ctx.BindJsonAsync<TurnRequest>()

            let input =
                match box request with
                | null -> ""
                | _ -> request.Input.Trim()

            // The input and the story, or the status and message to answer with.
            let checkedRequest =
                result {
                    do! input <> "" |> Result.requireTrue (400, "say what the party does")
                    return! Store.load stories id |> Result.mapError (fun error -> 404, error)
                }

            match checkedRequest with
            | Error(status, message) -> return! problem status message next ctx
            | Ok story ->
                let gate = lockFor id

                if not (gate.Wait 0) then
                    return! problem 409 "a turn is already being written" next ctx
                else
                    try
                        do!
                            sse ctx (fun emit ->
                                task {
                                    let! outcome = Pipeline.turn engine story.Header story.Pages input emit ctx.RequestAborted
                                    outcome |> Result.iter (fun page -> Store.append stories id page)
                                    return outcome
                                })

                        return Some ctx
                    finally
                        gate.Release() |> ignore
        }

let undo (id: string) : HttpHandler =
    fun next ctx ->
        match Store.tearOut stories id with
        | Ok() -> getStory id next ctx
        | Error error -> problem 400 error next ctx

let endpoints =
    [ GET [ route "/api/stories" listStories; routef "/api/stories/%s" getStory ]
      POST
          [ route "/api/stories" createStory
            routef "/api/stories/%s/turns" takeTurn
            routef "/api/stories/%s/undo" undo ] ]

[<EntryPoint>]
let main args =
    let builder = WebApplication.CreateBuilder(args)
    builder.Services.AddGiraffe() |> ignore
    builder.Services.AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options)) |> ignore
    let app = builder.Build()
    let web = Path.Combine(repoRoot, "web")
    let files = new PhysicalFileProvider(web)
    app.UseDefaultFiles(DefaultFilesOptions(FileProvider = files)) |> ignore
    app.UseStaticFiles(StaticFileOptions(FileProvider = files)) |> ignore
    app.UseRouting().UseGiraffe(endpoints) |> ignore
    app.Run("http://127.0.0.1:5080")
    0
