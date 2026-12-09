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

let json (value: 'T) : HttpHandler =
    fun _ ctx ->
        task {
            ctx.Response.ContentType <- "application/json; charset=utf-8"
            do! ctx.Response.WriteAsync(Json.serialize value)
            return Some ctx
        }

let problem status (message: string) : HttpHandler =
    setStatusCode status >=> json {| error = message |}

/// The answer for a scribe's refusal.
let refused (refusal: Scribe.Refusal) : HttpHandler =
    match refusal with
    | Scribe.Busy -> problem 409 "a turn is already being written"
    | Scribe.NotAnswering -> problem 503 "the story is not answering; try again"
    | Scribe.Failed message -> problem 400 message

/// A story with its opening page written. One without (its opening failed) cannot be shown or played.
let private loadOpened (id: string) =
    Store.load stories id
    |> Result.bind (fun story ->
        if story.Pages.IsEmpty then
            Error $"story '{id}' has no opening page (its opening failed)"
        else
            Ok story)

let view (story: Store.Story) =
    { Header = story.Header
      Pages = story.Pages
      Sheet = Prompts.stateSlice story.World [] }

let listStories: HttpHandler = fun next ctx -> json (Store.list stories) next ctx

let getStory (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened id with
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
                        // A failed opening leaves no story behind (a header with no pages cannot be played).
                        try
                            let! outcome = Pipeline.opening engine Samples.compass emit ctx.RequestAborted

                            match outcome with
                            | Ok page -> Store.append stories header.Id page
                            | Error _ -> Store.discard stories header.Id

                            return outcome
                        with error ->
                            Store.discard stories header.Id
                            return Error error.Message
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

            if input = "" then
                return! problem 400 "say what the party does" next ctx
            else
                let scribe = Scribe.forStory id

                // Claim before loading, so the pages this turn builds on cannot change under it.
                match! Scribe.claim scribe with
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        match loadOpened id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story ->
                            do!
                                sse ctx (fun emit ->
                                    task {
                                        let! outcome = Pipeline.turn engine story.Header story.Pages input emit ctx.RequestAborted
                                        outcome |> Result.iter (fun page -> Store.append stories id page)
                                        return outcome
                                    })

                            return Some ctx
                    finally
                        Scribe.release scribe claim
        }

let undo (id: string) : HttpHandler =
    fun next ctx ->
        task {
            match! Scribe.tearOut (Scribe.forStory id) (fun () -> Store.tearOut stories id) with
            | Ok() -> return! getStory id next ctx
            | Error refusal -> return! refused refusal next ctx
        }

let endpoints =
    [ GET [ route "/api/stories" listStories; routef "/api/stories/%s" getStory ]
      POST
          [ route "/api/stories" createStory
            routef "/api/stories/%s/turns" takeTurn
            routef "/api/stories/%s/undo" undo ] ]

[<EntryPoint>]
let main args =
    // Traces and model-call metrics to the Aspire Dashboard (scripts/dev.ps1; OTLP on 127.0.0.1:4317 unless
    // OTEL_EXPORTER_OTLP_ENDPOINT says otherwise). With no dashboard running they are dropped.
    use _tracing =
        Telemetry.export "rpggen-server" (Telemetry.endpointFromEnvironment () |> Option.defaultValue (Uri "http://127.0.0.1:4317"))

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
