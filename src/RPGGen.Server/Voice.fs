/// The narration read aloud (Phase 4, #14). Once a page is stored and its picture drawn, who speaks each quote is asked
/// (#46), the page is cut into sentences (Speech.lines), and each is spoken, by the narrator or in the voice of the person
/// speaking. The audio goes live to every browser on /api/voice and, once whole, into voice/<n>.wav and a voice.jsonl line
/// (Store.appendVoice). A voice that cannot speak never costs the page: the page stays silent and the reason goes to the
/// server's log.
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

/// What a browser is sent: JSON for each sentence begun and each page saved or left silent, and the PCM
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

/// A page being spoken: its PCM so far (newest chunk first), and its timings.
type private Recording =
    {
        Rate: int
        Pcm: byte array list
        Sentences: int
        /// Seconds spent speaking, and from the first sentence asked for to its first sound.
        Speaking: float
        FirstSound: float option
        /// The clips that failed on this page: the narrator speaks for them to its end.
        Failed: Set<string>
    }

let private fresh =
    { Rate = Speech.defaultRate
      Pcm = []
      Sentences = 0
      Speaking = 0.0
      FirstSound = None
      Failed = Set.empty }

/// What reads the pages, who it asks for the speakers, where the audio goes and who hears why a line has no voice.
type private Reader =
    { Speaker: Speech.Speaker
      Who: Who
      Root: Store.StoriesRoot
      Log: Log.Note -> unit }

type Voice =
    private
        {
            Reader: Reader option
            Relay: Relay
            /// One page is read at a time: the browsers hear one stream.
            Reading: SemaphoreSlim
            /// One GPU lane for the voice and the pictures: a sentence is spoken, or a picture drawn, never both at once
            /// (PLAN, VRAM: the voice unparked while FLUX.3 draws is over the ceiling).
            Lane: SemaphoreSlim
            /// The most a park may take before the picture is drawn regardless.
            ParkLimit: TimeSpan
            /// The players waiting for the voice to be done, and what ends a child's extra takes when one does (#345).
            /// Shared concurrent sinks (the CLAUDE.md exception), like the engraver's Drawing.
            Waiting: ConcurrentDictionary<Guid, unit>
            Extra: ConcurrentDictionary<Guid, CancellationTokenSource>
        }

/// The most one sentence may take to speak: half a minute, and a quarter second a character (VoxCPM2 speaks at about
/// real time, some 15 characters a second). Past it the narrator says a person's line, and the narrator's own leaves the
/// page silent.
let sentenceDeadline (text: string) = TimeSpan.FromSeconds(30.0 + 0.25 * float text.Length)

/// The most the speaker questions of one page may take; past it the narrator reads the whole page.
let private whoDeadline = TimeSpan.FromSeconds 30.0

let private newVoice (reader: Reader option) =
    { Reader = reader
      Relay = relay ()
      Reading = new SemaphoreSlim(1, 1)
      Lane = new SemaphoreSlim(1, 1)
      ParkLimit = TimeSpan.FromSeconds 30.0
      Waiting = ConcurrentDictionary()
      Extra = ConcurrentDictionary() }

/// No voice (`--voice off`): pages are stored and shown, and nothing is said.
let silent () = newVoice None

let isOn (voice: Voice) = voice.Reader.IsSome

/// A voice speaking with `speaker`, saving into `root`; `who` says who speaks each quote, and `log` hears why a page or
/// a person was left without a voice.
let start (speaker: Speech.Speaker) (who: Who) (root: Store.StoriesRoot) (log: Log.Note -> unit) =
    newVoice (
        Some
            { Speaker = speaker
              Who = who
              Root = root
              Log = log }
    )

