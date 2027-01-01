/// New music between turns (#320, docs/design/music-refresh.md): a reader who asks for another tune also asks for one new
/// clip of that mood. It is made while no request needs the GPU, and a request that does stops it at once. The character
/// library's portraits (#634, `Faces`) are painted in the same quiet, one at a time, behind any clip.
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

/// Paint the portrait of the next one in the character library who has none: what came of it, or None when everybody has one.
/// Its `Failed` is for that one alone, whom it does not try again. `idle` as a composer's.
type Painter = (unit -> unit) -> CancellationToken -> Task<Outcome option>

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

/// The clip or portrait being made: what stops it, and done once the GPU computes nothing for it.
type private Making =
    { IsFace: bool
      Stop: CancellationTokenSource
      Idle: TaskCompletionSource }

/// The portraits that the library lacks.
type private Faces =
    /// Everybody has one.
    | Seen
    /// Somebody may have none.
    | Sought
    /// The painter is at it, and nobody has asked since.
    | AtWork
    /// The painter could not begin: again after the next request.
    | Later

type private State =
    {
        /// Requests under way that may use the GPU.
        Requests: int
        Wanted: MusicMood option
        Faces: Faces
        Making: Making option
    }

/// Its state changes only under a lock (the CLAUDE.md exception to "no mutable state": shared by every request).
type Maker =
    private
        { Composer: Composer
          Painter: Painter option
          Log: Log.Note -> unit
          State: State ref }

let maker (composer: Composer) (log: Log.Note -> unit) =
    { Composer = composer
      Painter = None
      Log = log
      State =
        ref
            { Requests = 0
              Wanted = None
              Faces = Sought
              Making = None } }

/// The maker, also painting the library's portraits. `seekFaces` begins it.
let withPainter (painter: Painter) (maker: Maker) = { maker with Painter = Some painter }

/// The state before `change`.
let private update (maker: Maker) (change: State -> State) =
    lock maker.State (fun () ->
        let before = maker.State.Value
        maker.State.Value <- change before
        before)

/// Begin the wanted clip, or else the next portrait, if nothing needs the GPU and nothing is being made.
let rec private begin' (maker: Maker) : unit =
    let making isFace =
        { IsFace = isFace
          Stop = new CancellationTokenSource()
          Idle = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) }

    let isQuiet (state: State) = state.Requests = 0 && state.Making.IsNone
    let clip, face = making false, making true
    let paints (state: State) = state.Wanted.IsNone && state.Faces = Sought && maker.Painter.IsSome

    let before =
        update maker (fun state ->
            if not (isQuiet state) then
                state
            elif state.Wanted.IsSome then
                { state with Making = Some clip }
            elif paints state then
                { state with
                    Making = Some face
                    Faces = AtWork }
            else
                state)

    match before.Wanted, maker.Painter with
    | Some mood, _ when isQuiet before -> Task.Run(Func<Task>(fun () -> compose maker mood clip)) |> ignore
    | None, Some painter when isQuiet before && paints before ->
        Task.Run(Func<Task>(fun () -> paint maker painter face)) |> ignore
    | _ -> ()

and private paint (maker: Maker) (painter: Painter) (making: Making) =
    task {
        let! outcome =
            task {
                try
                    return! painter (making.Idle.TrySetResult >> ignore) making.Stop.Token
                with error ->
                    return Some(NotNow error.Message)
            }

        making.Idle.TrySetResult() |> ignore

        let next =
            match outcome with
            | _ when making.Stop.IsCancellationRequested -> Sought
            | None -> Seen
            | Some(NotNow _) -> Later
            | Some(Made | Failed _) -> Sought

        update maker (fun state ->
            { state with
                Making = None
                Faces = if state.Faces = AtWork then next else state.Faces })
        |> ignore

        begin' maker

        // Nobody is told of one that could not begin: ComfyUI may just be off.
        match outcome with
        | Some(Failed reason) when not making.Stop.IsCancellationRequested ->
            maker.Log(Log.because "no picture between turns" reason)
        | _ -> ()
    }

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

        // The request that stopped it may be over already, and a portrait may have waited for it. A clip that could not begin waits
        // for the next request.
        if stopped || not outcome.IsNotNow then
            begin' maker

        match outcome with
        | Made -> maker.Log(Log.news $"a new clip for {key mood}")
        | _ when stopped -> ()
        | NotNow reason -> maker.Log(Log.because $"no new clip for {key mood} yet" reason)
        | Failed reason -> maker.Log(Log.because $"no new clip for {key mood}" reason)
    }

/// The reader would like a new clip of this mood. One is wanted at a time: a press while it is made adds nothing, and one
/// before that changes the mood. A portrait being painted gives way to it.
let want (mood: MusicMood) (maker: Maker) =
    let before =
        update maker (fun state ->
            if state.Making |> Option.exists (_.IsFace >> not) then state else { state with Wanted = Some mood })

    before.Making |> Option.filter _.IsFace |> Option.iter _.Stop.Cancel()

    begin' maker

/// The library may have somebody without a portrait: look, in the next quiet time.
let seekFaces (maker: Maker) =
    update maker (fun state -> { state with Faces = Sought }) |> ignore
    begin' maker

/// Is a portrait on its way, once it is quiet?
let isPainting (maker: Maker) =
    let faces = lock maker.State (fun () -> maker.State.Value.Faces)
    maker.Painter.IsSome && (faces = Sought || faces = AtWork)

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
                    Requests = state.Requests - 1
                    Faces = if state.Faces = Later then Sought else state.Faces })
            |> ignore

            begin' maker
    }

/// Whether a request may use the GPU: the quill's suggestions, and all that change or ask something but those known to
/// be code alone (the music's votes, the character library but not the sketch and the voices made on its form, a trader's counter but not
/// the portrait painted there, the checks of words and forms). Dictation
/// counts: a turn follows it. A turn's request lasts until its page is finished: picture, reading, chronicle and plot step.
let usesGpu (request: HttpRequest) =
    let path = request.Path.Value |> Option.ofObj |> Option.defaultValue ""

    if HttpMethods.IsGet request.Method then
        path.EndsWith "/suggestions"
    else
        not (
            path.StartsWith "/api/music/"
            || path.StartsWith "/api/characters"
               && path <> "/api/characters/sketch"
               && path <> "/api/characters/voices"
               && path <> "/api/characters/voices/recorded"
            || [ "/counter"; "/counter/terms"; "/counter/offer"; "/counter/undo" ]
               |> List.exists (fun route -> path.EndsWith route)
            || path.EndsWith "/check"
            || path.Contains "/things/"
        )

/// `during` as middleware, ahead of the routes.
let giveWay (maker: Maker) (app: IApplicationBuilder) =
    app.Use(
        Func<HttpContext, RequestDelegate, Task>(fun ctx next ->
            if usesGpu ctx.Request then during maker (fun () -> next.Invoke ctx) else next.Invoke ctx)
    )
