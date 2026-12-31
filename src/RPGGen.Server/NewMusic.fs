/// New music between turns (#320, docs/design/music-refresh.md): a reader who asks for another tune also asks for one new
/// clip of that mood. It is made while no request needs the GPU, and a request that does stops it at once.
module RPGGen.Server.NewMusic

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open RPGGen.Core.MusicMoods
open RPGGen.Engine

/// What came of one try.
type Outcome =
    | Made
    /// It did not begin: it is tried again at the next quiet time.
    | NotNow of reason: string
    /// It began and failed: another press asks again.
    | Failed of reason: string

/// Make one clip of a mood. `idle` is called once the GPU computes nothing for it, though its memory may still be
/// coming back.
type Composer = MusicMood -> (unit -> unit) -> CancellationToken -> Task<Outcome>

/// ComfyUI at `address`, saving into `folder`. The voice stays parked and no picture begins until the memory is back.
let composer
    (voice: Voice.Voice)
    (client: Comfy.Client)
    (gpuUsed: CancellationToken -> Task<Result<int, string>>)
    (folder: string)
    (log: Log.Note -> unit)
    : Composer =
    fun mood idle ct ->
        Voice.parkedWhile voice ct (fun parked ->
            task {
                let! before =
                    match parked with
                    | Error error -> Task.FromResult(Error $"the voice could not be parked: {error}")
                    | Ok() -> gpuUsed ct

                match before with
                | Error error -> return NotNow error
                | Ok before when before + Music.neededMiB > Gpu.targetMiB ->
                    return NotNow $"{before} MiB in use, and a clip may need {Music.neededMiB} more"
                | Ok before ->
                    let clip = Music.nextClip folder mood
                    let file = Music.fileName clip

                    // What it throws (a full disk) is a failed clip: the music model must still leave the GPU.
                    let! made =
                        task {
                            try
                                let! made =
                                    Music.make
                                        client
                                        gpuUsed
                                        Gpu.targetMiB
                                        (Path.Combine(folder, file))
                                        (Music.graph clip)
                                        ct

                                return made |> Result.bind (fun _ -> Music.keepNew folder clip)
                            with error ->
                                return Error error.Message
                        }

                    idle ()

                    let outcome =
                        match made with
                        | Ok() -> Made
                        | Error error -> Failed $"{file}: {error}"

                    let! freed = Illustrate.freeAndSettle client gpuUsed (Ok before)

                    freed
                    |> Result.map ignore
                    |> Result.defaultWith (fun error -> log (Log.because "ComfyUI did not free its memory" error))

                    return outcome
            })

/// `composer` with ComfyUI at `address` and nvidia-smi's readings. ComfyUI is freed first: a server stopped during a clip
/// leaves the music model there, and nothing else would.
let comfy (voice: Voice.Voice) (address: Uri) (folder: string) (log: Log.Note -> unit) : Composer =
    let client =
        Comfy.client
            (new HttpClient())
            { Comfy.defaults with
                Address = address }

    Comfy.free client CancellationToken.None |> ignore
    composer voice client Gpu.used folder log

/// The clip being made: what stops it, and done once the GPU computes nothing for it.
type private Making =
    { Stop: CancellationTokenSource
      Idle: TaskCompletionSource }

type private State =
    {
        /// Requests under way that may use the GPU.
        Requests: int
        Wanted: MusicMood option
        Making: Making option
    }

/// Its state changes only under a lock (the CLAUDE.md exception to "no mutable state": shared by every request).
type Maker =
    private
        { Composer: Composer
          Log: Log.Note -> unit
          State: State ref }

let maker (composer: Composer) (log: Log.Note -> unit) =
    { Composer = composer
      Log = log
      State =
        ref
            { Requests = 0
              Wanted = None
              Making = None } }

/// The state before `change`.
let private update (maker: Maker) (change: State -> State) =
    lock maker.State (fun () ->
        let before = maker.State.Value
        maker.State.Value <- change before
        before)