/// Run `work` alone behind `gate`.
let private alone (gate: SemaphoreSlim) (work: unit -> Task<'result>) =
    task {
        do! gate.WaitAsync()

        try
            return! work ()
        finally
            gate.Release() |> ignore
    }

/// Speak one sentence into the page's recording, sending its sound to the listeners as it comes, within a deadline of
/// its own. `page`: None for a line of the story's, heard whatever page is on view. Error, and the recording as it was,
/// however it fails.
let private speak (voice: Voice) (reader: Reader) story (page: int option) (recording: Recording) (text: string) clip =
    alone voice.Lane (fun () ->
        task {
            use span = Telemetry.workSpan "sentence"
            span.Tag("rpggen.sentence", recording.Sentences)
            span.Tag("rpggen.voice", if Option.isSome clip then "person" else "narrator")

            try
                use deadline = new CancellationTokenSource(sentenceDeadline text)
                let clock = Stopwatch.StartNew()

                match! reader.Speaker.Speak text clip (recording.Sentences = 0) deadline.Token with
                | Error error ->
                    span.Fail "not spoken"
                    return Error error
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

                                // The page's first sound; a line of the DM's is no page's.
                                if first.IsNone && recording.Sentences = 0 && page.IsSome then
                                    Telemetry.sinceReady Telemetry.timeToFirstSound
                                    Telemetry.tagElapsed "reading" "rpggen.first_sound_seconds"

                                chunk :: pcm, first |> Option.orElse (Some clock.Elapsed.TotalSeconds))
                            (recording.Pcm, None)

                    return
                        Ok
                            { recording with
                                Rate = speech.Rate
                                Pcm = pcm
                                Sentences = recording.Sentences + 1
                                Speaking = recording.Speaking + clock.Elapsed.TotalSeconds
                                FirstSound = recording.FirstSound |> Option.orElse first }
            with error ->
                span.Fail "not spoken"
                return Error error.Message
        })

/// A file of the story, from its path as the story's files write it.
let private fileOf (root: Store.StoriesRoot) story (relative: string) =
    Path.Combine(Store.folder root story, relative.Replace('/', Path.DirectorySeparatorChar))

/// Say one line: in a person's voice (their clip and its path), or the narrator's. A clip that fails costs only the
/// voice: the narrator says the line, and the person's others on this page. When the narrator could, the fault is the
/// clip's and not the speaker's, so the clip is deleted: their next page makes a new one.
let private say (voice: Voice) (reader: Reader) story page (recording: Recording) (text: string, voiced) =
    task {
        match voiced with
        | Some(path, clip: Speech.Clip) when not (recording.Failed.Contains path) ->
            match! speak voice reader story (Some page) recording text (Some clip) with
            | Ok recording -> return Ok recording
            | Error error ->
                reader.Log(Log.because $"story {story}, page {page}: the narrator speaks for {path}" error)

                match! speak voice reader story (Some page) recording text None with
                | Error error -> return Error error
                | Ok recording ->
                    try
                        File.Delete(fileOf reader.Root story path)
                    with error ->
                        reader.Log(Log.because $"story {story}: {path} could not be deleted" error.Message)

                    return
                        Ok
                            { recording with
                                Failed = recording.Failed.Add path }
        | _ -> return! speak voice reader story (Some page) recording text None
    }

/// Write the page's audio whole (Store.writeWhole: a temporary file moved into place, the move tried again while a
/// reader holds the old file), then its voice.jsonl line.
let private save (root: Store.StoriesRoot) story page (recording: Recording) =
    let pcm = recording.Pcm |> List.rev |> Array.concat
    let relative = Store.voicePath page
    Store.writeWhole (fileOf root story relative) (Array.append (Speech.wavHeader recording.Rate pcm.Length) pcm)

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

/// How many times a child's clip is made (#345): half the boys sounded grown up at one take, by chance.
let private childTakes = 3

/// Wait for `work` as a player who wants to go on: no extra take of a child's voice is begun meanwhile, nor any voice made
/// ahead (`makeAhead`), and one being made stops. The child's voice is then the best of the takes there are.
let hurried (voice: Voice) (work: Task) =
    task {
        let key = Guid.NewGuid()
        voice.Waiting[key] <- ()

        for extra in voice.Extra.Values do
            extra.Cancel()

        try
            do! work
        finally
            voice.Waiting.TryRemove key |> ignore
    }

