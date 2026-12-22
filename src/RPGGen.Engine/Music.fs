/// The music library (#47, docs/design/music.md): a few clips for each mood, made once with ACE-Step v1 through ComfyUI
/// and shared by every story, so play costs no GPU. The page loops and crossfades them.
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

/// One clip of the library. Its seed is fixed by mood and take, so a clip can be made again.
type Clip =
    { Mood: MusicMood
      Take: int
      Seconds: int }

let seed (clip: Clip) = uint64 (47000 + 100 * List.findIndex ((=) clip.Mood) all + clip.Take)

/// Takes Ryan heard and turned down (22 December). Their seeds are fixed, so drawing them again would bring them back.
let rejected: (MusicMood * int) list =
    [ Mystery, 2; Tension, 4; Peril, 2; Battle, 2; Battle, 4; Sorrow, 4; Triumph, 1 ]

let fileName (clip: Clip) = $"{key clip.Mood}-{clip.Take}.mp3"

/// The mood of a library file by its name ("calm-2.mp3"); None for any other file.
let moodOf (file: string) : MusicMood option =
    let named = Regex.Match(file, @"^([a-z]+)-\d+\.mp3$")

    if named.Success then all |> List.tryFind (fun mood -> key mood = named.Groups[1].Value) else None

/// ComfyUI's own instrumental template for ACE-Step v1 (audio_ace_step_1_t2a_instrumentals), with our words and seed.
let graphWithSteps (steps: int) (clip: Clip) : Graph =
    [ node "checkpoint" "CheckpointLoaderSimple" [ "ckpt_name", Text "ace_step_v1_3.5b.safetensors" ]
      node "sampling" "ModelSamplingSD3" [ "model", link "checkpoint"; "shift", Number 5.0 ]
      node "tonemap" "LatentOperationTonemapReinhard" [ "multiplier", Number 1.0 ]
      node "guided" "LatentApplyOperationCFG" [ "model", link "sampling"; "operation", link "tonemap" ]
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
            "seed", Seed(seed clip)
            "steps", Whole(int64 steps)
            "cfg", Number 5.0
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

/// The library's clip: the template's 50 steps.
let graph = graphWithSteps 50

/// What making a clip took: its seconds and the highest GPU memory read meanwhile (MiB).
type Made = { Seconds: float; PeakMiB: int }

/// Where the library lives: `music/` of the main checkout, also from a worktree, so what `music draw` makes outlives the
/// session and is what the app plays.
let libraryFolder (repoRoot: string) = Path.Combine(RepoRoot.checkout repoRoot, "music")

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
