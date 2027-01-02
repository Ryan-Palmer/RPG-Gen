/// The voice eval (#14; docs/evals.md "Voice"): each saved page's audio (voice/<n>.flac or .wav) checked in code, and
/// its words heard again by the sidecar's speech-to-text (POST /transcribe, faster-whisper) and scored against the
/// sentences the page was given to speak. Reported only, never a gate, until the marks are calibrated on live audio.
module RPGGen.Eval.VoiceEval

open System
open System.IO
open System.Net.Http
open System.Text
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

// ---------- Words and word error rate ----------

let private notWord = Regex(@"[^\p{L}\p{N}']+", RegexOptions.Compiled)

/// The words of a text as speech-to-text is scored: lower case, no punctuation (a dash or hyphen splits two words),
/// curly apostrophes straight, apostrophes kept inside a word ("don't") and trimmed from its ends.
let words (text: string) : string list =
    let straight = Text.straighten (text.ToLowerInvariant())

    notWord.Replace(straight, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map _.Trim('\'')
    |> Array.filter (fun word -> word <> "")
    |> List.ofArray

/// One place where what was heard differs from what was said to be spoken.
type Difference =
    /// The voice was heard to say `heard` where the text has `expected`.
    | Replaced of expected: string * heard: string
    /// A word of the text that was not heard.
    | Missed of string
    /// A word heard that is not in the text.
    | Added of string

let describe (difference: Difference) =
    match difference with
    | Replaced(expected, heard) -> $"{expected} -> {heard}"
    | Missed word -> $"-{word}"
    | Added word -> $"+{word}"

/// Edit distances between the first i expected words and the first j heard words, row i (Levenshtein).
let private distances (expected: string array) (heard: string array) : int array array =
    expected
    |> Array.scan
        (fun (above: int array) word ->
            heard
            |> Array.indexed
            |> Array.scan
                (fun left (column, heardWord) ->
                    let cost = if word = heardWord then 0 else 1
                    min (min (above[column + 1] + 1) (left + 1)) (above[column] + cost))
                (above[0] + 1))
        (Array.init (heard.Length + 1) id)

/// Walk the distances back from the end, collecting the differences (the list ends up in text order).
[<TailCall>]
let rec private trace
    (matrix: int array array)
    (expected: string array)
    (heard: string array)
    (row: int)
    (column: int)
    (found: Difference list)
    =
    if row = 0 && column = 0 then
        found
    elif
        row > 0
        && column > 0
        && matrix[row][column] = matrix[row - 1][column - 1] + (if expected[row - 1] = heard[column - 1] then 0 else 1)
    then
        let found =
            if expected[row - 1] = heard[column - 1] then
                found
            else
                Replaced(expected[row - 1], heard[column - 1]) :: found

        trace matrix expected heard (row - 1) (column - 1) found
    elif row > 0 && matrix[row][column] = matrix[row - 1][column] + 1 then
        trace matrix expected heard (row - 1) column (Missed expected[row - 1] :: found)
    else
        trace matrix expected heard row (column - 1) (Added heard[column - 1] :: found)

/// The word error rate of what was heard against what was to be said: `Words` in the text, the differences (each a
/// substitution, a deletion or an insertion), and `Rate` = differences / words (more than 1 is possible; no words in
/// the text: 0 if nothing was heard, else 1).
type WordErrors =
    { Words: int
      Differences: Difference list
      Rate: float }

let wordErrors (expected: string) (heard: string) : WordErrors =
    let expected = words expected |> Array.ofList
    let heard = words heard |> Array.ofList
    let matrix = distances expected heard
    let differences = trace matrix expected heard expected.Length heard.Length []

    { Words = expected.Length
      Differences = differences
      Rate = float differences.Length / float (max 1 expected.Length) }

// ---------- The audio ----------

/// 16-bit mono PCM and its sample rate: what the sidecar speaks and the store keeps (Speech.wavHeader).
type Wav = { Rate: int; Samples: int16 array }

/// The chunks of a RIFF file after its 12-byte header: id -> (start, length) of the data, the first of each id. A
/// length that runs past the end of the file (a streamed WAV's header) is cut to what is there.
[<TailCall>]
let rec private chunks (bytes: byte array) (position: int) (found: Map<string, int * int>) =
    if position + 8 > bytes.Length then
        found
    else
        let id = Encoding.ASCII.GetString(bytes, position, 4)
        let size = BitConverter.ToInt32(bytes, position + 4)
        let start = position + 8
        let length = if size < 0 || size > bytes.Length - start then bytes.Length - start else size
        let found = if found.ContainsKey id then found else found.Add(id, (start, length))
        chunks bytes (start + length + length % 2) found

/// A WAV file's 16-bit mono PCM, or why it is not one.
let parseWav (bytes: byte array) : Result<Wav, string> =
    if
        bytes.Length < 12
        || Encoding.ASCII.GetString(bytes, 0, 4) <> "RIFF"
        || Encoding.ASCII.GetString(bytes, 8, 4) <> "WAVE"
    then
        Error "not a WAV file"
    else
        let found = chunks bytes 12 Map.empty

        match found.TryFind "fmt ", found.TryFind "data" with
        | Some(format, length), Some(data, dataLength) when length >= 16 ->
            let tag = BitConverter.ToInt16(bytes, format)
            let channels = BitConverter.ToInt16(bytes, format + 2)
            let rate = BitConverter.ToInt32(bytes, format + 4)
            let bits = BitConverter.ToInt16(bytes, format + 14)

            if tag <> 1s || channels <> 1s || bits <> 16s then
                Error $"expected 16-bit mono PCM, found format {tag}, {channels} channel(s), {bits} bits"
            elif rate <= 0 then
                Error "the WAV's sample rate is not positive"
            else
                Ok
                    { Rate = rate
                      Samples = Array.init (dataLength / 2) (fun index -> BitConverter.ToInt16(bytes, data + 2 * index)) }
        | None, _ -> Error "the WAV has no fmt chunk"
        | _, None -> Error "the WAV has no data chunk"
        | _ -> Error "the WAV's fmt chunk is too short"

/// A sample at full scale: what the sidecar's `to_pcm16` writes for anything its clip cut (voice/engine.py).
let fullScale = 32767

/// A sound at or below this peak is silence: -40 dBFS, the sidecar's own SILENCE_LEVEL (voice/engine.py).
let silenceLevel = 0.01

/// Silence is judged in windows of this many seconds (the peak of each), so a tone's zero crossings are not silence.
let windowSeconds = 0.01

/// What the code finds in one page's audio.
type Checks =
    {
        Seconds: float
        /// The loudest sample, 0 to 1.
        Peak: float
        /// Samples at full scale (a clipped sound sits there for a run of samples).
        ClippedSamples: int
        /// Silence before the first sound, between the first and the last (the longest stretch), and after the last.
        LeadingSilence: float
        LongestInnerSilence: float
        TrailingSilence: float
    }

let analyse (wav: Wav) : Checks =
    let seconds = float wav.Samples.Length / float wav.Rate
    let windowSize = max 1 (int (float wav.Rate * windowSeconds))
    let window = float windowSize / float wav.Rate

    let loud =
        wav.Samples
        |> Array.chunkBySize windowSize
        |> Array.map (fun samples ->
            float (samples |> Array.map (fun sample -> abs (int sample)) |> Array.max) / float fullScale)
        |> Array.map (fun peak -> peak > silenceLevel)

    let peak =
        match wav.Samples with
        | [||] -> 0.0
        | samples -> float (samples |> Array.map (fun sample -> abs (int sample)) |> Array.max) / float fullScale

    let clipped = wav.Samples |> Array.filter (fun sample -> abs (int sample) >= fullScale) |> Array.length

    match Array.tryFindIndex id loud, Array.tryFindIndexBack id loud with
    | Some first, Some last ->
        let longestRun, _ =
            loud[first..last]
            |> Array.fold
                (fun (longest, current) isLoud -> if isLoud then longest, 0 else max longest (current + 1), current + 1)
                (0, 0)

        { Seconds = seconds
          Peak = peak
          ClippedSamples = clipped
          LeadingSilence = float first * window
          LongestInnerSilence = float longestRun * window
          TrailingSilence = max 0.0 (seconds - float (last + 1) * window) }
    | _ ->
        // No sound at all: all of it is leading silence.
        { Seconds = seconds
          Peak = peak
          ClippedSamples = clipped
          LeadingSilence = seconds
          LongestInnerSilence = 0.0
          TrailingSilence = 0.0 }

// ---------- Marks (provisional) ----------

/// Marks set on 10 Dec before any live audio was scored: the word error rate from Phase 0's cloned-voice readings
/// (0 to 1.7% on single paragraphs), the rest by judgment. They only flag a page in the report; nothing gates on them
/// until a live run has shown their spread (docs/evals.md "Voice").
type Marks =
    {
        MaxWer: float
        /// Seconds of silence before the first sound (the sidecar trims the first sentence's, so a long one is a fault).
        MaxLeadingSilence: float
        /// The longest silence between two sounds: a sentence gap of a second or more is a stall.
        MaxInnerSilence: float
        /// Speaking seconds per audio second: above 1 the live playback underruns between sentences.
        MaxRealTimeFactor: float
        /// Seconds from asking for a page's first sentence to its first sound.
        MaxFirstAudio: float
    }

let marks =
    { MaxWer = 0.05
      MaxLeadingSilence = 0.5
      MaxInnerSilence = 1.5
      MaxRealTimeFactor = 1.0
      MaxFirstAudio = 2.0 }

// ---------- One page ----------

type PageScore =
    {
        Page: int
        Audio: string
        /// The sentences the page was given to speak (Speech.sentences of its narration), and what was heard.
        Expected: string
        Heard: string
        Words: int
        Errors: int
        Wer: float
        /// Where the two differ: `expected -> heard`, `-missed`, `+added`.
        Differences: string list
        Checks: Checks
        /// From the page's recorded timings (voice.jsonl): seconds spent speaking, speaking seconds per audio second,
        /// and seconds from asking for the first sentence to its first sound. None for audio saved without them.
        SpeakSeconds: float option
        RealTimeFactor: float option
        FirstAudio: float option
        Flags: string list
    }

type Unscored = { Page: int; Reason: string }

type PageOutcome =
    | Scored of PageScore
    /// The page has narration and no audio (the voice was off, or failed on it).
    | Silent of page: int
    | Unscored of Unscored

let private percent (value: float) = (value * 100.0).ToString("0.0") + "%"

/// The marks a page misses, in words.
let flags (marks: Marks) (score: PageScore) : string list =
    [ if score.Wer > marks.MaxWer then
          $"WER {percent score.Wer} (mark {percent marks.MaxWer})"
      if score.Checks.ClippedSamples > 0 then
          $"clipped: {score.Checks.ClippedSamples} samples at full scale"
      if score.Checks.LeadingSilence > marks.MaxLeadingSilence then
          $"leading silence {score.Checks.LeadingSilence:F2} s (mark {marks.MaxLeadingSilence} s)"
      if score.Checks.LongestInnerSilence > marks.MaxInnerSilence then
          $"inner silence {score.Checks.LongestInnerSilence:F2} s (mark {marks.MaxInnerSilence} s)"
      match score.RealTimeFactor with
      | Some factor when factor > marks.MaxRealTimeFactor ->
          $"real-time factor {factor:F2} (mark {marks.MaxRealTimeFactor})"
      | _ -> ()
      match score.FirstAudio with
      | Some first when first > marks.MaxFirstAudio -> $"first audio {first:F2} s (mark {marks.MaxFirstAudio} s)"
      | _ -> () ]

/// What speech-to-text heard in a WAV's bytes: the text, or why not.
type Transcribe = byte array -> Task<Result<string, string>>

/// A FLAC file's bytes as a WAV's, or why not.
type Decode = byte array -> Task<Result<byte array, string>>

/// Score one page: its audio read from `storyFolder` (a FLAC through `decode`), heard by `transcribe`, and checked.
/// Pages with no narration are left to the caller.
let scorePage (transcribe: Transcribe) (decode: Decode) (storyFolder: string) (page: Page) : Task<PageOutcome> =
    task {
        match page.Audio with
        | None -> return Silent page.Number
        | Some relative ->
            let path = Path.Combine(storyFolder, relative.Replace('/', Path.DirectorySeparatorChar))

            if not (File.Exists path) then
                return
                    Unscored
                        { Page = page.Number
                          Reason = $"{relative} is missing" }
            else
                let! decoded =
                    let bytes = File.ReadAllBytes path

                    if relative.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) then
                        decode bytes
                    else
                        Task.FromResult(Ok bytes)

                match decoded |> Result.bind (fun bytes -> parseWav bytes |> Result.map (fun wav -> bytes, wav)) with
                | Error reason ->
                    return
                        Unscored
                            { Page = page.Number
                              Reason = $"{relative}: {reason}" }
                | Ok(bytes, wav) ->
                    match! transcribe bytes with
                    | Error reason ->
                        return
                            Unscored
                                { Page = page.Number
                                  Reason = $"not transcribed: {reason}" }
                    | Ok heard ->
                        let expected = Speech.sentences page.Narration |> String.concat " "
                        let errors = wordErrors expected heard
                        let checks = analyse wav
                        let speak = page.Timings.TryFind "voice"

                        let score =
                            { Page = page.Number
                              Audio = relative
                              Expected = expected
                              Heard = heard
                              Words = errors.Words
                              Errors = errors.Differences.Length
                              Wer = errors.Rate
                              Differences = errors.Differences |> List.map describe
                              Checks = checks
                              SpeakSeconds = speak
                              RealTimeFactor =
                                speak
                                |> Option.filter (fun _ -> checks.Seconds > 0.0)
                                |> Option.map (fun seconds -> seconds / checks.Seconds)
                              FirstAudio = page.Timings.TryFind "voice-first"
                              Flags = [] }

                        return Scored { score with Flags = flags marks score }
    }