/// A new clip from a description, `takes` times at most: the highest voice of those that came out (`Pitch.highest`). Each
/// take has a deadline of its own and frees the GPU lane after it. Error: none came out. `ahead`: nobody waits for it, so a
/// player who goes on stops the first take too, and nothing is kept of it.
let private designed (voice: Voice) (reader: Reader) (ahead: bool) (takes: int) (description: string) =
    task {
        use _span = Telemetry.workSpan "newvoice"
        // Never disposed: it has no timer, and `hurried` may cancel it just as it ends.
        let extra, key = new CancellationTokenSource(), Guid.NewGuid()
        voice.Extra[key] <- extra

        let design (stop: CancellationToken) =
            task {
                try
                    return!
                        alone voice.Lane (fun () ->
                            task {
                                use deadline = CancellationTokenSource.CreateLinkedTokenSource stop
                                deadline.CancelAfter(sentenceDeadline Clips.words)
                                let! take = reader.Speaker.Design description Clips.words deadline.Token

                                // Out of time: the speaker is stuck, and another take would only hold the page longer.
                                if deadline.IsCancellationRequested then
                                    extra.Cancel()

                                return take
                            })
                with error ->
                    return Error error.Message
            }

        // Asked after `extra` is in the list, so a player who comes at any moment ends it one way or the other.
        let mayGoOn () = voice.Waiting.IsEmpty && not extra.IsCancellationRequested

        try
            let! first =
                if not ahead then design CancellationToken.None
                elif mayGoOn () then design extra.Token
                else Task.FromResult(Error "a player goes on")

            let! others =
                [ 2..takes ]
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun _ ->
                    task { if mayGoOn () then return! design extra.Token else return Error "no more takes" })
                |> TaskSeq.toListAsync

            return
                if ahead && extra.IsCancellationRequested then
                    Error "stopped"
                else
                    first :: others
                    |> List.choose Result.toOption
                    |> Pitch.highest
                    |> Option.map Ok
                    |> Option.defaultValue first
        finally
            voice.Extra.TryRemove key |> ignore
    }

/// A person's frozen voice (#46): their clip in the story folder, designed from their look and kept the first time they
/// speak, or before (`makeAhead`). Error: they have none, and the narrator speaks for them on this page (the next page
/// tries again).
let private clipOf (voice: Voice) (reader: Reader) story ahead (sounds: Pronouns option) (person: Character) =
    task {
        let path = fileOf reader.Root story (Clips.path person)
        let clip wav : Speech.Clip = { Text = Clips.words; Wav = wav }

        try
            match Clips.description sounds person with
            | _ when File.Exists path -> return Ok(clip (File.ReadAllBytes path))
            | None -> return Error "no look to make a voice from yet"
            | Some description ->
                let! made = designed voice reader ahead (if Portraits.isChild person then childTakes else 1) description

                return
                    made
                    |> Result.map (fun wav ->
                        Store.writeWhole path wav
                        clip wav)
        with error ->
            return Error error.Message
    }

/// Delete the voices of people no longer in the story, or who have no look to make one from again (after a tear-out,
/// #46), so whoever comes next by that name or look gets their own.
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

/// Who speaks the page's quotes; nobody (the narrator reads it all) when the questions fail.
let private speakersOf (reader: Reader) story (pages: Page list) =
    task {
        use _span = Telemetry.workSpan "speakers"

        try
            use deadline = new CancellationTokenSource(whoDeadline)
            return! reader.Who pages deadline.Token
        with error ->
            reader.Log(Log.because $"story {story}: the narrator reads every line" error.Message)
            return []
    }

/// The page cut into sentences, each with the clip it is spoken in and its path (None: the narrator).
let private linesOf (voice: Voice) (reader: Reader) story (narration: string) spoken =
    task {
        let! clips =
            spoken
            |> List.groupBy (snd >> Clips.path)
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (path, lines) ->
                task {
                    let person = snd lines.Head
                    let sounds = lines |> List.tryPick (fst >> Speakers.sounds narration)

                    match! clipOf voice reader story false sounds person with
                    | Ok clip -> return Some(path, (path, clip))
                    | Error error ->
                        reader.Log(
                            Log.because $"story {story}: the narrator speaks for {Id.character person.Id}" error
                        )

                        return None
                })
            |> TaskSeq.toListAsync

        let clips = clips |> List.choose id |> Map.ofList

        let voiced =
            spoken
            |> List.choose (fun (quote, person) ->
                clips.TryFind(Clips.path person) |> Option.map (fun clip -> quote, clip))

        return Speech.lines voiced narration
    }

