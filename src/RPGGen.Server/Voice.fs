/// The narration read aloud (Phase 4, #14). A page's narration is cut into sentences as it streams (Speech.feed) and
/// each sentence is queued for the speaker: one bounded queue for the whole server (FullMode Wait: every sentence is
/// spoken, in order). The audio goes live to every browser on /api/voice and, once the page is stored, into
/// voice/<n>.wav and a voice.jsonl line (Store.appendVoice). A voice that cannot speak never costs the page: the page
/// stays silent and the reason goes to the server's log.
module RPGGen.Server.Voice

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.WebSockets
open System.Threading
open System.Threading.Channels
open System.Threading.Tasks
open FSharp.Control
open Giraffe
open RPGGen.Engine

// ---------- The relay: browsers listening on /api/voice ----------

/// What a browser is sent: JSON for each sentence begun and each page saved, dropped or left silent, and the PCM
/// (16-bit little-endian mono) of the sentence last begun as binary frames.
type Message =
    | Said of string
    | Pcm of byte array

/// The browsers listening, each with its own bounded queue: a slow or gone browser never holds up the voice (its queue
/// fills and it is let go). A shared concurrent sink (the CLAUDE.md exception to "no mutable state").
type Relay =
    private
        { Listeners: ConcurrentDictionary<Guid, Channel<Message>> }

let relay () = { Listeners = ConcurrentDictionary() }

/// Messages one listener may fall behind by before it is let go (about a minute of audio).
let private listenerRoom = 2048

/// A new listener: its key (for `leave`) and what it will be sent.
let listen (relay: Relay) =
    let channel =
        Channel.CreateBounded<Message>(BoundedChannelOptions(listenerRoom, FullMode = BoundedChannelFullMode.Wait))

    let key = Guid.NewGuid()
    relay.Listeners[key] <- channel
    key, channel.Reader

let leave (relay: Relay) (key: Guid) =
    match relay.Listeners.TryRemove key with
    | true, channel -> channel.Writer.TryComplete() |> ignore
    | _ -> ()

/// Send to every listener (never waiting: with FullMode Wait, TryWrite is false when the queue is full, where DropWrite
/// would drop quietly). One whose queue is full is let go (its socket closes; the page reconnects).
let private tell (relay: Relay) (message: Message) =
    for KeyValue(key, channel) in relay.Listeners do
        if not (channel.Writer.TryWrite message) then
            leave relay key

let private said (relay: Relay) (message: obj) = tell relay (Said(Json.serialize message))

// ---------- The voice ----------

type private Job =
    /// `dropped` fires when the page will not be stored: its sentences still queued are skipped.
    | Say of story: string * page: int * index: int * text: string * dropped: CancellationToken
    /// The page is stored: save what was said and complete the task.
    | Save of story: string * page: int * finished: TaskCompletionSource
    /// The page was not stored: forget what was said and complete the task.
    | Forget of story: string * page: int * finished: TaskCompletionSource

/// A page being spoken: its PCM so far (newest chunk first), and its timings.
type private Recording =
    {
        Rate: int
        Pcm: byte array list
        Sentences: int
        Failed: string option
        /// Seconds spent speaking, and from the first sentence asked for to its first sound.
        Speaking: float
        FirstSound: float option
    }

let private fresh =
    { Rate = Speech.defaultRate
      Pcm = []
      Sentences = 0
      Failed = None
      Speaking = 0.0
      FirstSound = None }

type Voice =
    private
        {
            Speaker: Speech.Speaker option
            Jobs: Channel<Job>
            Relay: Relay
            /// One GPU lane for the voice and the pictures: a sentence is spoken, or a picture drawn, never both at once
            /// (PLAN, VRAM: the voice unparked while FLUX.3 draws is over the ceiling).
            Lane: SemaphoreSlim
            /// The most a park may take before the picture is drawn regardless.
            ParkLimit: TimeSpan
        }

/// Sentences the queue holds before the narration waits for the speaker (FullMode Wait).
let private queueRoom = 64

