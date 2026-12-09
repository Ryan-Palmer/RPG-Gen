module RPGGen.Server.Program

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.Extensions.Hosting
open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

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

let createStory: HttpHandler =
    fun next ctx ->
        task {
            let now = DateTimeOffset.UtcNow
            let seed = uint64 (Random.Shared.NextInt64())

            let header id =
                { LogVersion = Store.currentLogVersion
                  Id = id
                  Title = Samples.compass.Bible.Title
                  Seed = seed
                  Created = now }

            // Two stories begun in the same second get distinct ids; an existing story is never overwritten.
            match Store.createUnique stories header (Store.newStoryId Samples.compass.Bible.Title now) with
            | Error error -> return! problem 500 error next ctx
            | Ok header ->
                ctx.Response.Headers["X-Story-Id"] <- header.Id

                do!
                    Sse.stream ctx (fun emit ->
                        task {
                            // A failed opening leaves no story behind (a header with no pages cannot be played).
                            // Only this request's own story: createUnique made it.
                            try
                                let! outcome = Pipeline.opening engine Samples.compass emit ctx.RequestAborted
                                let stored = outcome |> Result.bind (fun page -> Store.append stories header.Id page |> Result.map (fun () -> page))

                                if stored.IsError then
                                    Store.discard stories header.Id

                                return stored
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
                                Sse.stream ctx (fun emit ->
                                    task {
                                        let! outcome = Pipeline.turn engine story.Header story.Pages input emit ctx.RequestAborted
                                        return outcome |> Result.bind (fun page -> Store.append stories id page |> Result.map (fun () -> page))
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
    // Ids from URLs pass Replies.storyId first: 404 before any scribe or path.
    [ GET [ route "/api/stories" listStories; routef "/api/stories/%s" (Replies.storyId getStory) ]
      POST
          [ route "/api/stories" createStory
            routef "/api/stories/%s/turns" (Replies.storyId takeTurn)
            routef "/api/stories/%s/undo" (Replies.storyId undo) ] ]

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