/// Read the last of `pages`, just stored, aloud and save it. The server calls this after the page's picture (draw
/// first; the GPU never holds the voice and the image model at once, quietWhile) and inside the page's run, so the
/// speaker questions are among its calls (DmScreen.listen). Done when the page is saved, or silent, with the reason
/// logged: each part has its deadline, so no turn waits on a reading for ever (#241).
let readPage (voice: Voice) (story: string) (pages: Page list) : Task<unit> =
    match voice.Reader with
    | None -> Task.FromResult()
    | Some reader ->
        task {
            use span = Telemetry.workSpan "reading"
            let page = List.last pages
            let! spoken = speakersOf reader story pages

            return!
                alone voice.Reading (fun () ->
                    task {
                        let! outcome =
                            task {
                                try
                                    let! lines = linesOf voice reader story page.Narration spoken

                                    let! recorded =
                                        lines
                                        |> TaskSeq.ofList
                                        |> TaskSeq.foldAsync
                                            (fun recorded line ->
                                                match recorded with
                                                | Error _ -> Task.FromResult recorded
                                                | Ok recording -> say voice reader story page.Number recording line)
                                            (Ok fresh)

                                    return recorded |> Result.bind (save reader.Root story page.Number)
                                with error ->
                                    return Error error.Message
                            }

                        match outcome with
                        | Ok audio ->
                            said
                                voice.Relay
                                {| kind = "saved"
                                   story = story
                                   page = page.Number
                                   audio = audio |}
                        | Error error ->
                            span.Fail "no audio"

                            said
                                voice.Relay
                                {| kind = "silent"
                                   story = story
                                   page = page.Number |}

                            reader.Log(Log.because $"story {story}, page {page.Number}: no audio" error)
                    })
        }

/// Make a voice for everybody here after the last of `pages` who has none (#445), one at a time, so that few pages wait for
/// one. The server calls this last of a page's steps. A player who goes on (`hurried`) ends it at once: the one being made is
/// thrown away, and the next page begins it again. Nobody without recorded pronouns: only a page's words can say how they
/// sound (Speakers.sounds).
let makeAhead (voice: Voice) (story: string) (pages: Page list) : Task<unit> =
    match voice.Reader with
    | None -> Task.FromResult()
    | Some reader ->
        task {
            let party = (Evolve.ofPages pages).Party

            let without =
                Speakers.here pages
                |> List.filter (fun person ->
                    not (List.contains person.Id party)
                    && person.Life <> Life.Dead
                    && person.Pronouns.IsSome
                    && (Clips.description None person).IsSome
                    && not (File.Exists(fileOf reader.Root story (Clips.path person))))

            for person in without do
                if voice.Waiting.IsEmpty then
                    match! clipOf voice reader story true None person with
                    | Error error when voice.Waiting.IsEmpty ->
                        reader.Log(Log.because $"story {story}: no voice yet for {Id.character person.Id}" error)
                    | _ -> ()
        }

/// Say one line of the DM's (#224) in the narrator's voice, whatever page is on view. Live only, never saved; a
/// failure is logged and costs only the sound.
let sayLine (voice: Voice) (story: string) (text: string) : Task<unit> =
    match voice.Reader with
    | None -> Task.FromResult()
    | Some reader ->
        alone voice.Reading (fun () ->
            task {
                match! speak voice reader story None fresh text None with
                | Ok _ -> ()
                | Error error -> reader.Log(Log.because $"story {story}: the DM's question was not read aloud" error)

                // The line is over: the browsers' player goes idle.
                said voice.Relay {| kind = "silent"; story = story |}
            })

/// The voice with another limit on each park (30 s unless set; a park takes about half a second).
let withParkLimit (limit: TimeSpan) (voice: Voice) = { voice with ParkLimit = limit }

/// Run `work` with the GPU to itself: after any sentence being spoken, and with the voice parked, or why it is not. `ct`
/// ends the wait for both. /speak brings the voice back on demand.
let parkedWhile (voice: Voice) (ct: CancellationToken) (work: Result<unit, string> -> Task<'result>) : Task<'result> =
    task {
        // For the GPU's lane, then for the voice to be parked.
        let! parked =
            task {
                use span = Telemetry.workSpan "wait"
                span.Tag("rpggen.waited_for", "the voice")
                do! voice.Lane.WaitAsync ct

                // From here the lane is held: nothing may throw. Bounded, too: a sidecar that stalls must not hold the lane
                // (and every turn) for ever.
                try
                    match voice.Reader with
                    | None -> return Ok()
                    | Some reader ->
                        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                        limit.CancelAfter voice.ParkLimit
                        return! (reader.Speaker.Park limit.Token).WaitAsync limit.Token
                with error ->
                    return Error error.Message
            }

        try
            return! work parked
        finally
            voice.Lane.Release() |> ignore
    }

/// `parkedWhile` for a picture: a park that fails is logged, and the picture is drawn all the same.
let quietWhile (voice: Voice) (log: Log.Note -> unit) (draw: unit -> Task<'result>) : Task<'result> =
    parkedWhile voice CancellationToken.None (fun parked ->
        parked
        |> Result.defaultWith (fun error -> log (Log.because "the voice could not be parked before a picture" error))

        draw ())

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
      Park = fun _ -> Task.FromResult(Ok()) }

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