/// The most one sentence may take to speak: half a minute, and a quarter second a character (VoxCPM2 speaks at about
/// real time, some 15 characters a second). Past it the page is left silent.
let sentenceDeadline (text: string) = TimeSpan.FromSeconds(30.0 + 0.25 * float text.Length)

let private newVoice (speaker: Speech.Speaker option) (relay: Relay) =
    { Speaker = speaker
      Jobs = Channel.CreateBounded<Job>(BoundedChannelOptions(queueRoom, FullMode = BoundedChannelFullMode.Wait))
      Relay = relay
      Lane = new SemaphoreSlim(1, 1)
      ParkLimit = TimeSpan.FromSeconds 30.0 }

/// No voice (`--voice off`): pages are stored and shown, and nothing is said.
let silent () = newVoice None (relay ())

let isOn (voice: Voice) = voice.Speaker.IsSome

/// Speak one sentence into the page's recording, sending its sound to the listeners as it comes.
let private say
    (voice: Voice)
    (speaker: Speech.Speaker)
    story
    page
    index
    (text: string)
    (dropped: CancellationToken)
    (recording: Recording)
    =
    task {
        do! voice.Lane.WaitAsync()

        try
            use deadline = CancellationTokenSource.CreateLinkedTokenSource dropped
            deadline.CancelAfter(sentenceDeadline text)
            let clock = Stopwatch.StartNew()

            match! speaker.Speak text (index = 0) deadline.Token with
            | Error error -> return { recording with Failed = Some error }
            | Ok speech ->
                said
                    voice.Relay
                    {| kind = "sentence"
                       story = story
                       page = page
                       index = index
                       text = text
                       rate = speech.Rate |}

                let! pcm, first =
                    speech.Pcm
                    |> TaskSeq.fold
                        (fun (pcm: byte array list, first: float option) chunk ->
                            tell voice.Relay (Pcm chunk)
                            chunk :: pcm, first |> Option.orElse (Some clock.Elapsed.TotalSeconds))
                        (recording.Pcm, None)

                return
                    { recording with
                        Rate = speech.Rate
                        Pcm = pcm
                        Sentences = recording.Sentences + 1
                        Speaking = recording.Speaking + clock.Elapsed.TotalSeconds
                        FirstSound = recording.FirstSound |> Option.orElse first }
        finally
            voice.Lane.Release() |> ignore
    }

/// Write the page's audio whole (Store.writeWhole: a temporary file moved into place, the move tried again while a
/// reader holds the old file), then its voice.jsonl line.
let private save (root: Store.StoriesRoot) story page (recording: Recording) =
    try
        let pcm = recording.Pcm |> List.rev |> Array.concat
        let relative = Store.voicePath page
        let path = Path.Combine(Store.folder root story, relative.Replace('/', Path.DirectorySeparatorChar))

        Store.writeWhole path (Array.append (Speech.wavHeader recording.Rate pcm.Length) pcm)

        let timings =
            [ yield "voice", Math.Round(recording.Speaking, 2)
              match recording.FirstSound with
              | Some first -> yield "voice-first", Math.Round(first, 2)
              | None -> () ]
            |> Map.ofList

        Store.appendVoice
            root
            story
            { Number = page
              Audio = relative
              Sentences = recording.Sentences
              Seconds = Math.Round(Speech.seconds recording.Rate pcm.LongLength, 2)
              Timings = timings }
        |> Result.map (fun () -> relative)
    with error ->
        Error error.Message

