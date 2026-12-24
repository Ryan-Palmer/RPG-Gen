/// The music library (#47, docs/design/music.md): a few clips for each mood, made with ACE-Step v1 through ComfyUI and
/// shared by every story. The page loops and crossfades them. A new one is made between turns when the reader asks for
/// another tune (#320, docs/design/music-refresh.md).
module RPGGen.Engine.Music

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core.MusicMoods
open RPGGen.Engine.Comfy

/// What ACE-Step is asked for: mood and instruments, never a named artist or piece.
let tags (mood: MusicMood) =
    let score =
        match mood with
        | Calm -> "calm, warm, peaceful, soft lute, wooden flute, gentle harp, slow, 70 bpm"
        | Mystery -> "mysterious, curious, sparse, celesta, low strings, soft bells, airy pads, slow, 65 bpm"
        | Tension -> "tense, quiet, uneasy, low cello drone, muted plucked strings, distant frame drum, slow, 60 bpm"
        | Peril -> "urgent, anxious, driving, staccato strings, hand drums, low brass, 120 bpm"
        | Battle -> "battle, fierce, heroic, war drums, full brass, fast strings, 140 bpm"
        | Sorrow -> "sorrowful, lonely, tender, solo cello, slow piano, soft strings, 55 bpm"
        | Triumph -> "triumphant, joyful, bright, horns, strings, tambourine, folk dance, 110 bpm"

    $"instrumental, medieval fantasy, acoustic, background score, no vocals, {score}"

/// One clip of the library. Its seed is fixed by mood and take, so it can be made again.
type Clip =
    { Mood: MusicMood
      Take: int
      Seconds: int }

/// A clip of a minute.
let clip (mood: MusicMood) (take: int) =
    { Mood = mood
      Take = take
      Seconds = 60 }

let seed (mood: MusicMood) (take: int) = uint64 (47000 + 100 * List.findIndex ((=) mood) all + take)

let fileName (clip: Clip) = $"{key clip.Mood}-{clip.Take}.mp3"

/// The mood and take of a library file by its name ("calm-2.mp3"); None for any other file.
let takeOf (file: string) : (MusicMood * int) option =
    let named = Regex.Match(file, @"^([a-z]+)-(\d{1,6})\.mp3$")

    if named.Success then
        all
        |> List.tryFind (fun mood -> key mood = named.Groups[1].Value)
        |> Option.map (fun mood -> mood, int named.Groups[2].Value)
    else
        None

/// Memory a clip may need on top of what is in use (MiB; measured: 8,000 to 8,300; at rest the card holds up to 21,100).
let neededMiB = 9000

/// ComfyUI's own instrumental template for ACE-Step v1 (audio_ace_step_1_t2a_instrumentals), with our words and seed and a
/// sampler like ACE-Step's own, which won Ryan's blind test (docs/design/music.md section 7): 60 steps, shift 3, and APG
/// guidance at 15 over the middle half, none outside it. 0.242 and 0.742 lie half a step before steps 15 and 45, as ComfyUI
/// counts a step on a bound as inside. The model and the sampler are named here only.
let graph (clip: Clip) : Graph =
    [ node "checkpoint" "CheckpointLoaderSimple" [ "ckpt_name", Text "ace_step_v1_3.5b.safetensors" ]
      node "sampling" "ModelSamplingSD3" [ "model", link "checkpoint"; "shift", Number 3.0 ]
      node
          "apg"
          "APG"
          [ "model", link "sampling"
            "eta", Number 0.0
            "norm_threshold", Number 7.0
            "momentum", Number -0.75 ]
      node
          "guided"
          "CFGOverride"
          [ "model", link "apg"
            "cfg", Number 15.0
            "start_percent", Number 0.242
            "end_percent", Number 0.742 ]
      node
          "words"
          "TextEncodeAceStepAudio"
          [ "clip", Link("checkpoint", 1)
            "tags", Text(tags clip.Mood)
            "lyrics", Text "[instrumental]"
            "lyrics_strength", Number 0.99 ]
      node "nothing" "ConditioningZeroOut" [ "conditioning", link "words" ]
      node "empty" "EmptyAceStepLatentAudio" [ "seconds", Number(float clip.Seconds); "batch_size", Whole 1L ]
      node
          "sampler"
          "KSampler"
          [ "model", link "guided"
            "seed", Seed(seed clip.Mood clip.Take)
            "steps", Whole 60L
            "cfg", Number 1.0
            "sampler_name", Text "euler"
            "scheduler", Text "simple"
            "positive", link "words"
            "negative", link "nothing"
            "latent_image", link "empty"
            "denoise", Number 1.0 ]
      node "decode" "VAEDecodeAudio" [ "samples", link "sampler"; "vae", Link("checkpoint", 2) ]
      node
          "save"
          "SaveAudioMP3"
          [ "audio", link "decode"; "filename_prefix", Text "rpggen-music"; "quality", Text "V0" ] ]

/// What making a clip took: its seconds and the highest GPU memory read meanwhile (MiB).
type Made = { Seconds: float; PeakMiB: int }

/// Where the library lives: `music/` of the main checkout, also from a worktree, so what `music draw` makes outlives the
/// session and is what the app plays.
let libraryFolder (repoRoot: string) = Path.Combine(RepoRoot.checkout repoRoot, "music")

/// What is kept of a clip (#320), beside its sound in `<mood>-<take>.json`: what it was made from and how it was received.
/// It is the reader's own data.
type ClipRecord =
    {
        Mood: MusicMood
        Words: string
        Seed: uint64
        /// Times it played to its end.
        Ended: int
        /// Times the reader asked for another tune while it played.
        Refreshed: int
    }

