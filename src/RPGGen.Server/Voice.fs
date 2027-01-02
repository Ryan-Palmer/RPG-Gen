/// The narration read aloud (Phase 4, #14). Once a page is stored and its picture drawn, who speaks each quote is asked
/// (#46), the page is cut into sentences (Speech.lines), and each is spoken, by the narrator or in the voice of the person
/// speaking. The audio goes live to every browser on /api/voice and, once whole, into voice/<n>.flac (voice/<n>.wav if it
/// cannot be packed) and a voice.jsonl line (Store.appendVoice). A voice that cannot speak never costs the page: the page
/// stays silent and the reason goes to the server's log. The reading gives way to the player: the next turn does not wait
/// for it (`hurried`), and a page that everybody has muted is not read (`isWanted`). A page left unread is read when the
/// reader asks.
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
open FsToolkit.ErrorHandling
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
        {
            Listeners: ConcurrentDictionary<Guid, Channel<Message>>
            /// Those who have muted the storyteller.
            Muted: ConcurrentDictionary<Guid, unit>
        }

let relay () =
    { Listeners = ConcurrentDictionary()
      Muted = ConcurrentDictionary() }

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
    relay.Muted.TryRemove key |> ignore

    match relay.Listeners.TryRemove key with
    | true, channel -> channel.Writer.TryComplete() |> ignore
    | _ -> ()

/// A listener has muted the storyteller, or turned the sound on again.
let mute (relay: Relay) (key: Guid) (muted: bool) =
    if muted then relay.Muted[key] <- () else relay.Muted.TryRemove key |> ignore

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

/// A WAV packed as FLAC (Speech.flac): the same samples in less room.
type Pack = byte array -> CancellationToken -> Task<Result<byte array, string>>

/// What reads the pages, who it asks for the speakers, where the audio goes and who hears why a line has no voice.
type private Reader =
    {
        Speaker: Speech.Speaker
        Who: Who
        /// A voice from the character library (#654): its file, and what it is designed from if it can be made.
        Own: Character -> (string * string option) option
        /// How a page's audio is packed before it is saved, and the most that may take. None: it is saved as a WAV.
        Pack: (TimeSpan * Pack) option
        Root: Store.StoriesRoot
        Log: Log.Note -> unit
    }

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
            /// The players waiting to go on, and what ends the voice's work when one does (`givingWay`).
            /// Shared concurrent sinks (the CLAUDE.md exception), like the engraver's Drawing.
            Waiting: ConcurrentDictionary<Guid, unit>
            Stops: ConcurrentDictionary<Guid, CancellationTokenSource>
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
      Waiting = ConcurrentDictionary()
      Stops = ConcurrentDictionary() }

/// No voice (`--voice off`): pages are stored and shown, and nothing is said.
let silent () = newVoice None

let isOn (voice: Voice) = voice.Reader.IsSome

/// The browsers that hear this voice.
let relayOf (voice: Voice) = voice.Relay

/// A new page is to be read: not when every page open in a browser has the storyteller muted. With none open it is, for a
/// browser that is reloading, and its sound is saved.
let isWanted (voice: Voice) =
    isOn voice
    && (voice.Relay.Listeners.IsEmpty
        || voice.Relay.Listeners.Keys |> Seq.exists (voice.Relay.Muted.ContainsKey >> not))

/// A voice speaking with `speaker`, saving into `root`; `who` says who speaks each quote, and `log` hears why a page or
/// a person was left without a voice.
let start (speaker: Speech.Speaker) (who: Who) (root: Store.StoriesRoot) (log: Log.Note -> unit) =
    newVoice (
        Some
            { Speaker = speaker
              Who = who
              Own = fun _ -> None
              Pack = None
              Root = root
              Log = log }
    )