/// The speaker's one worker: each job in the order queued. Never throws (a job's failure is logged).
let private work (voice: Voice) (speaker: Speech.Speaker) (root: Store.StoriesRoot) (log: string -> unit) =
    voice.Jobs.Reader.ReadAllAsync()
    |> TaskSeq.foldAsync
        (fun (recordings: Map<string * int, Recording>) job ->
            task {
                try
                    match job with
                    | Say(story, page, index, text, dropped) ->
                        let recording = recordings.TryFind((story, page)) |> Option.defaultValue fresh

                        if recording.Failed.IsSome || dropped.IsCancellationRequested then
                            return recordings
                        else
                            let! spoken =
                                task {
                                    try
                                        return! say voice speaker story page index text dropped recording
                                    with error ->
                                        return
                                            { recording with
                                                Failed = Some error.Message }
                                }

                            return recordings.Add((story, page), spoken)
                    | Save(story, page, finished) ->
                        match recordings.TryFind((story, page)) with
                        | None -> finished.TrySetResult() |> ignore
                        | Some { Failed = Some error } ->
                            log $"story {story}, page {page}: no audio ({error})"

                            said
                                voice.Relay
                                {| kind = "silent"
                                   story = story
                                   page = page |}

                            finished.TrySetResult() |> ignore
                        | Some recording ->
                            match save root story page recording with
                            | Ok audio ->
                                said
                                    voice.Relay
                                    {| kind = "saved"
                                       story = story
                                       page = page
                                       audio = audio |}
                            | Error error ->
                                log $"story {story}, page {page}: audio spoken, but not saved ({error})"

                                said
                                    voice.Relay
                                    {| kind = "silent"
                                       story = story
                                       page = page |}

                            finished.TrySetResult() |> ignore

                        return recordings.Remove((story, page))
                    | Forget(story, page, finished) ->
                        if recordings.ContainsKey((story, page)) then
                            said
                                voice.Relay
                                {| kind = "dropped"
                                   story = story
                                   page = page |}

                        finished.TrySetResult() |> ignore
                        return recordings.Remove((story, page))
                with error ->
                    // The page goes first: a log that throws here stops the worker (closed, below), never the page.
                    match job with
                    | Save(_, _, finished)
                    | Forget(_, _, finished) -> finished.TrySetResult() |> ignore
                    | Say _ -> ()

                    log $"the voice's worker: {error.Message}"
                    return recordings
            })
        Map.empty