// ---------- The scorecard ----------

type Summary =
    {
        Pages: int
        Words: int
        Errors: int
        /// Errors over words, pooled over the pages (longer pages count for more).
        Wer: float
        WorstWer: float
        ClippedPages: int
        LongestLeadingSilence: float
        LongestInnerSilence: float
        /// Speaking seconds over audio seconds, pooled over the pages that have timings; and the worst page's.
        RealTimeFactor: float option
        WorstRealTimeFactor: float option
        FirstAudioMedian: float option
        FirstAudioMax: float option
        FlaggedPages: int
    }

type Scorecard =
    {
        Story: string
        /// The sidecar the transcripts came from.
        Sidecar: string
        Marks: Marks
        Summary: Summary
        Pages: PageScore list
        /// Pages with narration but no audio.
        Silent: int list
        Unscored: Unscored list
    }

let private median (values: float list) = if values.IsEmpty then None else Some(Stats.median values)

let summarise (scores: PageScore list) : Summary =
    let words = scores |> List.sumBy _.Words
    let errors = scores |> List.sumBy _.Errors
    let timed = scores |> List.filter (fun score -> score.SpeakSeconds.IsSome)
    let factors = scores |> List.choose _.RealTimeFactor
    let firsts = scores |> List.choose _.FirstAudio

    { Pages = scores.Length
      Words = words
      Errors = errors
      Wer = float errors / float (max 1 words)
      WorstWer = scores |> List.map _.Wer |> List.fold max 0.0
      ClippedPages = scores |> List.filter (fun score -> score.Checks.ClippedSamples > 0) |> List.length
      LongestLeadingSilence = scores |> List.map _.Checks.LeadingSilence |> List.fold max 0.0
      LongestInnerSilence = scores |> List.map _.Checks.LongestInnerSilence |> List.fold max 0.0
      RealTimeFactor =
        match timed |> List.sumBy _.Checks.Seconds with
        | 0.0 -> None
        | audio -> Some((timed |> List.sumBy (fun score -> score.SpeakSeconds |> Option.defaultValue 0.0)) / audio)
      WorstRealTimeFactor = if factors.IsEmpty then None else Some(List.max factors)
      FirstAudioMedian = median firsts
      FirstAudioMax = if firsts.IsEmpty then None else Some(List.max firsts)
      FlaggedPages = scores |> List.filter (fun score -> not score.Flags.IsEmpty) |> List.length }

