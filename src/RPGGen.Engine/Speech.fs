/// The narration read aloud (Phase 4, #14): the narration cut into sentences as it streams (a port of Holly's
/// SentenceChunker), the voice sidecar's client behind one `Speaker` record, and WAV files for the saved audio.
module RPGGen.Engine.Speech

open System
open System.IO
open System.Net.Http
open System.Net.Http.Json
open System.Text
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core

// ---------- Sentences ----------

/// A sentence end: stops and marks, with any closing quotes or brackets. It only counts once the next character has
/// arrived (whitespace), since "3." might be "3.5".
let private sentenceEnd = Regex(@"[.!?]+[""')”’]*(?=\s|$)", RegexOptions.Compiled)

/// A clause break, where the first chunk may be cut so the voice starts sooner.
let private clauseBreak = Regex(@"[,;:—–](?=\s)", RegexOptions.Compiled)

/// A full stop that ends no sentence: after a common abbreviation, or initials ("S.S.", "J. Smith"; "I." and "A."
/// can end one).
let private notAnEnd =
    Regex(
        @"(?:\b(?i:mr|mrs|ms|dr|st|vs|etc|e\.g|i\.e)|\b(?:[A-Z]\.)+[A-Z]|\b(?![AI]\b)[A-Z])\.$",
        RegexOptions.Compiled
    )

/// Characters outside the Basic Multilingual Plane (emoji and pictographs, as surrogate pairs), dingbats, variation
/// selectors and joiners: a voice cannot say them.
let private emoji = Regex(@"[\uD800-\uDFFF☀-➿️‍]", RegexOptions.Compiled)

let private url = Regex(@"https?://\S+", RegexOptions.Compiled)
let private heading = Regex(@"^\s*#+\s*", RegexOptions.Compiled ||| RegexOptions.Multiline)

let private listLine =
    Regex(@"^[ \t]*[-*+•][ \t]+|(?<=\n)[ \t]*\d+[.)][ \t]+", RegexOptions.Compiled ||| RegexOptions.Multiline)

/// Markdown's marks. Unlike Holly, words between asterisks are kept (the narrator's *emphasis* is prose, not a stage
/// direction): only the marks go.
let private markdown = Regex(@"[*_`#|>~]", RegexOptions.Compiled)
let private spaces = Regex(@"\s+", RegexOptions.Compiled)

/// The text as a voice should be given it: no emoji, links, headings, list marks or markdown, one space between words.
let clean (text: string) =
    let text = emoji.Replace(text, "")
    let text = url.Replace(text, "")
    let text = heading.Replace(text, "")
    let text = listLine.Replace(text, "")
    let text = markdown.Replace(text, "")
    spaces.Replace(text, " ").Trim()

/// A dash before the last word of a sentence ("a shadow moved—Fenn.").
let private lastDash =
    Regex(@"(?<=[\p{L}""”’)])\s*[—–]+\s*(?=[^\s—–]*\p{L}[^\s—–]*$)", RegexOptions.Compiled)

/// A sentence as it is sent: a dash before its last word is a comma, since the narrator's voice stops at the dash and
/// leaves the word out (#447).
let private spoken (sentence: string) = lastDash.Replace(sentence, ", ")

let private words (text: string) = spaces.Split(text.Trim()) |> Array.filter (fun word -> word <> "") |> Array.length

/// What the chunker holds between deltas: the text not yet cut, and how many cuts it has made.
type Chunker =
    {
        Buffer: string
        Cuts: int
        /// The first chunk may end at a clause break once it has this many words (the voice starts sooner).
        FirstClauseWords: int
        /// A sentence shorter than this goes with the next (VoxCPM mumbles a word said alone).
        MinWords: int
    }

let chunker =
    { Buffer = ""
      Cuts = 0
      FirstClauseWords = 6
      MinWords = 2 }

/// Where the buffer can be cut next, if anywhere: the first sentence end that is sure (text after it has arrived), is
/// no abbreviation and has enough words; failing that, before the first cut only, a clause break after enough words.
let private nextCut (state: Chunker) =
    let buffer = state.Buffer

    let sentence =
        sentenceEnd.Matches buffer
        |> Seq.takeWhile (fun found -> found.Index + found.Length < buffer.Length)
        |> Seq.tryFind (fun found ->
            not (notAnEnd.IsMatch(buffer.Substring(0, found.Index + 1)))
            && words (buffer.Substring(0, found.Index + found.Length)) >= state.MinWords)
        |> Option.map (fun found -> found.Index + found.Length)

    match sentence with
    | Some cut -> Some cut
    | None when state.Cuts = 0 ->
        clauseBreak.Matches buffer
        |> Seq.tryFind (fun found -> words (buffer.Substring(0, found.Index)) >= state.FirstClauseWords)
        |> Option.map (fun found -> found.Index + found.Length)
    | None -> None

