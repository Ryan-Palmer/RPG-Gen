module RPGGen.Server.Program

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.Extensions.Hosting
open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend
open RPGGen.Server.Replies // after Giraffe: its json is ours

type TurnRequest = { Input: string }

/// A new story's tale (Backend.Tales key); none: the first tale.
type NewStoryRequest = { Tale: string option }

/// Where stories live, what writes their pages and what draws their pictures.
type Services =
    { Stories: Store.StoriesRoot
      Backend: Backend
      Pictures: Pictures.Engraver }

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then directory.FullName
    else
        match directory.Parent with
        | null -> Directory.GetCurrentDirectory()
        | parent -> findRoot parent

let repoRoot = findRoot (DirectoryInfo(AppContext.BaseDirectory))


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

/// A character's portrait in the story folder, if it has been drawn.
let private portraitOnDisk (services: Services) (id: string) (character: CharacterId) =
    let path = Illustrate.portraitPath character

    if File.Exists(Path.Combine(Store.folder services.Stories id, path.Replace('/', Path.DirectorySeparatorChar))) then
        Some path
    else
        None

let getStory (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened services id with
        | Ok story -> json (StoryView.ofStoryWith (portraitOnDisk services id) story) next ctx
        | Error error -> problem 404 error next ctx

/// The page as players see it (StoryView.forPlayers: no events, which hold the DM notebook and hidden exits).
let private forPlayers (emit: Pipeline.TurnEvent -> unit) (event: Pipeline.TurnEvent) =
    match event with
    | Pipeline.PageReady page -> emit (Pipeline.PageReady(StoryView.forPlayers page))
    | other -> emit other

let listTales (services: Services) : HttpHandler =
    fun next ctx -> json services.Backend.Tales next ctx

/// The tale a request asks for: its key, or the first tale when the body names none (or is empty).
let private requestedTale (services: Services) (ctx: HttpContext) =
    task {
        let! asked =
            task {
                try
                    let! request = ctx.BindJsonAsync<NewStoryRequest>()

                    return
                        match box request with
                        | null -> None
                        | _ -> request.Tale
                with _ ->
                    return None
            }

        return
            match asked with
            | None -> services.Backend.Tales |> List.tryHead |> Result.requireSome "there are no tales to begin"
            | Some key -> services.Backend.Tales |> List.tryFind (fun tale -> tale.Key = key) |> Result.requireSome $"no tale '{key}'"
    }

let createStory (services: Services) : HttpHandler =
    fun next ctx ->
        task {
            match! requestedTale services ctx with
            | Error error -> return! problem 400 error next ctx
            | Ok tale ->
                // Wait for any picture still being drawn before the model calls (DECISIONS, 9 Dec), and before the
                // header exists, so no page-less story sits in the library meanwhile.
                do! Pictures.settled services.Pictures
                let now = DateTimeOffset.UtcNow
                let seed = uint64 (Random.Shared.NextInt64())

                let header id =
                    { LogVersion = Store.currentLogVersion
                      Id = id
                      Title = tale.Title
                      Seed = seed
                      Created = now }

                // Two stories begun in the same second get distinct ids; an existing story is never overwritten.
                match Store.createUnique services.Stories header (Store.newStoryId tale.Title now) with
                | Error error -> return! problem 500 error next ctx
                | Ok header ->
                    ctx.Response.Headers["X-Story-Id"] <- header.Id

                    do!
                        Sse.stream ctx (fun emit ->
                            task {
                                // A failed opening leaves no story behind (a header with no pages cannot be played).
                                // Only this request's own story: createUnique made it. Once stored, its picture never fails it.
                                try
                                    let! stored =
                                        Pictures.pageThenPicture
                                            services.Pictures
                                            services.Stories
                                            header
                                            []
                                            (services.Backend.Opening tale.Key header)
                                            ignore
                                            (forPlayers emit)
                                            ctx.RequestAborted

                                    if stored.IsError then
                                        Store.discard services.Stories header.Id

                                    return stored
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
                // The last page's picture is drawn while its turn still holds the pen: wait for it (and any other
                // picture) rather than be refused, and begin model calls only once it is done (DECISIONS, 9 Dec).
                do! Pictures.settled services.Pictures

                // Claim before loading, so the pages this turn builds on cannot change under it.
                match! Scribe.claim scribe with
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        match loadOpened services id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story ->
                            do!
                                Sse.stream ctx (fun emit ->
                                    Pictures.pageThenPicture
                                        services.Pictures
                                        services.Stories
                                        story.Header
                                        story.Pages
                                        (services.Backend.Turn story.Header story.Pages input)
                                        (fun () -> Scribe.release scribe claim)
                                        (forPlayers emit)
                                        ctx.RequestAborted)

                            return Some ctx
                    finally
                        Scribe.release scribe claim
        }

/// After a tear-out, the torn page's picture and the portraits of characters it made go too, and so does its line in
/// pictures.jsonl, so a page or character made again under the same number or id gets its own picture. A picture
/// that cannot be deleted never fails the tear-out; it is logged.
let private pruneAfterTearOut (services: Services) (id: string) =
    match Store.load services.Stories id with
    | Error error -> eprintfn $"Pictures: story {id}, after tearing out a page: {error}"
    | Ok story ->
        let lastPage = story.Pages |> List.fold (fun last page -> max last page.Number) 0

        [ Illustrate.prune services.Stories story |> Result.map ignore |> Result.mapError (String.concat "; ")
          Store.keepPicturesUpTo services.Stories id lastPage ]
        |> List.iter (function
            | Ok() -> ()
            | Error error -> eprintfn $"Pictures: story {id}, after tearing out a page: {error}")

let undo (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let tearOut () =
                Store.tearOut services.Stories id |> Result.map (fun () -> pruneAfterTearOut services id)

            // A page whose picture is still being drawn holds the pen until it is drawn: wait for it.
            do! Pictures.settled services.Pictures

            match! Scribe.tearOut (Scribe.forStory id) tearOut with
            | Ok() -> return! getStory services id next ctx
            | Error refusal -> return! refused refusal next ctx
        }

let endpoints (services: Services) =
    // Ids from URLs pass Replies.storyId first: 404 before any scribe or path.
    [ GET
          [ route "/api/tales" (listTales services)
            route "/api/stories" (listStories services)
            routef "/api/stories/%s" (Replies.storyId (getStory services)) ]
      POST
          [ route "/api/stories" (createStory services)
            routef "/api/stories/%s/turns" (Replies.storyId (takeTurn services))
            routef "/api/stories/%s/undo" (Replies.storyId (undo services)) ] ]

/// Where new pages' pictures come from.
type PictureSource =
    /// None: pages are stored without pictures (`--comfy off`).
    | NoPictures
    /// ComfyUI at this address.
    | ComfyAt of Uri
    /// The fake engine's plate, after a pause scaled by the fake pace: page first, picture after, no GPU.
    | FakePlates

/// Settings from the command line (`--urls http://127.0.0.1:5081`, `--fake`, `--comfy off`) or the environment
/// (RPGGEN_URLS, RPGGEN_STORIES, RPGGEN_FAKE_ENGINE=1, RPGGEN_FAKE_STORY, RPGGEN_FAKE_PACE, RPGGEN_COMFY).
type Settings =
    { Urls: string
      StoriesFolder: string
      /// The canned story folder, when the fake engine writes the pages.
      Fake: string option
      FakePace: float
      /// Where new pages' pictures come from: ComfyUI for the real engine (127.0.0.1:8188), the fake plate for the
      /// fake one, unless an address is given; `off` turns them off.
      Pictures: PictureSource }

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
        |> Option.defaultValue 1.0
      Pictures =
        match setting "comfy" "RPGGEN_COMFY" with
        | Some text when text.Trim().ToLowerInvariant() = "off" -> NoPictures
        | Some text ->
            match Uri.TryCreate(text.Trim(), UriKind.Absolute) with
            | true, NonNull address when address.Scheme = Uri.UriSchemeHttp || address.Scheme = Uri.UriSchemeHttps -> ComfyAt address
            | _ -> failwith $"comfy: '{text}' is not an http address (give one like http://127.0.0.1:8188, or off)"
        | None -> if fake then FakePlates else ComfyAt Comfy.defaults.Address }

[<EntryPoint>]
let main args =
    // Traces and model-call metrics to the Aspire Dashboard (scripts/dev.ps1; OTLP on 127.0.0.1:4317 unless
    // OTEL_EXPORTER_OTLP_ENDPOINT says otherwise). With no dashboard running they are dropped.
    use _tracing =
        Telemetry.export "rpggen-server" (Telemetry.endpointFromEnvironment () |> Option.defaultValue (Uri "http://127.0.0.1:4317"))

    // `--fake` is a bare switch; the configuration's command-line reader wants `--key value` pairs.
    let builder = WebApplication.CreateBuilder(args |> Array.filter (fun arg -> arg <> "--fake"))
    let settings = settings args builder.Configuration

    let written =
        match settings.Fake with
        | None -> Backend.live ()
        | Some folder ->
            match FakeEngine.load folder with
            | Ok canned ->
                printfn $"Fake engine: canned pages from {folder} (pace {settings.FakePace}); no model calls."
                FakeEngine.create canned.Header.Title canned.Pages settings.FakePace
            | Error error -> failwith $"fake engine: {error}"

    Directory.CreateDirectory settings.StoriesFolder |> ignore
    let stories = Store.StoriesRoot settings.StoriesFolder

    let pictures =
        match settings.Pictures with
        | NoPictures -> Pictures.none ()
        | ComfyAt address ->
            printfn $"Pictures: ComfyUI at {address} (each page is shown first; its picture follows, or is logged as missing)."
            Pictures.engraver (Pictures.comfy stories address) (eprintfn "Pictures: %s")
        | FakePlates ->
            printfn "Pictures: the fake plate, a few seconds after each page (no GPU)."
            Pictures.engraver (Pictures.fake stories (TimeSpan.FromSeconds(8.0 * settings.FakePace))) (eprintfn "Pictures: %s")

    let services =
        { Stories = stories
          Backend = written
          Pictures = pictures }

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
    // Story assets (Phase 3 images, Phase 4 audio) by their page-relative path: /story-files/<id>/<path>. Revalidated
    // too: a torn-out page's replacement reuses its picture's path (pages/<n>.png).
    app.UseStaticFiles(
        StaticFileOptions(
            FileProvider = new PhysicalFileProvider(settings.StoriesFolder),
            RequestPath = PathString "/story-files",
            OnPrepareResponse = fun context -> context.Context.Response.Headers.CacheControl <- "no-cache"
        )
    )
    |> ignore
    app.UseRouting().UseGiraffe(endpoints services) |> ignore
    app.Run(settings.Urls)
    0