/// Score every page of a story that has narration.
let score
    (transcribe: Transcribe)
    (decode: Decode)
    (sidecar: string)
    (storyFolder: string)
    (story: Store.Story)
    : Task<Scorecard> =
    task {
        let! outcomes =
            story.Pages
            |> List.filter (fun page -> page.Narration.Trim() <> "")
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (scorePage transcribe decode storyFolder)
            |> TaskSeq.toListAsync

        let scores =
            outcomes
            |> List.choose (function
                | Scored score -> Some score
                | _ -> None)

        return
            { Story = story.Header.Id
              Sidecar = sidecar
              Marks = marks
              Summary = summarise scores
              Pages = scores
              Silent =
                outcomes
                |> List.choose (function
                    | Silent page -> Some page
                    | _ -> None)
              Unscored =
                outcomes
                |> List.choose (function
                    | Unscored unscored -> Some unscored
                    | _ -> None) }
    }

// ---------- The sidecar ----------

/// Speech-to-text by the voice sidecar: POST /transcribe with the WAV's bytes (voice/server.py). The first call loads
/// the model there (a few seconds), so `http` needs a long timeout.
let sidecarTranscriber (http: HttpClient) (address: Uri) : Transcribe =
    fun bytes ->
        task {
            try
                use content = new ByteArrayContent(bytes)
                content.Headers.ContentType <- Headers.MediaTypeHeaderValue "audio/wav"
                use! response = http.PostAsync(Uri(address, "/transcribe"), content)
                let! body = response.Content.ReadAsStringAsync()

                if not response.IsSuccessStatusCode then
                    return Error $"the sidecar answered {int response.StatusCode}: {body}"
                else
                    use document = JsonDocument.Parse body

                    match document.RootElement.TryGetProperty "text" with
                    | true, text -> return Ok(text.GetString() |> Option.ofObj |> Option.defaultValue "")
                    | _ -> return Error $"the sidecar's answer has no text: {body}"
            with error ->
                return Error $"the sidecar at {address} did not answer: {error.Message}"
        }