[<TailCall>]
let rec private cutAll (state: Chunker) (cut: string list) =
    match nextCut state with
    | Some at ->
        cutAll
            { state with
                Buffer = state.Buffer.Substring at
                Cuts = state.Cuts + 1 }
            (state.Buffer.Substring(0, at) :: cut)
    | None -> state, List.rev cut

/// Feed one streamed delta: the chunker after it, and the chunks now sure, cleaned for speech (empty ones dropped).
let feed (state: Chunker) (delta: string) : Chunker * string list =
    let state, cut =
        cutAll
            { state with
                Buffer = state.Buffer + delta }
            []

    state, cut |> List.map clean |> List.filter (fun chunk -> chunk <> "")

/// The text left once the stream has ended, cleaned (none if it is empty).
let flush (state: Chunker) : string list =
    match clean state.Buffer with
    | "" -> []
    | rest -> [ rest ]

/// A whole text cut into sentences, the first of them perhaps at a clause break (`FirstClauseWords`).
let private cutWhole (firstClauseWords: int) (text: string) =
    let state, chunks =
        feed
            { chunker with
                FirstClauseWords = firstClauseWords }
            text

    // A word left alone at the end goes with the sentence before it ("It sounds... wrong,"), as one at the start goes with
    // the next (#308).
    match List.rev (chunks @ flush state) with
    | last :: before :: rest when words last < state.MinWords -> List.rev ($"{before} {last}" :: rest)
    | reversed -> List.rev reversed
    |> List.map spoken

/// A whole text cut into sentences (no early clause cut).
let sentences (text: string) = cutWhole Int32.MaxValue text

