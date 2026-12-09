module RPGGen.Server.Program

open System
open System.IO
open System.Threading.Channels
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.FSharp.Reflection
open FSharp.Control
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

type TurnRequest = { Input: string }

/// Where stories live and what writes their pages.
type Services =
    { Stories: Store.StoriesRoot
      Backend: Backend }

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then directory.FullName
    else
        match directory.Parent with
        | null -> Directory.GetCurrentDirectory()
        | parent -> findRoot parent

let repoRoot = findRoot (DirectoryInfo(AppContext.BaseDirectory))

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
let private loadOpened (services: Services) (id: string) =
    Store.load services.Stories id
    |> Result.bind (fun story ->
        if story.Pages.IsEmpty then
            Error $"story '{id}' has no opening page (its opening failed)"
        else
            Ok story)

let listStories (services: Services) : HttpHandler =
    fun next ctx -> json (Store.list services.Stories) next ctx

let getStory (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened services id with
        | Ok story -> json (StoryView.ofStory story) next ctx
        | Error error -> problem 404 error next ctx

/// The event's case name ("NarrationDelta"), which is also its JSON tag.
let private eventName (event: Pipeline.TurnEvent) =
    (fst (FSharpValue.GetUnionFields(event, typeof<Pipeline.TurnEvent>))).Name

/// Server-sent events: one `event: <Case>` + `data: <json>` per pipeline event.
let private sse (ctx: HttpContext) (run: Emit -> Task<Result<Page, string>>) =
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
                let event =
                    match event with
                    | Pipeline.PageReady page -> Pipeline.PageReady(StoryView.forPlayers page)
                    | other -> other

                task {
                    do! ctx.Response.WriteAsync($"event: {eventName event}\ndata: {Json.serialize event}\n\n")
                    do! ctx.Response.Body.FlushAsync()
                })

        do! work
    }

let createStory (services: Services) : HttpHandler =
    fun _ ctx ->
        task {
            let now = DateTimeOffset.Now

            let header =
                { LogVersion = Store.currentLogVersion
                  Id = Store.newStoryId services.Backend.Title now
                  Title = services.Backend.Title
                  Seed = uint64 (Random.Shared.NextInt64())
                  Created = now }

            Store.create services.Stories header
            ctx.Response.Headers["X-Story-Id"] <- header.Id

            do!
                sse ctx (fun emit ->
                    task {
                        // A failed opening leaves no story behind (a header with no pages cannot be played).
                        try
                            let! outcome = services.Backend.Opening emit ctx.RequestAborted

                            match outcome with
                            | Ok page -> Store.append services.Stories header.Id page
                            | Error _ -> Store.discard services.Stories header.Id

                            return outcome
                        with error ->
                            Store.discard services.Stories header.Id
                            return Error error.Message
                    })

            return Some ctx
        }

let takeTurn (services: Services) (id: string) : HttpHandler =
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
                        match loadOpened services id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story ->
                            do!
                                sse ctx (fun emit ->
                                    task {
                                        let! outcome = services.Backend.Turn story.Header story.Pages input emit ctx.RequestAborted
                                        outcome |> Result.iter (fun page -> Store.append services.Stories id page)
                                        return outcome
                                    })

                            return Some ctx
                    finally
                        Scribe.release scribe claim
        }

let undo (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            match! Scribe.tearOut (Scribe.forStory id) (fun () -> Store.tearOut services.Stories id) with
            | Ok() -> return! getStory services id next ctx
            | Error refusal -> return! refused refusal next ctx
        }

let endpoints (services: Services) =
    [ GET [ route "/api/stories" (listStories services); routef "/api/stories/%s" (getStory services) ]
      POST
          [ route "/api/stories" (createStory services)
            routef "/api/stories/%s/turns" (takeTurn services)
            routef "/api/stories/%s/undo" (undo services) ] ]

/// Settings from the command line (`--urls http://127.0.0.1:5081`, `--fake`) or the environment
/// (RPGGEN_URLS, RPGGEN_STORIES, RPGGEN_FAKE_ENGINE=1, RPGGEN_FAKE_STORY, RPGGEN_FAKE_PACE).
type Settings =
    { Urls: string
      StoriesFolder: string
      /// The canned story folder, when the fake engine writes the pages.
      Fake: string option
      FakePace: float }