/// The sidecar's POST /wav: a saved FLAC as the WAV it was packed from.
let sidecarDecoder (http: HttpClient) (address: Uri) : Decode =
    fun bytes ->
        task {
            try
                use content = new ByteArrayContent(bytes)
                content.Headers.ContentType <- Headers.MediaTypeHeaderValue "audio/flac"
                use! response = http.PostAsync(Uri(address, "/wav"), content)

                if response.IsSuccessStatusCode then
                    let! wav = response.Content.ReadAsByteArrayAsync()
                    return Ok wav
                else
                    return Error $"the sidecar could not decode the FLAC (it answered {int response.StatusCode})"
            with error ->
                return Error $"the sidecar at {address} did not answer: {error.Message}"
        }

// ---------- Report ----------

let private optional (format: float -> string) (value: float option) =
    value |> Option.map format |> Option.defaultValue "-"

let private two (value: float option) = optional (fun number -> number.ToString("0.00")) value

let private line (score: PageScore) =
    let checks = score.Checks
    let flagged = String.Join("; ", score.Flags)

    $"%4d{score.Page} %6d{score.Words} %7s{percent score.Wer} %7d{checks.ClippedSamples} %6.2f{checks.LeadingSilence} %6.2f{checks.LongestInnerSilence} %6s{two score.RealTimeFactor} %6s{two score.FirstAudio}  {flagged}"