/// The worker's task, watched: a fault outside a job (each job has its own try/with) is logged, never lost (#193). The
/// task it gives never faults.
let watch (log: string -> unit) (worker: Task<'result>) : Task =
    task {
        try
            let! _ = worker
            ()
        with error ->
            try
                log $"the voice's worker stopped: {error.Message}; pages are no longer read aloud"
            with _ ->
                eprintfn $"Voice: the voice's worker stopped: {error.Message}"
    }

/// Once the worker has stopped, no one takes a job (#241): the queue is closed, so a page that queues a sentence or its
/// save from now on lets its reading go at once (forPage), and each page whose save or drop was still queued is let go
/// too. Its pages stay silent, and no turn waits on them for ever.
let private closed (voice: Voice) =
    voice.Jobs.Writer.TryComplete() |> ignore

    Seq.initInfinite ignore
    |> Seq.map (fun () ->
        match voice.Jobs.Reader.TryRead() with
        | true, job -> Some job
        | _ -> None)
    |> Seq.takeWhile Option.isSome
    |> Seq.choose id
    |> Seq.iter (function
        | Save(_, _, finished)
        | Forget(_, _, finished) -> finished.TrySetResult() |> ignore
        | Say _ -> ())

/// A voice speaking with `speaker`, saving into `root`; `log` hears why a page was left silent. Its one
/// worker runs for the server's life (`watch`ed); if it ever stops, the queue is `closed`.
let start (speaker: Speech.Speaker) (root: Store.StoriesRoot) (log: string -> unit) =
    let voice = newVoice (Some speaker) (relay ())

    (work voice speaker root log |> watch log).ContinueWith(fun (_: Task) -> closed voice) |> ignore

    voice

/// The voice with another limit on each park (30 s unless set; a park takes about half a second).
let withParkLimit (limit: TimeSpan) (voice: Voice) = { voice with ParkLimit = limit }

/// Run `draw` with the GPU to itself: after any sentence being spoken, with the voice parked (a park that fails is
/// logged, and the picture is drawn all the same). /speak brings the voice back on demand.
let quietWhile (voice: Voice) (log: string -> unit) (draw: unit -> Task<'result>) : Task<'result> =
    match voice.Speaker with
    | None -> draw ()
    | Some speaker ->
        task {
            do! voice.Lane.WaitAsync()

            try
                // Bounded: a sidecar that stalls must not hold the lane (and every turn) for ever.
                let! parked =
                    task {
                        use limit = new CancellationTokenSource(voice.ParkLimit)

                        try
                            return! (speaker.Park limit.Token).WaitAsync limit.Token
                        with error ->
                            return Error error.Message
                    }

                match parked with
                | Ok() -> ()
                | Error error -> log $"the voice could not be parked before a picture: {error}"

                return! draw ()
            finally
                voice.Lane.Release() |> ignore
        }

// ---------- One page's voice ----------

type private Heard =
    | Delta of string
    | Stored
    | NotStored

/// One page's narration on its way to the voice. `Hear` takes each streamed delta (it never waits); `Speak` says the
/// page is stored (the rest is said and saved: the task is done when it is); `Drop` that it was not (nothing is saved).
type PageVoice =
    { Hear: string -> unit
      Speak: unit -> Task
      Drop: unit -> Task }

let private nothing =
    { Hear = ignore
      Speak = fun () -> Task.CompletedTask
      Drop = fun () -> Task.CompletedTask }

/// The voice for page `page` of story `story`. Sentences are cut as the narration streams and go to the queue once the
/// page is stored: the server calls Speak after the page's picture (draw first; the GPU never holds the voice and the
/// image model at once, quietWhile).
let forPage (voice: Voice) (story: string) (page: int) : PageVoice =
    match voice.Speaker with
    | None -> nothing
    | Some _ ->
        let heard = Channel.CreateUnbounded<Heard>()
        // Fired by Drop: the page's sentences still queued are skipped, and the one being spoken is cut short.
        let dropping = new CancellationTokenSource()
        let finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

        let queue (index: int) (sentences: string list) =
            sentences
            |> List.mapi (fun offset text -> Say(story, page, index + offset, text, dropping.Token))
            |> TaskSeq.ofList
            |> TaskSeq.iterAsync (fun job -> task { do! voice.Jobs.Writer.WriteAsync job })

        // The page's sentences so far: the chunker, how many were queued, and those held back until the page is stored.
        let listening =
            heard.Reader.ReadAllAsync()
            |> TaskSeq.takeWhileInclusive (fun message -> message.IsDelta)
            |> TaskSeq.foldAsync
                (fun (chunker: Speech.Chunker, held: string list) message ->
                    task {
                        match message with
                        | Delta text ->
                            let chunker, sentences = Speech.feed chunker text
                            return chunker, held @ sentences
                        | Stored ->
                            do! queue 0 (held @ Speech.flush chunker)
                            do! voice.Jobs.Writer.WriteAsync(Save(story, page, finished)).AsTask()
                            return chunker, []
                        | NotStored ->
                            do! voice.Jobs.Writer.WriteAsync(Forget(story, page, finished)).AsTask()
                            return chunker, []
                    })
                (Speech.chunker, [])

        // A listening that fails (never expected) still lets the page go.
        listening.ContinueWith(fun (listened: Task<_>) ->
            if listened.IsFaulted then
                finished.TrySetResult() |> ignore)
        |> ignore

        let finish (message: Heard) =
            if heard.Writer.TryWrite message then
                heard.Writer.TryComplete() |> ignore

            finished.Task

        { Hear = fun text -> heard.Writer.TryWrite(Delta text) |> ignore
          Speak = fun () -> finish Stored
          Drop =
            fun () ->
                dropping.Cancel()
                finish NotStored }

// ---------- The fake speaker ----------

/// The fake engine's speaker (no GPU): a short soft tone for each sentence, made at real time scaled by `pace` (0:
/// at once), so Playwright can follow play, mute, replay and paging back.
let fake (pace: float) : Speech.Speaker =
    let rate = Speech.defaultRate
    let chunkSeconds = 0.1
    let chunks = 4
    let samplesPerChunk = int (float rate * chunkSeconds)

    let tone (chunk: int) =
        Array.init samplesPerChunk (fun sample ->
            let at = float (chunk * samplesPerChunk + sample) / float rate
            let value = int16 (3000.0 * sin (2.0 * Math.PI * 220.0 * at))
            BitConverter.GetBytes value)
        |> Array.concat

    let speak (_: string) (_: bool) (ct: CancellationToken) =
        let pcm =
            taskSeq {
                for chunk in 0 .. chunks - 1 do
                    if pace > 0.0 then
                        do! Task.Delay(TimeSpan.FromSeconds(chunkSeconds * pace), ct)

                    yield tone chunk
            }

        Task.FromResult(
            Ok
                { Speech.Speech.Rate = rate
                  Speech.Speech.Pcm = pcm }
        )

    { Speak = speak
      Park = fun _ -> Task.FromResult(Ok())
      Unpark = fun _ -> Task.FromResult(Ok()) }

// ---------- The browser's socket ----------

/// Read (and ignore) what the browser sends until it closes the socket.
let rec private drain (socket: WebSocket) (buffer: byte array) (ct: CancellationToken) : Task =
    task {
        let! received = socket.ReceiveAsync(ArraySegment buffer, ct)

        if received.MessageType <> WebSocketMessageType.Close then
            do! drain socket buffer ct
    }

/// GET /api/voice as a WebSocket: every page's sound as it is spoken, for whichever story the page has open. The
/// first message says whether the voice is on.
let socket (voice: Voice) : HttpHandler =
    fun next ctx ->
        task {
            if not ctx.WebSockets.IsWebSocketRequest then
                return! (setStatusCode 400 >=> text "a WebSocket only") next ctx
            else
                use! socket = ctx.WebSockets.AcceptWebSocketAsync()
                let key, messages = listen voice.Relay
                let ct = ctx.RequestAborted

                try
                    try
                        let hello = Json.serialize {| kind = "hello"; on = isOn voice |}

                        do!
                            socket.SendAsync(
                                ArraySegment(Text.Encoding.UTF8.GetBytes hello),
                                WebSocketMessageType.Text,
                                true,
                                ct
                            )

                        // Sending ends when this listener is let go (its queue closed) or, once the browser has
                        // closed, when `stop` is cancelled; a send already begun is finished first.
                        use stop = CancellationTokenSource.CreateLinkedTokenSource ct

                        let sending =
                            messages.ReadAllAsync(stop.Token)
                            |> TaskSeq.iterAsync (fun message ->
                                task {
                                    match message with
                                    | Said json ->
                                        do!
                                            socket.SendAsync(
                                                ArraySegment(Text.Encoding.UTF8.GetBytes json),
                                                WebSocketMessageType.Text,
                                                true,
                                                ct
                                            )
                                    | Pcm bytes ->
                                        do! socket.SendAsync(ArraySegment bytes, WebSocketMessageType.Binary, true, ct)
                                })

                        let receiving = drain socket (Array.zeroCreate 1024) ct
                        let! _ = Task.WhenAny(sending, receiving)
                        // A WebSocket takes one send at a time, and the close is a send: the sending loop ends first.
                        stop.Cancel()

                        try
                            do! sending
                        with _ ->
                            ()

                        // Answer the browser's close (the state is CloseReceived then), or close first and give the
                        // browser a moment to answer.
                        if socket.State = WebSocketState.Open || socket.State = WebSocketState.CloseReceived then
                            do! socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None)

                        let! _ = Task.WhenAny(receiving, Task.Delay(TimeSpan.FromSeconds 5.0, ct))
                        ()
                    with _ ->
                        () // the browser went away
                finally
                    leave voice.Relay key

                return Some ctx
        }