/// The narration as it is read aloud (#46): cut at each quote that has a voice (`voiced`, in the page's order), and
/// each part into sentences, with each sentence's voice (None: the narrator). The words are those of `sentences`, in
/// order. The page's first sentence may end at a clause break (the voice starts sooner).
let lines (voiced: (Speakers.Quote * 'voice) list) (narration: string) : (string * 'voice option) list =
    // Where each voiced quote ends: the narrator's next part begins there.
    let ends = 0 :: (voiced |> List.map (fun (quote, _) -> quote.Start + quote.Length))
    let starts = (voiced |> List.map (fun (quote, _) -> quote.Start)) @ [ narration.Length ]
    let told = List.map2 (fun from until -> narration.Substring(from, until - from), None) ends starts
    let quoted = voiced |> List.map (fun (quote, voice) -> Speakers.text narration quote, Some voice)

    // The narrator's parts and the quotes, in turn: told, quoted, told, ..., told.
    told.Head :: (List.zip quoted told.Tail |> List.collect (fun (quote, after) -> [ quote; after ]))
    |> List.mapi (fun index (text, voice) ->
        cutWhole (if index = 0 then chunker.FirstClauseWords else Int32.MaxValue) text
        |> List.filter (Seq.exists Char.IsLetterOrDigit)
        |> List.map (fun sentence -> sentence, voice))
    |> List.concat

// ---------- Sound ----------

/// The sidecar speaks 16-bit little-endian mono PCM.
let private bytesPerSample = 2

/// Seconds of 16-bit mono PCM at `rate`.
let seconds (rate: int) (bytes: int64) = float bytes / float (rate * bytesPerSample)

/// A 44-byte WAV header for `dataBytes` of 16-bit mono PCM at `rate`.
let wavHeader (rate: int) (dataBytes: int) =
    use memory = new MemoryStream(44)
    use writer = new BinaryWriter(memory, Encoding.ASCII)
    writer.Write(Encoding.ASCII.GetBytes "RIFF")
    writer.Write(36 + dataBytes)
    writer.Write(Encoding.ASCII.GetBytes "WAVE")
    writer.Write(Encoding.ASCII.GetBytes "fmt ")
    writer.Write 16 // the fmt chunk's size
    writer.Write 1s // PCM
    writer.Write 1s // mono
    writer.Write rate
    writer.Write(rate * bytesPerSample) // bytes per second
    writer.Write(int16 bytesPerSample) // block align
    writer.Write 16s // bits per sample
    writer.Write(Encoding.ASCII.GetBytes "data")
    writer.Write dataBytes
    writer.Flush()
    memory.ToArray()

/// PCM chunks with whole samples only: an odd byte left at the end of one chunk (an HTTP read can split a sample) is
/// carried to the front of the next. The answer: the whole-sample part, and the byte carried (empty or one).
let wholeSamples (carried: byte array) (chunk: byte array) : byte array * byte array =
    let joined = Array.append carried chunk
    let whole = joined.Length - joined.Length % bytesPerSample
    joined[.. whole - 1], joined[whole..]

// ---------- A word said alone ----------

/// VoxCPM2 mumbles a word said alone (#308), and says it well with more speech after it (#659). So a person's line of one
/// word is sent with a sentence after it, which `untilPause` cuts off again.
let isOneWord (text: string) = words text = 1

let withMore (word: string) =
    let bare = word.Trim().Trim('"', '“', '”').TrimEnd(',', ';', ':', '-', '–', '—')
    let ended = if Regex.IsMatch(bare, "[.!?…]$") then bare else bare + "."
    $"“{ended} Listen to me now, please.”"

/// The sound up to its first real pause, with a breath of the quiet around it; None when it never pauses.
let untilPause (rate: int) (pcm: byte array) : byte array option =
    let window = rate / 100

    let loudness =
        [| for start in 0 .. window * bytesPerSample .. pcm.Length - window * bytesPerSample ->
               Seq.init window (fun index -> float (BitConverter.ToInt16(pcm, start + index * bytesPerSample)))
               |> Seq.averageBy (fun sample -> sample * sample)
               |> sqrt |]

    if Array.isEmpty loudness then
        None
    else
        let quiet = 0.06 * (Array.sort loudness)[loudness.Length * 95 / 100]
        // Hundredths of a second. The stops inside a word are shorter than a pause.
        let pause, breath = 20, 12

        loudness
        |> Array.indexed
        |> Array.filter (snd >> (<) quiet)
        |> Array.map fst
        |> Array.pairwise
        |> Array.tryFind (fun (last, next) -> next - last > pause)
        |> Option.map (fun (last, _) ->
            let first = loudness |> Array.findIndex ((<) quiet)
            let from = max 0 (first - breath)
            pcm[from * window * bytesPerSample .. (last + 1 + breath) * window * bytesPerSample - 1])

// ---------- The speaker ----------

/// Spoken text: the sample rate and the 16-bit mono PCM as it is made, in whole samples.
type Speech = { Rate: int; Pcm: TaskSeq<byte array> }

/// A person's frozen voice (#46): a clip (WAV) and what it says.
type Clip = { Text: string; Wav: byte array }

/// What reads the narration aloud. The engine talks to this record only, so the voice can change later (PLAN, Voice).
type Speaker =
    {
        /// Speak one sentence in the clip's voice, or the narrator's (None); `first`: the page's first, whose leading
        /// silence is trimmed (Holly's trim_lead).
        Speak: string -> Clip option -> bool -> CancellationToken -> Task<Result<Speech, string>>
        /// A new voice from a description, saying these words (#46): a whole WAV.
        Design: string -> string -> CancellationToken -> Task<Result<byte array, string>>
        /// Move the voice model out of GPU memory (before a picture is drawn: PLAN, VRAM).
        /// `Speak` brings it back.
        Park: CancellationToken -> Task<Result<unit, string>>
    }

/// The sidecar's address (voice/server.py).
let defaultAddress = Uri "http://127.0.0.1:8766"

/// VoxCPM2's rate, if the sidecar's answer does not say.
let defaultRate = 48_000

/// The stream's bytes in whole samples, as they arrive. A loop with mutable locals (the CLAUDE.md exception): written
/// recursively, each read nested one enumerator deeper and a body of 2,000 small reads overflowed the stack (SpeechTests).
let private readWhole (stream: Stream) (ct: CancellationToken) : TaskSeq<byte array> =
    taskSeq {
        let buffer = Array.zeroCreate<byte> 16_384
        let mutable carried: byte array = [||]
        let mutable reading = true

        while reading do
            let! read = stream.ReadAsync(buffer.AsMemory(), ct)

            if read = 0 then
                reading <- false
            else
                let whole, carry = wholeSamples carried buffer[.. read - 1]
                carried <- carry

                if whole.Length > 0 then
                    yield whole
    }

/// The answer's error text, short.
let private failure (response: HttpResponseMessage) (ct: CancellationToken) =
    task {
        let! body = response.Content.ReadAsStringAsync ct
        let body = if body.Length > 200 then body.Substring(0, 200) else body
        return $"the voice answered {int response.StatusCode}: {body}"
    }

/// A POST to the sidecar, its answer read by `read`.
let private post
    (http: HttpClient)
    (address: Uri)
    (path: string)
    (content: HttpContent | null)
    (read: HttpContent -> Task<'T>)
    (ct: CancellationToken)
    =
    task {
        try
            use! response = http.PostAsync(Uri(address, path), content, ct)

            if response.IsSuccessStatusCode then
                let! value = read response.Content
                return Ok value
            else
                let! error = failure response ct
                return Error error
        with error ->
            return Error $"the voice at {address} did not answer {path}: {error.Message}"
    }

/// A 16-bit mono WAV packed as FLAC by the sidecar's /flac (the same samples in less room), for a page's saved audio.
let flac (http: HttpClient) (address: Uri) (wav: byte array) (ct: CancellationToken) =
    task {
        use content = new ByteArrayContent(wav)
        content.Headers.ContentType <- Headers.MediaTypeHeaderValue "audio/wav"
        return! post http address "/flac" content _.ReadAsByteArrayAsync(ct) ct
    }

/// The voice sidecar at `address` (voice/server.py: /speak streams L16 PCM, /design answers a WAV, /park).
/// `http` should have no timeout of its own: the caller's token bounds each sentence.
let sidecar (http: HttpClient) (address: Uri) : Speaker =
    let speak (text: string) (clip: Clip option) (first: bool) (ct: CancellationToken) =
        task {
            try
                let request =
                    new HttpRequestMessage(
                        HttpMethod.Post,
                        Uri(address, "/speak"),
                        Content =
                            JsonContent.Create
                                {| text = text
                                   trim_lead = first
                                   // The voice of the person speaking (#46); null is the narrator.
                                   voice =
                                    clip
                                    |> Option.map (fun clip ->
                                        box
                                            {| text = clip.Text
                                               wav = Convert.ToBase64String clip.Wav |})
                                    |> Option.toObj |}
                    )

                let! response = http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)

                if not response.IsSuccessStatusCode then
                    let! error = failure response ct
                    response.Dispose()
                    return Error error
                else
                    let rate =
                        match response.Headers.TryGetValues "X-Sample-Rate" with
                        | true, NonNull values ->
                            values
                            |> Seq.tryHead
                            |> Option.bind (fun value ->
                                match Int32.TryParse value with
                                | true, rate when rate > 0 -> Some rate
                                | _ -> None)
                            |> Option.defaultValue defaultRate
                        | _ -> defaultRate

                    let pcm =
                        taskSeq {
                            use response = response
                            use! stream = response.Content.ReadAsStreamAsync ct
                            yield! readWhole stream ct
                        }

                    return Ok { Rate = rate; Pcm = pcm }
            with error ->
                return Error $"the voice at {address} did not answer: {error.Message}"
        }

    /// A person's line of one word: said with more after it, and cut. As it is when the voice made no pause.
    let speakWord (word: string) (clip: Clip option) (first: bool) (ct: CancellationToken) =
        task {
            match! speak (withMore word) clip first ct with
            | Error error -> return Error error
            | Ok said ->
                let! chunks = said.Pcm |> TaskSeq.toArrayAsync

                match untilPause said.Rate (Array.concat chunks) with
                | Some pcm ->
                    return
                        Ok
                            { said with
                                Pcm = taskSeq { yield pcm } }
                | None -> return! speak word clip first ct
        }

    let design (description: string) (words: string) (ct: CancellationToken) =
        task {
            use content =
                JsonContent.Create
                    {| description = description
                       text = words |}

            return! post http address "/design" content _.ReadAsByteArrayAsync(ct) ct
        }

    { Speak = fun text clip -> (if clip.IsSome && isOneWord text then speakWord else speak) text clip
      Design = design
      Park = fun ct -> post http address "/park" null (fun _ -> Task.FromResult()) ct }