/// Begin the wanted clip if nothing needs the GPU and none is being made.
let rec private begin' (maker: Maker) : unit =
    let making =
        { Stop = new CancellationTokenSource()
          Idle = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) }

    let begins (state: State) = state.Requests = 0 && state.Making.IsNone && state.Wanted.IsSome

    let before =
        update maker (fun state -> if begins state then { state with Making = Some making } else state)

    match before.Wanted with
    | Some mood when begins before -> Task.Run(Func<Task>(fun () -> compose maker mood making)) |> ignore
    | _ -> ()

and private compose (maker: Maker) (mood: MusicMood) (making: Making) =
    task {
        let! outcome =
            task {
                use span = Telemetry.workSpan "newmusic"
                span.Tag("rpggen.mood", key mood)

                try
                    let! outcome = maker.Composer mood (making.Idle.TrySetResult >> ignore) making.Stop.Token

                    if not outcome.IsMade then
                        span.Fail "none was made"

                    return outcome
                with error ->
                    span.Fail "none was made"
                    return Failed error.Message
            }

        making.Idle.TrySetResult() |> ignore
        let stopped = making.Stop.IsCancellationRequested

        // Before the log is told: were it to throw, no clip would ever be made again.
        update maker (fun state ->
            { state with
                Making = None
                Wanted = state.Wanted |> Option.filter (fun _ -> not outcome.IsMade && (stopped || outcome.IsNotNow)) })
        |> ignore

        // The request that stopped it may be over already.
        if stopped then
            begin' maker

        match outcome with
        | Made -> maker.Log(Log.news $"a new clip for {key mood}")
        | _ when stopped -> ()
        | NotNow reason -> maker.Log(Log.because $"no new clip for {key mood} yet" reason)
        | Failed reason -> maker.Log(Log.because $"no new clip for {key mood}" reason)
    }

/// The reader would like a new clip of this mood. One is wanted at a time: a press while it is made adds nothing, and one
/// before that changes the mood.
let want (mood: MusicMood) (maker: Maker) =
    update maker (fun state -> if state.Making.IsSome then state else { state with Wanted = Some mood })
    |> ignore

    begin' maker

/// The longest a request waits for a clip to stop: Comfy's own limit for that, and a little.
let private longestWait = TimeSpan.FromSeconds 6.0

/// Run a request that may use the GPU: a clip being made stops first, and none begins until the request is over.
let during (maker: Maker) (request: unit -> Task) : Task =
    task {
        let before =
            update maker (fun state ->
                { state with
                    Requests = state.Requests + 1 })

        try
            match before.Making with
            | Some making ->
                making.Stop.Cancel()
                let! _ = Task.WhenAny(making.Idle.Task, Task.Delay longestWait)
                ()
            | None -> ()

            do! request ()
        finally
            update maker (fun state ->
                { state with
                    Requests = state.Requests - 1 })
            |> ignore

            begin' maker
    }

/// Whether a request may use the GPU: the quill's suggestions, and all that change or ask something but those known to
/// be code alone (the music's votes, the character library, a trader's counter but not the portrait painted there, the checks of words and forms). Dictation
/// counts: a turn follows it. A turn's request lasts until its page is finished: picture, reading, chronicle and plot step.
let usesGpu (request: HttpRequest) =
    let path = request.Path.Value |> Option.ofObj |> Option.defaultValue ""

    if HttpMethods.IsGet request.Method then
        path.EndsWith "/suggestions"
    else
        not (
            path.StartsWith "/api/music/"
            || path.StartsWith "/api/characters"
            || [ "/counter"; "/counter/terms"; "/counter/offer"; "/counter/undo" ]
               |> List.exists (fun route -> path.EndsWith route)
            || path.EndsWith "/check"
        )

/// `during` as middleware, ahead of the routes.
let giveWay (maker: Maker) (app: IApplicationBuilder) =
    app.Use(
        Func<HttpContext, RequestDelegate, Task>(fun ctx next ->
            if usesGpu ctx.Request then during maker (fun () -> next.Invoke ctx) else next.Invoke ctx)
    )
