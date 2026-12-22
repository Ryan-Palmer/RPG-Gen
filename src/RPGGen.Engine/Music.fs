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

let fileName (clip: Clip) = $"{key clip.Mood}-{clip.Take}.mp3"

/// The mood of a library file by its name ("calm-2.mp3"); None for any other file.
let moodOf (file: string) : MusicMood option =
    let named = Regex.Match(file, @"^([a-z]+)-\d+\.mp3$")

    if named.Success then all |> List.tryFind (fun mood -> key mood = named.Groups[1].Value) else None

/// ComfyUI's own instrumental template for ACE-Step v1 (audio_ace_step_1_t2a_instrumentals), with our words and seed.
let graph (clip: Clip) : Graph =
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
            "steps", Whole 50L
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

/// A clip that was made: its file, the seconds it took and the highest GPU memory read meanwhile (MiB).
type Made =
    { Clip: Clip
      Seconds: float
      PeakMiB: int }

/// The highest GPU memory read (MiB) until `running` has finished, two readings a second. A reading over `limit` calls
/// `stop`.
let rec private peakWhile
    (gpuUsed: CancellationToken -> Task<Result<int, string>>)
    (limit: int)
    (stop: unit -> unit)
    (running: Task)
    (peak: int)
    (ct: CancellationToken)
    : Task<int> =
    task {
        let! reading = gpuUsed ct
        let peak = reading |> Result.map (max peak) |> Result.defaultValue peak

        if peak > limit then
            stop ()

        if running.IsCompleted then
            return peak
        else
            let! _ = Task.WhenAny(running, Task.Delay 500)
            return! peakWhile gpuUsed limit stop running peak ct
    }

/// Make one clip into `folder`, reading the GPU's memory twice a second meanwhile. A reading over `limit` MiB drops the
/// clip at once (ComfyUI is told to interrupt it), and the answer is an Error.
let make
    (client: Client)
    (gpuUsed: CancellationToken -> Task<Result<int, string>>)
    (limit: int)
    (folder: string)
    (clip: Clip)
    (ct: CancellationToken)
    =
    task {
        use within = CancellationTokenSource.CreateLinkedTokenSource ct
        let running = Comfy.run client (graph clip) within.Token

        let! peak = peakWhile gpuUsed limit within.Cancel running 0 ct
        let! made = running

        return
            made
            |> Result.mapError (fun error -> if peak > limit then $"dropped at {peak} MiB, over {limit}" else error)
            |> Result.map (fun made ->
                Store.writeWhole (Path.Combine(folder, fileName clip)) made.Bytes

                { Clip = clip
                  Seconds = made.Seconds
                  PeakMiB = peak })
    }