/// The scorecard as text for the terminal.
let report (scorecard: Scorecard) =
    let summary = scorecard.Summary

    [ yield $"voice eval of story {scorecard.Story} (transcripts from {scorecard.Sidecar})"
      yield "page  words     WER   clips   lead    gap    RTF  first  flags"
      yield! scorecard.Pages |> List.map line
      yield
          $"{summary.Pages} pages scored, {summary.Words} words, WER {percent summary.Wer} pooled (worst page {percent summary.WorstWer}), {summary.ClippedPages} clipped, longest lead {summary.LongestLeadingSilence:F2} s, longest gap {summary.LongestInnerSilence:F2} s, RTF {two summary.RealTimeFactor} (worst {two summary.WorstRealTimeFactor}), first audio median {two summary.FirstAudioMedian} s max {two summary.FirstAudioMax} s, {summary.FlaggedPages} flagged"
      if not scorecard.Silent.IsEmpty then
          yield $"silent pages (narration, no audio): {scorecard.Silent}"
      for unscored in scorecard.Unscored do
          yield $"page {unscored.Page} not scored: {unscored.Reason}" ]
    |> String.concat "\n"

/// `voice <story folder> [--out <file>] [--voice <url>]`: score a saved story's audio. The sidecar must be answering
/// (it loads speech-to-text on the first page). Writes the scorecard (default: evals/runs/<stamp>-voice-<story>/
/// scorecard.json) and prints it. 0 if every page with narration was scored or left silent by the voice; 1 if the story
/// or sidecar cannot be used or a page could not be scored.
let run (repoRoot: string) (storyFolder: string) (address: Uri) (out: string option) : Task<int> =
    task {
        let folder =
            Path.GetFullPath(storyFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)

        let id = Path.GetFileName folder

        let root =
            Path.GetDirectoryName folder
            |> Option.ofObj
            |> Option.defaultValue (Directory.GetCurrentDirectory())
            |> Store.StoriesRoot

        match Store.load root id with
        | Error error ->
            eprintfn "%s: %s" folder error
            return 1
        | Ok story ->
            use http = new HttpClient(Timeout = TimeSpan.FromMinutes 10.0)

            let! health =
                task {
                    try
                        use! response = http.GetAsync(Uri(address, "/health"))
                        return response.IsSuccessStatusCode
                    with _ ->
                        return false
                }

            if not health then
                eprintfn
                    "the voice sidecar is not answering at %O (start it: see CLAUDE.md, Machine and services)"
                    address

                return 1
            else
                let! scorecard =
                    score (sidecarTranscriber http address) (sidecarDecoder http address) (string address) folder story

                let output =
                    out
                    |> Option.defaultValue (
                        Path.Combine(RunsRoot.folder repoRoot, $"""{RunsRoot.stamp ()}-voice-{id}""", "scorecard.json")
                    )

                Directory.CreateDirectory(
                    Path.GetDirectoryName(Path.GetFullPath output) |> Option.ofObj |> Option.defaultValue "."
                )
                |> ignore

                File.WriteAllText(output, JsonSerializer.Serialize(scorecard, Runner.reportOptions))
                printfn "%s\nwritten: %s" (report scorecard) output
                return (if scorecard.Unscored.IsEmpty then 0 else 1)
    }
