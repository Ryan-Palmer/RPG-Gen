/// The narration read aloud (Phase 4, #14). Once a page is stored and its picture drawn it is
/// queued for the one speaker: who speaks each quote is asked (#46), the page is cut into sentences (Speech.lines), and
/// each is spoken, by the narrator or in the voice of the person speaking. The audio goes live to every browser on
/// /api/voice and, once whole, into voice/<n>.wav and a voice.jsonl line (Store.appendVoice). A voice that cannot speak never costs the page: the page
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
open RPGGen.Core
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

/// Who speaks the quotes of the last of these pages, each a person outside the party (#46, SideQuestions.voicedQuotes).
type Who = Page list -> CancellationToken -> Task<(Speakers.Quote * Character) list>

/// One stored page to read aloud: the story's pages up to it. The task is done when it is read and saved, or silent.
type private Reading =
    { Story: string
      Pages: Page list
      Finished: TaskCompletionSource }

/// A page being spoken: its PCM so far (newest chunk first), and its timings.
type private Recording =
    {
        Rate: int
        Pcm: byte array list
        Sentences: int
        /// Seconds spent speaking, and from the first sentence asked for to its first sound.
        Speaking: float
        FirstSound: float option
    }

let private fresh =
    { Rate = Speech.defaultRate
      Pcm = []
      Sentences = 0
      Speaking = 0.0
      FirstSound = None }

type Voice =
    private
        {
            Speaker: Speech.Speaker option
            Readings: Channel<Reading>
            Relay: Relay
            /// One GPU lane for the voice and the pictures: a sentence is spoken, or a picture drawn, never both at once
            /// (PLAN, VRAM: the voice unparked while FLUX.3 draws is over the ceiling).
            Lane: SemaphoreSlim
            /// The most a park may take before the picture is drawn regardless.
            ParkLimit: TimeSpan
        }

/// The most one sentence may take to speak: half a minute, and a quarter second a character (VoxCPM2 speaks at about
/// real time, some 15 characters a second). Past it the page is left silent.
let sentenceDeadline (text: string) = TimeSpan.FromSeconds(30.0 + 0.25 * float text.Length)

/// The most the speaker questions of one page may take; past it the narrator reads the whole page.
let private whoDeadline = TimeSpan.FromSeconds 30.0

let private newVoice (speaker: Speech.Speaker option) (relay: Relay) =
    { Speaker = speaker
      Readings = Channel.CreateUnbounded<Reading>()
      Relay = relay
      Lane = new SemaphoreSlim(1, 1)
      ParkLimit = TimeSpan.FromSeconds 30.0 }

/// No voice (`--voice off`): pages are stored and shown, and nothing is said.
let silent () = newVoice None (relay ())

let isOn (voice: Voice) = voice.Speaker.IsSome

