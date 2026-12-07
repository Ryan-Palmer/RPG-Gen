module RPGGen.Server.Program

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Channels
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.Extensions.Hosting
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine

type TurnRequest = { Input: string }

type StoryView =
    { Header: StoryHeader
      Pages: Page list
      Sheet: string } // Phase 1: the state slice as text; Phase 2 renders proper sheets

let repoRoot =
    let rec up (d: DirectoryInfo) =
        if File.Exists(Path.Combine(d.FullName, "RPGGen.slnx")) then d.FullName
        else
            match d.Parent with
            | null -> Directory.GetCurrentDirectory()
            | p -> up p

    up (DirectoryInfo(AppContext.BaseDirectory))

let store = Store.Store(Path.Combine(repoRoot, "stories"))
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

let problem status (msg: string) : HttpHandler =
    setStatusCode status >=> json {| error = msg |}

let view (story: Store.Story) =
    { Header = story.Header
      Pages = story.Pages
      Sheet = Prompts.stateSlice story.World [] }

let listStories: HttpHandler = fun next ctx -> json (store.List()) next ctx

let getStory (id: string) : HttpHandler =
    fun next ctx ->
        match store.Load id with
        | Ok s -> json (view s) next ctx
        | Error e -> problem 404 e next ctx

/// Server-sent events: one `event: <Case>` + `data: <json>` per pipeline event.
let private sse (ctx: HttpContext) (run: (Pipeline.TurnEvent -> unit) -> Task<Result<Page, string>>) =
    task {
        ctx.Response.ContentType <- "text/event-stream"
        ctx.Response.Headers.CacheControl <- "no-cache"
        let channel = Channel.CreateUnbounded<Pipeline.TurnEvent>()
        let work = task {
            try
                let! r = run (channel.Writer.TryWrite >> ignore)
                match r with
                | Error e -> channel.Writer.TryWrite(Pipeline.Failed e) |> ignore
                | Ok _ -> ()
            with e ->
                channel.Writer.TryWrite(Pipeline.Failed e.Message) |> ignore
            channel.Writer.Complete()
        }

        let mutable more = true

        while more do
            let! ok = channel.Reader.WaitToReadAsync(ctx.RequestAborted)

            if not ok then
                more <- false
            else
                let mutable item = Unchecked.defaultof<Pipeline.TurnEvent>

                while channel.Reader.TryRead(&item) do
                    let payload = Json.serialize item
                    let name = (JsonDocument.Parse(payload).RootElement.EnumerateObject() |> Seq.head).Name
                    do! ctx.Response.WriteAsync($"event: {name}\ndata: {payload}\n\n")
                    do! ctx.Response.Body.FlushAsync()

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

            store.Create header
            ctx.Response.Headers["X-Story-Id"] <- header.Id

            do!
                sse ctx (fun emit ->
                    task {
                        let! r = Pipeline.opening engine Samples.compass emit ctx.RequestAborted

                        match r with
                        | Ok p -> store.Append(header.Id, p)
                        | Error _ -> ()

                        return r
                    })

            return Some ctx
        }

let takeTurn (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! req = ctx.BindJsonAsync<TurnRequest>()
            let input = (if obj.ReferenceEquals(req, null) then "" else req.Input).Trim()

            if input = "" then
                return! problem 400 "say what the party does" next ctx
            else
                match store.Load id with
                | Error e -> return! problem 404 e next ctx
                | Ok story ->
                    let gate = lockFor id

                    if not (gate.Wait 0) then
                        return! problem 409 "a turn is already being written" next ctx
                    else
                        try
                            do!
                                sse ctx (fun emit ->
                                    task {
                                        let! r = Pipeline.turn engine story.Header story.Pages input emit ctx.RequestAborted

                                        match r with
                                        | Ok p -> store.Append(id, p)
                                        | Error _ -> ()

                                        return r
                                    })

                            return Some ctx
                        finally
                            gate.Release() |> ignore
        }

let undo (id: string) : HttpHandler =
    fun next ctx ->
        match store.TearOut id with
        | Ok() -> getStory id next ctx
        | Error e -> problem 400 e next ctx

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