let private environment (name: string) =
    Environment.GetEnvironmentVariable name |> Option.ofObj |> Option.filter (String.IsNullOrWhiteSpace >> not)

let settings (args: string array) (configuration: IConfiguration) =
    let setting (key: string) (variable: string) =
        configuration[key] |> Option.ofObj |> Option.orElse (environment variable)

    let fake =
        args |> Array.contains "--fake"
        || environment "RPGGEN_FAKE_ENGINE" |> Option.exists (fun value -> value = "1" || value.ToLowerInvariant() = "true")

    { Urls = setting "urls" "RPGGEN_URLS" |> Option.defaultValue "http://127.0.0.1:5080"
      // Fake pages never land in the real library unless asked for: the fake engine's default is .run/fake-stories.
      StoriesFolder =
        setting "stories" "RPGGEN_STORIES"
        |> Option.defaultValue (
            if fake then Path.Combine(repoRoot, ".run", "fake-stories") else Path.Combine(repoRoot, "stories")
        )
        |> Path.GetFullPath
      Fake =
        if fake then
            Some(setting "fake-story" "RPGGEN_FAKE_STORY" |> Option.defaultValue (Path.Combine(repoRoot, "tests", "fixtures", "silver-compass")))
        else
            None
      FakePace =
        setting "fake-pace" "RPGGEN_FAKE_PACE"
        |> Option.bind (fun text ->
            match Double.TryParse(text, Globalization.CultureInfo.InvariantCulture) with
            | true, pace -> Some pace
            | _ -> None)
        |> Option.defaultValue 1.0 }

[<EntryPoint>]
let main args =
    // Traces and model-call metrics to the Aspire Dashboard (scripts/dev.ps1; OTLP on 127.0.0.1:4317 unless
    // OTEL_EXPORTER_OTLP_ENDPOINT says otherwise). With no dashboard running they are dropped.
    use _tracing =
        Telemetry.export "rpggen-server" (Telemetry.endpointFromEnvironment () |> Option.defaultValue (Uri "http://127.0.0.1:4317"))

    // `--fake` is a bare switch; the configuration's command-line reader wants `--key value` pairs.
    let builder = WebApplication.CreateBuilder(args |> Array.filter (fun arg -> arg <> "--fake"))
    let settings = settings args builder.Configuration

    let backend =
        match settings.Fake with
        | None -> Backend.live ()
        | Some folder ->
            match FakeEngine.load folder with
            | Ok canned ->
                printfn $"Fake engine: canned pages from {folder} (pace {settings.FakePace}); no model calls."
                FakeEngine.create canned.Header.Title canned.Pages settings.FakePace
            | Error error -> failwith $"fake engine: {error}"

    Directory.CreateDirectory settings.StoriesFolder |> ignore

    let services =
        { Stories = Store.StoriesRoot settings.StoriesFolder
          Backend = backend }

    builder.Services.AddGiraffe() |> ignore
    builder.Services.AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options)) |> ignore
    let app = builder.Build()
    let web = Path.Combine(repoRoot, "web")
    let files = new PhysicalFileProvider(web)
    app.UseDefaultFiles(DefaultFilesOptions(FileProvider = files)) |> ignore
    // The page's files change with every tsc build: always revalidate (cheap on 127.0.0.1), never serve stale scripts.
    app.UseStaticFiles(
        StaticFileOptions(
            FileProvider = files,
            OnPrepareResponse = fun context -> context.Context.Response.Headers.CacheControl <- "no-cache"
        )
    )
    |> ignore
    // Story assets (Phase 3 images, Phase 4 audio) by their page-relative path: /story-files/<id>/<path>.
    app.UseStaticFiles(StaticFileOptions(FileProvider = new PhysicalFileProvider(settings.StoriesFolder), RequestPath = PathString "/story-files"))
    |> ignore
    app.UseRouting().UseGiraffe(endpoints services) |> ignore
    app.Run(settings.Urls)
    0