type Vote =
    | Ended
    | Refreshed

/// The share of a clip's votes that are for it, starting from a half: what the choice of the next clip weighs. Playing to
/// the end is a quarter of a vote, and at most two in all, so that a refresh is still felt after many plays (some to an
/// empty room). It is never 0, so votes alone never silence a clip.
let liking (record: ClipRecord) =
    let liked = 1.0 + min 2.0 (float record.Ended / 4.0)
    liked / (liked + 1.0 + float record.Refreshed)

/// A clip with no votes yet.
let unheard = 0.5

/// The record of a clip with no votes.
let private fresh (mood: MusicMood, take: int) =
    { Mood = mood
      Words = tags mood
      Seed = seed mood take
      Ended = 0
      Refreshed = 0 }

/// The record of the library file `file`; a clip with none has a fresh one, with its mood's own words. The error names no
/// path.
let recordOf (folder: string) (file: string) : Result<ClipRecord, string> =
    match takeOf file, Path.Combine(folder, Path.ChangeExtension(file, ".json")) with
    | None, _ -> Error "no such clip"
    | Some _, path when File.Exists path ->
        try
            File.ReadAllText path |> Json.deserialize<ClipRecord>
        with error ->
            Error error.Message
        |> Result.mapError (fun _ -> "the clip's record cannot be read")
    | Some(mood, take), _ -> Ok(fresh (mood, take))

let private keep (folder: string) (file: string) (record: ClipRecord) : Result<ClipRecord, string> =
    try
        Store.writeWhole
            (Path.Combine(folder, Path.ChangeExtension(file, ".json")))
            (Text.Encoding.UTF8.GetBytes(Json.serialize record))

        Ok record
    with _ ->
        Error "the clip's record could not be kept"

/// Keep a fresh record of a clip just made, over any its name had before: it is a new clip.
let keepNew (folder: string) (clip: Clip) : Result<unit, string> =
    keep folder (fileName clip) (fresh (clip.Mood, clip.Take)) |> Result.map ignore

/// A clip turned down for good: its sound was deleted and its record kept, so that it is never made again.
let turnedDown (folder: string) (file: string) =
    not (File.Exists(Path.Combine(folder, file)))
    && File.Exists(Path.Combine(folder, Path.ChangeExtension(file, ".json")))

/// The next new clip of a mood: the number after its highest, turned-down clips counted, so its seed is new.
let nextClip (folder: string) (mood: MusicMood) : Clip =
    Directory.GetFiles folder
    |> List.ofArray
    |> List.choose (fun path -> takeOf (Path.ChangeExtension(FileInfo(path).Name, ".mp3")))
    |> List.filter (fun (its, _) -> its = mood)
    |> List.map snd
    |> List.fold max 0
    |> fun highest -> clip mood (highest + 1)

let private voting = obj ()

/// Count a vote for a library file, one vote at a time. A record that does not read is left as it is.
let vote (folder: string) (file: string) (vote: Vote) : Result<ClipRecord, string> =
    lock voting (fun () ->
        recordOf folder file
        |> Result.map (fun record ->
            match vote with
            | Ended -> { record with Ended = record.Ended + 1 }
            | Refreshed ->
                { record with
                    Refreshed = record.Refreshed + 1 })
        |> Result.bind (keep folder file))

/// One reading of the card's memory (MiB), if it is at or under `limit`. No reading is an Error too: a clip never runs
/// unwatched.
let private withinLimit (gpuUsed: CancellationToken -> Task<Result<int, string>>) (limit: int) (ct: CancellationToken) =
    task {
        let! reading = gpuUsed ct

        return
            match reading with
            | Ok used when used > limit -> Error $"dropped at {used} MiB, over {limit}"
            | Ok used -> Ok used
            | Error error -> Error $"dropped: no GPU memory reading ({error})"
    }

/// The highest reading until `running` has finished, two a second and a last one after it. The first bad reading calls
/// `stop` and is the answer.
let rec private peakWhile
    (read: unit -> Task<Result<int, string>>)
    (stop: unit -> unit)
    (running: Task)
    (peak: int)
    : Task<Result<int, string>> =
    task {
        let! _ = Task.WhenAny(running, Task.Delay 500)
        let finished = running.IsCompleted

        match! read () with
        | Error error ->
            stop ()
            return Error error
        | Ok used when finished -> return Ok(max peak used)
        | Ok used -> return! peakWhile read stop running (max peak used)
    }

/// Make one clip and save it as `file`, watching the GPU's memory. A reading over `limit` MiB, or none, drops the clip at once
/// (ComfyUI is told to interrupt it), saves nothing and is an Error, also when the clip had just finished.
let make
    (client: Client)
    (gpuUsed: CancellationToken -> Task<Result<int, string>>)
    (limit: int)
    (file: string)
    (graph: Graph)
    (ct: CancellationToken)
    =
    task {
        let read () = withinLimit gpuUsed limit ct

        // Read before queueing: a cancel while the prompt is being queued would not reach ComfyUI.
        match! read () with
        | Error error -> return Error error
        | Ok before ->
            use within = CancellationTokenSource.CreateLinkedTokenSource ct
            let running = Comfy.run client graph within.Token
            let! watched = peakWhile read within.Cancel running before
            let! made = running

            return
                watched
                |> Result.bind (fun peak ->
                    made
                    |> Result.map (fun made ->
                        Store.writeWhole file made.Bytes

                        { Seconds = made.Seconds
                          PeakMiB = peak }))
    }