/// Run `work` with the GPU lane held.
let private inLane (voice: Voice) (work: unit -> Task<'result>) =
    task {
        do! voice.Lane.WaitAsync()

        try
            return! work ()
        finally
            voice.Lane.Release() |> ignore
    }

/// Speak one sentence into the page's recording, sending its sound to the listeners as it comes. A clip the speaker
/// cannot use costs only the voice: the narrator says the line.
let private say
    (voice: Voice)
    (speaker: Speech.Speaker)
    (log: string -> unit)
    story
    page
    (recording: Recording)
    (text: string, clip: Speech.Clip option)
    =
    inLane voice (fun () ->
        task {
            use deadline = new CancellationTokenSource(sentenceDeadline text)
            let clock = Stopwatch.StartNew()

            let speakAs clip = speaker.Speak text clip (recording.Sentences = 0) deadline.Token

            let! spoken =
                task {
                    match! speakAs clip with
                    | Error error when clip.IsSome ->
                        log $"story {story}, page {page}: the narrator says a line ({error})"
                        return! speakAs None
                    | answer -> return answer
                }

            match spoken with
            | Error error -> return Error error
            | Ok speech ->
                said
                    voice.Relay
                    {| kind = "sentence"
                       story = story
                       page = page
                       index = recording.Sentences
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
                    Ok
                        { Rate = speech.Rate
                          Pcm = pcm
                          Sentences = recording.Sentences + 1
                          Speaking = recording.Speaking + clock.Elapsed.TotalSeconds
                          FirstSound = recording.FirstSound |> Option.orElse first }
        })

/// Write the page's audio whole (Store.writeWhole: a temporary file moved into place, the move tried again while a
/// reader holds the old file), then its voice.jsonl line.
let private save (root: Store.StoriesRoot) story page (recording: Recording) =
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

/// A person's frozen voice (#46): their clip in the story folder, designed from their look and kept the first time they
/// speak. Error: they have none, and the narrator speaks for them on this page (the next page tries again).
let private clipOf
    (voice: Voice)
    (speaker: Speech.Speaker)
    (root: Store.StoriesRoot)
    story
    (sounds: string option)
    (person: Character)
    : Task<Result<Speech.Clip, string>> =
    task {
        let path =
            Path.Combine(Store.folder root story, (Clips.path person).Replace('/', Path.DirectorySeparatorChar))

        let clip wav : Speech.Clip = { Text = Clips.words; Wav = wav }

        if File.Exists path then
            return Ok(clip (File.ReadAllBytes path))
        else
            match Clips.description sounds person with
            | None -> return Error "no look to make a voice from yet"
            | Some description ->
                use deadline = new CancellationTokenSource(sentenceDeadline Clips.words)

                match! inLane voice (fun () -> speaker.Design description Clips.words deadline.Token) with
                | Error error -> return Error error
                | Ok wav ->
                    Store.writeWhole path wav
                    return Ok(clip wav)
    }

/// Delete the voices of people no longer in the story (after a tear-out, #46), so someone new of that name gets their own.
let pruneClips (root: Store.StoriesRoot) (story: Store.Story) : Result<unit, string> =
    try
        let clips = Path.Combine(Store.folder root story.Header.Id, Clips.folder)
        let kept = Clips.allPaths story.Pages

        if Directory.Exists clips then
            for file in Directory.GetFiles(clips, "*.wav") do
                if not (kept.Contains $"{Clips.folder}/{Path.GetFileName file}") then
                    File.Delete file

        Ok()
    with error ->
        Error $"a voice could not be deleted ({error.Message})"

/// The page cut into sentences, each with the clip it is spoken in (None: the narrator). Whatever fails here, the
/// narrator reads the lines it could not give a voice to, and `log` hears why.
let private linesOf voice speaker (who: Who) root (log: string -> unit) story (pages: Page list) =
    task {
        let narration = (List.last pages).Narration

        try
            use deadline = new CancellationTokenSource(whoDeadline)
            let! spoken = who pages deadline.Token

            let! clips =
                spoken
                |> List.groupBy (snd >> Clips.path)
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (path, lines) ->
                    task {
                        let person = snd lines.Head
                        let sounds = lines |> List.tryPick (fst >> Speakers.sounds narration)

                        match! clipOf voice speaker root story sounds person with
                        | Ok clip -> return Some(path, clip)
                        | Error error ->
                            log $"story {story}: the narrator speaks for {Id.character person.Id} ({error})"
                            return None
                    })
                |> TaskSeq.toListAsync

            let clips = clips |> List.choose id |> Map.ofList

            let voiced =
                spoken
                |> List.choose (fun (quote, person) ->
                    clips.TryFind(Clips.path person) |> Option.map (fun clip -> quote, clip))

            return Speech.lines voiced narration
        with error ->
            log $"story {story}: the narrator reads every line ({error.Message})"
            return Speech.lines [] narration
    }

/// Read one page aloud and save it. Error says why the page is silent.
let private read voice speaker who root log (reading: Reading) =
    task {
        let page = (List.last reading.Pages).Number
        let! lines = linesOf voice speaker who root log reading.Story reading.Pages

        let! recorded =
            lines
            |> TaskSeq.ofList
            |> TaskSeq.foldAsync
                (fun recorded line ->
                    match recorded with
                    | Error _ -> Task.FromResult recorded
                    | Ok recording -> say voice speaker log reading.Story page recording line)
                (Ok fresh)

        return recorded |> Result.bind (save root reading.Story page)
    }

/// The speaker's one worker: each page in the order queued. A page's failure is logged, and leaves it silent.
let private work (voice: Voice) (speaker: Speech.Speaker) (who: Who) (root: Store.StoriesRoot) (log: string -> unit) =
    voice.Readings.Reader.ReadAllAsync()
    |> TaskSeq.iterAsync (fun reading ->
        task {
            try
                let page = (List.last reading.Pages).Number

                let! outcome =
                    task {
                        try
                            return! read voice speaker who root log reading
                        with error ->
                            return Error error.Message
                    }

                match outcome with
                | Ok audio ->
                    said
                        voice.Relay
                        {| kind = "saved"
                           story = reading.Story
                           page = page
                           audio = audio |}
                | Error error ->
                    said
                        voice.Relay
                        {| kind = "silent"
                           story = reading.Story
                           page = page |}

                    log $"story {reading.Story}, page {page}: no audio ({error})"
            finally
                reading.Finished.TrySetResult() |> ignore
        })

/// The worker's task, watched: a fault outside a page's reading (its own try/with) is logged, never lost (#193). The
/// task it gives never faults.
let watch (log: string -> unit) (worker: Task) : Task =
    task {
        try
            do! worker
        with error ->
            try
                log $"the voice's worker stopped: {error.Message}; pages are no longer read aloud"
            with _ ->
                eprintfn $"Voice: the voice's worker stopped: {error.Message}"
    }

/// Once the worker has stopped, no one takes a reading (#241): the queue is closed, so a page read from now on is let
/// go at once (readPage), and each page still queued is let go too. They stay silent, and no turn waits on them for ever.
let private closed (voice: Voice) =
    voice.Readings.Writer.TryComplete() |> ignore

    Seq.initInfinite ignore
    |> Seq.map (fun () ->
        match voice.Readings.Reader.TryRead() with
        | true, reading -> Some reading
        | _ -> None)
    |> Seq.takeWhile Option.isSome
    |> Seq.choose id
    |> Seq.iter (fun reading -> reading.Finished.TrySetResult() |> ignore)

/// A voice speaking with `speaker`, saving into `root`; `who` says who speaks each quote, and `log` hears why a page or
/// a person was left without a voice. Its one worker runs for the server's life (`watch`ed); if it ever stops, the
/// queue is `closed`.
let start (speaker: Speech.Speaker) (who: Who) (root: Store.StoriesRoot) (log: string -> unit) =
    let voice = newVoice (Some speaker) (relay ())

    (work voice speaker who root log |> watch log).ContinueWith(fun (_: Task) -> closed voice) |> ignore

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

/// Read the last of `pages`, just stored, aloud. The server calls this after the page's picture (draw first; the GPU
/// never holds the voice and the image model at once, quietWhile). Done when the page is read and saved, or silent.
let readPage (voice: Voice) (story: string) (pages: Page list) : Task =
    let reading =
        { Story = story
          Pages = pages
          Finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) }

    if voice.Speaker.IsSome && voice.Readings.Writer.TryWrite reading then
        reading.Finished.Task
    else
        Task.CompletedTask