/// Run `work`, which has come through `gate`, and open the gate for the next.
let private inside (gate: SemaphoreSlim) (work: unit -> Task<'result>) =
    task {
        try
            return! work ()
        finally
            gate.Release() |> ignore
    }

/// Run `work` alone behind `gate`.
let private alone (gate: SemaphoreSlim) (work: unit -> Task<'result>) =
    task {
        do! gate.WaitAsync()
        return! inside gate work
    }

/// Speak one sentence into the page's recording, sending its sound to the listeners as it comes, within a deadline of
/// its own; no more of it is made once `stop` is asked for. `page`: None for a line of the story's, heard whatever page is
/// on view. Error, and the recording as it was, however it fails.
let private speak
    (voice: Voice)
    (reader: Reader)
    story
    (page: int option)
    (stop: CancellationToken)
    (recording: Recording)
    (text: string)
    clip
    =
    alone voice.Lane (fun () ->
        task {
            use span = Telemetry.workSpan "sentence"
            span.Tag("rpggen.sentence", recording.Sentences)
            span.Tag("rpggen.voice", if Option.isSome clip then "person" else "narrator")

            try
                use deadline = CancellationTokenSource.CreateLinkedTokenSource stop
                deadline.CancelAfter(sentenceDeadline text)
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
                                if not stop.IsCancellationRequested then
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
/// clip's and not the speaker's, so the clip is deleted: their next page makes a new one. Neither once `stop` is asked for.
let private say
    (voice: Voice)
    (reader: Reader)
    story
    page
    (stop: CancellationToken)
    (recording: Recording)
    (text: string, voiced)
    =
    task {
        match voiced with
        | Some(path, clip: Speech.Clip) when not (recording.Failed.Contains path) ->
            match! speak voice reader story (Some page) stop recording text (Some clip) with
            | Ok recording -> return Ok recording
            | Error error when stop.IsCancellationRequested -> return Error error
            | Error error ->
                reader.Log(Log.because $"story {story}, page {page}: the narrator speaks for {path}" error)

                match! speak voice reader story (Some page) stop recording text None with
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
        | _ -> return! speak voice reader story (Some page) stop recording text None
    }

/// The page's WAV packed as FLAC; None, and it is saved as it is: nothing packs, the answer is no FLAC (an older
/// sidecar has no /flac), it takes too long, or the player goes on (`stop`), who waits for the saving.
let private packed (reader: Reader) story page (stop: CancellationToken) (wav: byte array) =
    task {
        match reader.Pack with
        | None -> return None
        | Some(limit, pack) ->
            let asWav (why: string) =
                if not stop.IsCancellationRequested then
                    reader.Log(Log.because $"story {story}, page {page}: the audio is kept as a WAV" why)

                None

            try
                use over = CancellationTokenSource.CreateLinkedTokenSource stop
                over.CancelAfter limit

                match! (pack wav over.Token).WaitAsync over.Token with
                | Ok flac when Array.truncate 4 flac = "fLaC"B -> return Some flac
                | Ok _ -> return asWav "what the voice packed is no FLAC"
                | Error error -> return asWav error
            with error ->
                return asWav error.Message
    }

/// Write the page's audio whole (Store.writeWhole: a temporary file moved into place, the move tried again while a
/// reader holds the old file), then its voice.jsonl line. Only then does a file of an earlier reading in the other
/// format go.
let private save (reader: Reader) story page (stop: CancellationToken) (recording: Recording) =
    task {
        let pcm = recording.Pcm |> List.rev |> Array.concat
        let wav = Array.append (Speech.wavHeader recording.Rate pcm.Length) pcm
        let! flac = packed reader story page stop wav

        let relative, bytes =
            match flac with
            | Some flac -> Store.voiceFlacPath page, flac
            | None -> Store.voicePath page, wav

        Store.writeWhole (fileOf reader.Root story relative) bytes

        let timings =
            [ yield "voice", Math.Round(recording.Speaking, 2)
              match recording.FirstSound with
              | Some first -> yield "voice-first", Math.Round(first, 2)
              | None -> () ]
            |> Map.ofList

        let recorded =
            Store.appendVoice
                reader.Root
                story
                { Number = page
                  Audio = relative
                  Sentences = recording.Sentences
                  Seconds = Math.Round(Speech.seconds recording.Rate pcm.LongLength, 2)
                  Timings = timings }

        if recorded.IsOk then
            for other in Store.voicePaths page |> List.except [ relative ] do
                try
                    File.Delete(fileOf reader.Root story other)
                with error ->
                    reader.Log(Log.because $"story {story}: {other} could not be deleted" error.Message)

        return recorded |> Result.map (fun () -> relative)
    }

/// How many times a child's clip is made (#345): half the boys sounded grown up at one take, by chance.
let private childTakes = 3

/// Wait for `work` as a player who wants to go on: the reading of a page ends where its sound has come to
/// (`readPage`), and a voice being made is thrown away (`designed`). None of either begins meanwhile.
let hurried (voice: Voice) (work: Task) =
    task {
        let key = Guid.NewGuid()
        voice.Waiting[key] <- ()

        for stop in voice.Stops.Values do
            stop.Cancel()

        try
            do! work
        finally
            voice.Waiting.TryRemove key |> ignore
    }

/// Run `work` with what a player who goes on cancels (`hurried`): one who comes meanwhile, or who waits already.
let private givingWay (voice: Voice) (work: CancellationToken -> Task<'result>) =
    task {
        // Never disposed: it has no timer, and `hurried` may cancel it just as it ends.
        let stop, key = new CancellationTokenSource(), Guid.NewGuid()
        voice.Stops[key] <- stop

        // Asked after `stop` is in the list, so a player who comes at any moment ends it one way or the other.
        if not voice.Waiting.IsEmpty then
            stop.Cancel()

        try
            return! work stop.Token
        finally
            voice.Stops.TryRemove key |> ignore
    }

/// A new clip from a description, `takes` times at most: the highest voice of those that came out (`Pitch.highest`). Each
/// take has a deadline of its own and frees the GPU lane after it. Error: none came out, or `stop` ended it: then nothing is
/// kept, so no child has a grown-up's voice because the player was quick.
let private designed (voice: Voice) (reader: Reader) (stop: CancellationToken) (takes: int) (description: string) =
    task {
        use _span = Telemetry.workSpan "newvoice"
        use over = CancellationTokenSource.CreateLinkedTokenSource stop

        let design _ =
            task {
                if over.IsCancellationRequested then
                    return Error "no more takes"
                else
                    try
                        return!
                            alone voice.Lane (fun () ->
                                task {
                                    use deadline = CancellationTokenSource.CreateLinkedTokenSource over.Token
                                    deadline.CancelAfter(sentenceDeadline Clips.words)
                                    let! take = reader.Speaker.Design description Clips.words deadline.Token

                                    // Out of time: the speaker is stuck, and another take would only hold the page longer.
                                    if deadline.IsCancellationRequested then
                                        over.Cancel()

                                    return take
                                })
                    with error ->
                        return Error error.Message
            }

        let! made = [ 1..takes ] |> TaskSeq.ofList |> TaskSeq.mapAsync design |> TaskSeq.toListAsync

        return
            if stop.IsCancellationRequested then
                Error "stopped"
            else
                made
                |> List.choose Result.toOption
                |> Pitch.highest
                |> Option.map Ok
                |> Option.defaultValue made.Head
    }

/// The most a page's audio may take to pack: a page takes well under a second, and a player who goes on meanwhile
/// waits for it.
let packLimit = TimeSpan.FromSeconds 3.0

/// The same voice, saving each page as `pack` makes it, within `limit`.
let withPack (limit: TimeSpan) (pack: Pack) (voice: Voice) =
    { voice with
        Reader = voice.Reader |> Option.map (fun reader -> { reader with Pack = Some(limit, pack) }) }

/// The same voice, with `own`, the voices of the character library (#654).
let withOwn own (voice: Voice) =
    { voice with
        Reader = voice.Reader |> Option.map (fun reader -> { reader with Own = own }) }

/// Where the clip of a take for the character form (#656) comes from: designed from a description, or a reader's recording.
type TakeSource =
    | Described of description: string
    | Recorded of wav: byte array

/// A take: the clip, and that clip saying a line, both whole WAVs.
type Take = { Clip: byte array; Line: byte array }

/// Say `line` in the voice of `clip`, for the form alone: no browser on /api/voice hears it.
let private sample (voice: Voice) (reader: Reader) (stop: CancellationToken) (line: string) (spokenIn: Speech.Clip) =
    alone voice.Lane (fun () ->
        task {
            use span = Telemetry.workSpan "sample"

            try
                use deadline = CancellationTokenSource.CreateLinkedTokenSource stop
                deadline.CancelAfter(sentenceDeadline line)

                match! reader.Speaker.Speak line (Some spokenIn) true deadline.Token with
                | Error error ->
                    span.Fail "not spoken"
                    return Error error
                | Ok speech ->
                    let! chunks = speech.Pcm |> TaskSeq.toArrayAsync
                    let pcm = Array.concat chunks

                    return
                        if pcm.Length = 0 || deadline.IsCancellationRequested then
                            Error "nothing was said"
                        else
                            Ok(Array.append (Speech.wavHeader speech.Rate pcm.Length) pcm)
            with error ->
                span.Fail "not spoken"
                return Error error.Message
        })

/// A take for the character form. It gives way to a player as `designed` does, and `ct` (the reader has left) ends it too.
let take (voice: Voice) (source: TakeSource) (line: string) (ct: CancellationToken) : Task<Result<Take, string>> =
    match voice.Reader with
    | None -> Task.FromResult(Error "there is no voice")
    | Some reader ->
        givingWay voice (fun stop ->
            task {
                use over = CancellationTokenSource.CreateLinkedTokenSource(stop, ct)

                return!
                    taskResult {
                        let! clip =
                            match source with
                            | Described description -> designed voice reader over.Token 1 description
                            | Recorded wav -> Task.FromResult(Ok wav)

                        let words =
                            match source with
                            | Described _ -> Clips.words
                            | Recorded _ -> Clips.script

                        let! said = sample voice reader over.Token line { Text = words; Wav = clip }
                        return { Clip = clip; Line = said }
                    }
            })

/// Where a person's clip is, and what it is designed from: nothing for a voice that a reader chose (#656), which is never
/// made again.
let private sourceOf (reader: Reader) story sounds (person: Character) =
    match reader.Own person with
    | Some(path, description) -> path, description
    | None -> fileOf reader.Root story (Clips.path person), Clips.description sounds person

/// A person's frozen voice (#46): their clip in the story folder, designed from their look and kept the first time they
/// speak, or before (`makeAhead`). Error: they have none, and the narrator speaks for them on this page (the next page
/// tries again).
let private clipOf (voice: Voice) (reader: Reader) story stop (sounds: Pronouns option) (person: Character) =
    task {
        let path, description = sourceOf reader story sounds person

        let clip wav : Speech.Clip =
            { Text = CharacterStore.wordsIn path
              Wav = wav }

        try
            match description with
            | _ when File.Exists path -> return Ok(clip (File.ReadAllBytes path))
            | None -> return Error "no look to make a voice from yet"
            | Some description ->
                let! made = designed voice reader stop (if Portraits.isChild person then childTakes else 1) description

                return
                    made
                    |> Result.map (fun wav ->
                        Store.writeWhole path wav
                        clip wav)
        with error ->
            return Error error.Message
    }

/// Delete page `number`'s audio, whichever file holds it (a torn-out page's, #14).
let deleteAudio (root: Store.StoriesRoot) (story: string) (number: int) : Result<unit, string> =
    try
        for relative in Store.voicePaths number do
            let path = fileOf root story relative

            if File.Exists path then
                File.Delete path

        Ok()
    with error ->
        Error $"the torn-out page's audio could not be deleted ({error.Message})"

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
let private speakersOf (reader: Reader) story (pages: Page list) (stop: CancellationToken) =
    task {
        use _span = Telemetry.workSpan "speakers"

        try
            use deadline = CancellationTokenSource.CreateLinkedTokenSource stop
            deadline.CancelAfter whoDeadline
            return! reader.Who pages deadline.Token
        with error ->
            if not stop.IsCancellationRequested then
                reader.Log(Log.because $"story {story}: the narrator reads every line" error.Message)

            return []
    }

/// The page cut into sentences, each with the clip it is spoken in and its path (None: the narrator).
let private linesOf (voice: Voice) (reader: Reader) story stop (narration: string) spoken =
    task {
        let! clips =
            spoken
            |> List.groupBy (snd >> Clips.path)
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (path, lines) ->
                task {
                    let person = snd lines.Head
                    let sounds = lines |> List.tryPick (fst >> Speakers.sounds narration)

                    match! clipOf voice reader story stop sounds person with
                    | Ok clip -> return Some(path, (path, clip))
                    | Error error ->
                        if not stop.IsCancellationRequested then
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

/// How a page's reading ended.
type private Ending =
    | Whole of Recording
    | Broken of string
    /// The player went on.
    | LeftOff

/// The page was left unread, or not read to its end: nothing is saved, and it is read when the reader asks.
let private leftUnread (voice: Voice) (story: string) (page: Page) =
    said
        voice.Relay
        {| kind = "unread"
           story = story
           page = page.Number |}

/// The lines said one after the other, until `stop`, which ends the sentence being said too.
let private readLines (voice: Voice) (reader: Reader) story (page: Page) (stop: CancellationToken) lines =
    lines
    |> TaskSeq.ofList
    |> TaskSeq.foldAsync
        (fun ending line ->
            task {
                match ending with
                | Whole _ when stop.IsCancellationRequested -> return LeftOff
                | Whole recording ->
                    match! say voice reader story page.Number stop recording line with
                    | Ok recording -> return Whole recording
                    | Error _ when stop.IsCancellationRequested -> return LeftOff
                    | Error error -> return Broken error
                | ended -> return ended
            })
        (Whole fresh)

/// Read a page and tell the browsers how it ended; Some reason when it has no audio by a fault. `saving` is set once: true as
/// the reading ends and is saved, false when the player goes on before.
let private readThrough
    (voice: Voice)
    (reader: Reader)
    story
    (page: Page)
    spoken
    stop
    (saving: TaskCompletionSource<bool>)
    =
    task {
        let! ending =
            task {
                try
                    let! lines = linesOf voice reader story stop page.Narration spoken
                    // Not before: a voice being made ends at once and is waited for, so that no clip is written later.
                    stop.Register(fun () -> saving.TrySetResult false |> ignore) |> ignore
                    return! readLines voice reader story page stop lines
                with error ->
                    return Broken error.Message
            }

        let! saved =
            task {
                match (if saving.TrySetResult true then ending else LeftOff) with
                | LeftOff -> return Ok None
                | Broken error -> return Error error
                | Whole recording ->
                    try
                        let! audio = save reader story page.Number stop recording
                        return audio |> Result.map Some
                    with error ->
                        return Error error.Message
            }

        match saved with
        | Ok(Some audio) ->
            said
                voice.Relay
                {| kind = "saved"
                   story = story
                   page = page.Number
                   audio = audio |}
        | Ok None -> leftUnread voice story page
        | Error _ ->
            said
                voice.Relay
                {| kind = "silent"
                   story = story
                   page = page.Number |}

        return
            match saved with
            | Error error -> Some error
            | Ok _ -> None
    }

/// Read the last of `pages`, just stored, aloud and save it. The server calls this after the page's picture (draw
/// first; the GPU never holds the voice and the image model at once, quietWhile) and inside the page's run, so the
/// speaker questions are among its calls (DmScreen.listen). Done when the page is saved, or silent, with the reason
/// logged: each part has its deadline, so no turn waits on a reading for ever (#241). A player who goes on (`hurried`) ends
/// it: no more sound is made (made beside the turn it came with gaps, and slowed the turn), and this does not wait for a
/// speaker that is slow to stop. Nothing is saved then, so that nothing is written once the player's turn has begun.
let readPage (voice: Voice) (story: string) (pages: Page list) : Task<unit> =
    match voice.Reader with
    | None -> Task.FromResult()
    | Some reader ->
        givingWay voice (fun stop ->
            task {
                use span = Telemetry.workSpan "reading"
                let page = List.last pages
                let! spoken = speakersOf reader story pages stop

                // The last sentence of the page before may still be said: a player who goes on does not wait for that either.
                let! isNext =
                    task {
                        try
                            do! voice.Reading.WaitAsync stop
                            return true
                        with :? OperationCanceledException ->
                            return false
                    }

                if isNext then
                    let saving = TaskCompletionSource<bool> TaskCreationOptions.RunContinuationsAsynchronously

                    let reading =
                        inside voice.Reading (fun () -> readThrough voice reader story page spoken stop saving)

                    match! saving.Task with
                    | false -> span.Tag("rpggen.left_off", true)
                    | true ->
                        match! reading with
                        | None -> ()
                        | Some error ->
                            span.Fail "no audio"
                            reader.Log(Log.because $"story {story}, page {page.Number}: no audio" error)
                else
                    leftUnread voice story page
                    span.Tag("rpggen.left_off", true)
            })

/// Read a new page aloud, if somebody wants to hear it (`isWanted`).
let readNew (voice: Voice) (story: string) (pages: Page list) : Task<unit> =
    if isWanted voice then
        readPage voice story pages
    else
        leftUnread voice story (List.last pages)
        Task.FromResult()

/// Make a voice for everybody here after the last of `pages` who has none (#445), one at a time, so that few pages wait for
/// one. The server calls this last of a page's steps. A player who goes on (`hurried`) ends it at once: the one being made is
/// thrown away, and the next page begins it again. Nobody without recorded pronouns: only a page's words can say how they
/// sound (Speakers.sounds).
let makeAhead (voice: Voice) (story: string) (pages: Page list) : Task<unit> =
    match voice.Reader with
    | None -> Task.FromResult()
    | Some reader ->
        givingWay voice (fun stop ->
            task {
                let party = (Evolve.ofPages pages).Party

                let without =
                    Speakers.here pages
                    |> List.filter (fun person ->
                        (not (List.contains person.Id party) || (reader.Own person).IsSome)
                        && person.Life <> Life.Dead
                        && person.Pronouns.IsSome
                        && (let path, description = sourceOf reader story None person
                            description.IsSome && not (File.Exists path)))

                for person in without do
                    if not stop.IsCancellationRequested then
                        match! clipOf voice reader story stop None person with
                        | Error error when not stop.IsCancellationRequested ->
                            reader.Log(Log.because $"story {story}: no voice yet for {Id.character person.Id}" error)
                        | _ -> ()
            })

/// Say one line of the DM's (#224) in the narrator's voice, whatever page is on view. Live only, never saved; a
/// failure is logged and costs only the sound. A player who goes on (`hurried`) ends it: the picture of their page would wait for
/// a voice that never answers (#594).
let sayLine (voice: Voice) (story: string) (text: string) : Task<unit> =
    match voice.Reader with
    | Some reader when isWanted voice ->
        givingWay voice (fun stop ->
            alone voice.Reading (fun () ->
                task {
                    match! speak voice reader story None stop fresh text None with
                    | Ok _ -> ()
                    | Error _ when stop.IsCancellationRequested -> ()
                    | Error error ->
                        reader.Log(Log.because $"story {story}: the DM's question was not read aloud" error)

                    // The line is over: the browsers' player goes idle.
                    said voice.Relay {| kind = "silent"; story = story |}
                }))
    | _ -> Task.FromResult()

/// The most a park may take before the picture is drawn regardless: the player's next turn waits for both. A park takes half a
/// second, and a sentence being said stops at its next sound. The card's ceiling does not rest on the park: a picture is
/// drawn only where there is room (`Illustrate.roomForFlux`).
let private parkLimit = TimeSpan.FromSeconds 5.0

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
                        limit.CancelAfter parkLimit
                        return! (reader.Speaker.Park limit.Token).WaitAsync limit.Token
                with error ->
                    return Error error.Message
            }

        try
            return! work parked
        finally
            voice.Lane.Release() |> ignore
    }

/// `parkedWhile` for a picture: a park that fails is logged, and the picture is drawn all the same. `ct` ends the wait, not the drawing.
let quietUnless (ct: CancellationToken) (voice: Voice) (log: Log.Note -> unit) (draw: unit -> Task<'result>) =
    parkedWhile voice ct (fun parked ->
        parked
        |> Result.defaultWith (fun error ->
            if not ct.IsCancellationRequested then
                log (Log.because "the voice could not be parked before a picture" error))

        draw ())

/// `quietUnless` with nobody to call it off.
let quietWhile voice log draw = quietUnless CancellationToken.None voice log draw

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

/// The fake engine's speakers (no model): every quote is the first person who could speak it, outside the party or a hero
/// who `hasVoice` of their own.
let fakeWho (hasVoice: Character -> bool) : Who =
    fun pages _ ->
        let party = (Evolve.ofPages pages).Party

        Speakers.people pages
        |> List.tryFind (fun person -> hasVoice person || not (List.contains person.Id party))
        |> Option.map (fun person ->
            Speakers.quotes (List.last pages).Narration |> List.map (fun quote -> quote, person))
        |> Option.defaultValue []
        |> Task.FromResult

// ---------- The browser's socket ----------

/// What a page tells the server: whether its reader has muted the storyteller. Sent as it connects and at each press.
type Told = { Muted: bool }

/// Hand on what the browser tells until it closes the socket. Whatever else it sends is ignored.
let rec private hearing (told: Told -> unit) (socket: WebSocket) (buffer: byte array) (ct: CancellationToken) : Task =
    task {
        let! received = socket.ReceiveAsync(ArraySegment buffer, ct)

        if received.MessageType <> WebSocketMessageType.Close then
            if received.EndOfMessage && received.MessageType = WebSocketMessageType.Text then
                Text.Encoding.UTF8.GetString(buffer, 0, received.Count)
                |> Json.deserialize<Told>
                |> Result.iter told

            do! hearing told socket buffer ct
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

                        let receiving = hearing (_.Muted >> mute voice.Relay key) socket (Array.zeroCreate 1024) ct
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
