/// The voices of the character form (#656, #655): each take is a clip, made from the "How they sound" words or recorded by
/// the reader, and that clip saying a line. Kept in a folder that is not the library's until a save chooses one.
module RPGGen.Server.VoiceTakes

open System
open System.IO
open System.Security.Cryptography
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine

type Desk =
    { Folder: string
      Voice: Voice.Voice
      Log: Log.Note -> unit }

/// What every take says, so that takes are told apart by the voice alone.
let line =
    "Oh, do come in, and shut the door behind you. I have a story to tell, and it is not a short one."

/// How many takes are kept: enough to go back and forth between.
let private most = 12

// ---------- A recording ----------

/// What the page records at.
let private rate = 48_000

/// The script takes a little under thirty seconds; some read slowly. The voice service takes no more than 45 s (`MAX_SENT_CLIP_S`). Under ten it was not read to its end.
let private shortest, private longest = 10, 45

/// The longest recording taken: a 44-byte header and 45 s of 48 kHz 16-bit mono.
let maxBytes = 44 + rate * 2 * longest

let tooLong = $"that was too long: read for up to {longest - 1} seconds"

/// A hundredth of a second.
let private window = rate / 100

/// An rms of -50 dBFS: under it there is no voice to copy.
let private faintest = 104.0

/// An rms of -27 dBFS, about what a made clip has.
let private level = 32768.0 * Math.Pow(10.0, -27.0 / 20.0)

/// The quiet left at each end: 0.2 s.
let private margin = window * 20

let private rmsOf (samples: int16 array) =
    samples |> Array.averageBy (fun sample -> float sample * float sample) |> sqrt

/// A recording without the silence at its ends and brought to one loudness; None when it is all but silent.
let private prepared (samples: int16 array) : int16 array option =
    let loudness = samples |> Array.chunkBySize window |> Array.map rmsOf
    // The loud end of it, past a click or two.
    let loud = (Array.sort loudness)[loudness.Length * 95 / 100]

    if loud < faintest then
        None
    else
        let quiet = max faintest (0.06 * loud)
        let first = loudness |> Array.findIndex (fun one -> one >= quiet)
        let last = loudness |> Array.findIndexBack (fun one -> one >= quiet)
        let from = max 0 (first * window - margin)
        let till = min samples.Length ((last + 1) * window + margin)
        let voiced = samples[from .. till - 1]
        let peak = voiced |> Array.map (fun sample -> abs (int sample)) |> Array.max
        let gain = min (level / rmsOf voiced) (32767.0 / float peak)

        Some(voiced |> Array.map (fun sample -> int16 (Math.Round(float sample * gain))))

/// The page's recording (48 kHz 16-bit mono WAV with a 44-byte header) made ready to be a clip, or why not, in words for
/// the reader. Only that header is read: one claiming another rate could make a few bytes into hours.
let cleaned (wav: byte array) : Result<byte array, string> =
    if wav.Length > maxBytes then
        Error tooLong
    elif
        wav.Length < 44
        || (wav.Length - 44) % 2 <> 0
        || Array.take 44 wav <> Speech.wavHeader rate (wav.Length - 44)
    then
        Error "the recording could not be read"
    elif wav.Length < 44 + rate * 2 * shortest then
        Error $"that was too short: read for at least {shortest} seconds"
    else
        let samples =
            Array.init ((wav.Length - 44) / 2) (fun index -> BitConverter.ToInt16(wav, 44 + 2 * index))

        match prepared samples with
        | None -> Error "nothing could be heard: is the microphone on?"
        | Some voiced ->
            let pcm = voiced |> Array.collect BitConverter.GetBytes
            Ok(Array.append (Speech.wavHeader rate pcm.Length) pcm)

// ---------- The folder ----------

let private named = Regex(@"\A(made|recorded)-[0-9a-f]{16}\z")

let private clipFile (desk: Desk) (id: string) = Path.Combine(desk.Folder, id + ".wav")

let private lineFile (desk: Desk) (id: string) = Path.Combine(desk.Folder, id + ".line.wav")

/// The files of the take `id` (its clip, and the clip saying the line), if it is one and both are there.
let find (desk: Desk) (id: string) : (string * string) option =
    Some id
    |> Option.filter named.IsMatch
    |> Option.map (fun id -> clipFile desk id, lineFile desk id)
    |> Option.filter (fun (clip, said) -> File.Exists clip && File.Exists said)

let private prune (desk: Desk) =
    DirectoryInfo(desk.Folder).GetFiles "*.line.wav"
    |> Array.sortByDescending _.LastWriteTimeUtc
    |> Array.indexed
    |> Array.filter (fun (index, _) -> index >= most)
    |> Array.iter (fun (_, file) ->
        let id = file.Name.Replace(".line.wav", "")
        file.Delete()
        File.Delete(clipFile desk id))

let private stored (desk: Desk) (kind: string) (take: Voice.Take) =
    let id = $"{kind}-{RandomNumberGenerator.GetHexString(16, true)}"
    Directory.CreateDirectory desk.Folder |> ignore
    Store.writeWhole (clipFile desk id) take.Clip
    Store.writeWhole (lineFile desk id) take.Line
    prune desk
    id

// ---------- Takes ----------

let private taken (desk: Desk) (kind: string) (source: Voice.TakeSource) (ct: CancellationToken) =
    task {
        let failed (error: string) =
            if not ct.IsCancellationRequested then
                desk.Log(Log.because "no voice for the character form" error)

            Error error

        match! Voice.take desk.Voice source line ct with
        | Error error -> return failed error
        | Ok take ->
            try
                return Ok(stored desk kind take)
            with error ->
                return failed error.Message
    }

/// What a voice is designed from, as a story would put it: who the form says they are, then their words.
let private described (character: LibraryCharacter) (words: string) =
    let look = character.Hero.Looks

    // A voice may be made before the looks are written.
    let plain =
        if String.IsNullOrWhiteSpace look || look.Length > Creation.maxLine then "a stranger" else look

    Sketches.sitterOf
        { character with
            Talk = None
            Voice = None
            Hero = { character.Hero with Looks = plain } }
    |> Option.map (fun person -> Clips.sounding person words)
    |> Option.defaultValue words

/// A new voice for `character` from `words`: the take's id.
let make
    (desk: Desk)
    (character: LibraryCharacter)
    (words: string)
    (ct: CancellationToken)
    : Task<Result<string, string>> =
    taken desk "made" (Voice.Described(described character words)) ct

/// The reader's recording as a take (`cleaned` first): its id.
let record (desk: Desk) (wav: byte array) (ct: CancellationToken) : Task<Result<string, string>> =
    taken desk "recorded" (Voice.Recorded wav) ct

/// The card `id`, just saved, takes the take `take` for its voice. A failure costs only that, never the save.
let adopt (desk: Desk) (root: CharacterStore.LibraryRoot) (id: string) (take: string) =
    let failed (error: string) = desk.Log(Log.because "a voice was not kept" error)

    match find desk take with
    | None -> failed "there is no such take"
    | Some(clip, _) -> CharacterStore.keepVoice root id (take.StartsWith "recorded-") clip |> Result.defaultWith failed