// ---------- The fake speaker ----------

/// The fake engine's speaker (no GPU): a short soft tone for each sentence, made at real time scaled by `pace` (0:
/// at once), so Playwright can follow play, mute, replay and paging back. The narrator is 220 Hz; each designed voice
/// (#46) is a higher tone of its own, from the look it was made from.
let fake (pace: float) : Speech.Speaker =
    let rate = Speech.defaultRate
    let chunkSeconds = 0.1
    let chunks = 4
    let samplesPerChunk = int (float rate * chunkSeconds)

    let tone (pitch: float) (chunk: int) =
        Array.init samplesPerChunk (fun sample ->
            let at = float (chunk * samplesPerChunk + sample) / float rate
            let value = int16 (3000.0 * sin (2.0 * Math.PI * pitch * at))
            BitConverter.GetBytes value)
        |> Array.concat

    /// One of sixteen tones from 330 Hz up, the same for the same bytes.
    let pitchOf (bytes: byte array) = 330.0 + 30.0 * float ((bytes |> Array.sumBy int64) % 16L)

    let speak (_: string) (clip: Speech.Clip option) (_: bool) (ct: CancellationToken) =
        let pitch = clip |> Option.map (_.Wav >> pitchOf) |> Option.defaultValue 220.0

        let pcm =
            taskSeq {
                for chunk in 0 .. chunks - 1 do
                    if pace > 0.0 then
                        do! Task.Delay(TimeSpan.FromSeconds(chunkSeconds * pace), ct)

                    yield tone pitch chunk
            }

        Task.FromResult(
            Ok
                { Speech.Speech.Rate = rate
                  Speech.Speech.Pcm = pcm }
        )

    let design (description: string) (_: string) (_: CancellationToken) =
        let pcm = tone (pitchOf (Text.Encoding.UTF8.GetBytes description)) 0
        Task.FromResult(Ok(Array.append (Speech.wavHeader rate pcm.Length) pcm))

    { Speak = speak
      Design = design
      Park = fun _ -> Task.FromResult(Ok())
      Unpark = fun _ -> Task.FromResult(Ok()) }

/// The fake engine's speakers (no model): every quote is the first person outside the party who could speak it.
let fakeWho: Who =
    fun pages _ ->
        let party = (Evolve.ofPages pages).Party

        Speakers.people pages
        |> List.tryFind (fun person -> not (List.contains person.Id party))
        |> Option.map (fun person ->
            Speakers.quotes (List.last pages).Narration |> List.map (fun quote -> quote, person))
        |> Option.defaultValue []
        |> Task.FromResult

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
