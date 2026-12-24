// #47, the last blind test (docs/design/music.md section 7): ten pairs of clips from the same words and seed, one with our
// ComfyUI template and one with settings like ACE-Step's own. Nothing goes to music/. Everything below was frozen before a
// clip was made. Build RPGGen.slnx first.
//   dotnet fsi spikes/sampler-47/pairs.fsx check       the frozen jobs and both workflows; touches nothing
//   dotnet fsi spikes/sampler-47/pairs.fsx try <url>   both workflows, 5 seconds of sound, on a ComfyUI that runs on the CPU
//   dotnet fsi spikes/sampler-47/pairs.fsx make        the 20 clips (GPU: Gemma unloaded, ComfyUI on 8188)
//   dotnet fsi spikes/sampler-47/pairs.fsx pack        the page's files from them (CPU)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.Diagnostics
open System.Globalization
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core.MusicMoods
open RPGGen.Engine

/// PAIRS_FOLDER is for a dry run.
let folder =
    Environment.GetEnvironmentVariable "PAIRS_FOLDER"
    |> Option.ofObj
    |> Option.defaultValue "I:/Repos/RPGGen/.run/47-sampler"
let wait (work: Task<'result>) = work.GetAwaiter().GetResult()

// ---------- Frozen ----------

type Arm =
    | Ours
    | Like

let words =
    let all = "instrumental, medieval fantasy, acoustic, background score, no vocals, "

    [ Calm, all + "calm, warm, peaceful, soft lute, wooden flute, gentle harp, slow, 70 bpm"
      Tension, all + "tense, quiet, uneasy, low cello drone, muted plucked strings, distant frame drum, slow, 60 bpm"
      Peril, all + "urgent, anxious, driving, staccato strings, hand drums, low brass, 120 bpm"
      Battle, all + "battle, fierce, heroic, war drums, full brass, fast strings, 140 bpm"
      Triumph, all + "triumphant, joyful, bright, horns, strings, tambourine, folk dance, 110 bpm" ]

type Pair =
    { Number: int
      Mood: MusicMood
      Seed: uint64
      First: Arm }

/// Two seeds a mood, far from the library's (47001 and up). The order is shuffled, and
/// each arm is first in five pairs.
let pairs =
    let rng = Random 4703
    let firsts = List.replicate 5 Ours @ List.replicate 5 Like |> List.randomShuffleWith rng

    words
    |> List.mapi (fun index (mood, _) -> [ mood, uint64 (980001 + 10 * index); mood, uint64 (980002 + 10 * index) ])
    |> List.concat
    |> List.randomShuffleWith rng
    |> List.zip firsts
    |> List.mapi (fun index (first, (mood, seed)) ->
        { Number = index + 1
          Mood = mood
          Seed = seed
          First = first })

/// The library's workflow with the pair's seed, saved without loss (the page's MP3 is then the only one).
let ours (seconds: int) (pair: Pair) : Comfy.Graph =
    Music.graph { Mood = pair.Mood; Take = 1; Seconds = seconds }
    |> List.map (fun node ->
        match node.Name with
        | "save" ->
            Comfy.node "save" "SaveAudio" [ "audio", Comfy.link "decode"; "filename_prefix", Comfy.Text "rpggen-music" ]
        | "sampler" ->
            { node with
                Inputs = node.Inputs |> List.map (function "seed", _ -> "seed", Comfy.Seed pair.Seed | input -> input) }
        | _ -> node)

/// Like ACE-Step's own: 60 steps, shift 3, no tonemap, and APG at 15 over the middle half (1 outside it: no guidance).
/// 0.242 and 0.742 lie half a step before steps 15 and 45: ComfyUI counts a step that lies on a bound as inside.
let like (steps: int) (seconds: int) (pair: Pair) : Comfy.Graph =
    ours seconds pair
    |> List.collect (fun node ->
        match node.Name with
        | "sampling" ->
            [ Comfy.node "sampling" node.Class [ "model", Comfy.link "checkpoint"; "shift", Comfy.Number 3.0 ]
              Comfy.node
                  "apg"
                  "APG"
                  [ "model", Comfy.link "sampling"
                    "eta", Comfy.Number 0.0
                    "norm_threshold", Comfy.Number 7.0
                    "momentum", Comfy.Number -0.75 ]
              Comfy.node
                  "guided"
                  "CFGOverride"
                  [ "model", Comfy.link "apg"
                    "cfg", Comfy.Number 15.0
                    "start_percent", Comfy.Number 0.242
                    "end_percent", Comfy.Number 0.742 ] ]
        | "tonemap"
        | "guided" -> []
        | "sampler" ->
            [ { node with
                  Inputs =
                      node.Inputs
                      |> List.map (function
                          | "steps", _ -> "steps", Comfy.Whole(int64 steps)
                          | "cfg", _ -> "cfg", Comfy.Number 1.0
                          | input -> input) } ]
        | _ -> [ node ])

/// What Ryan hears of each minute, as in the last test but 12 seconds: from 10 to 22.
let heard = "atrim=10:22,asetpts=PTS-STARTPTS,afade=t=in:d=0.3,afade=t=out:st=11:d=1"

// ---------- Making ----------

type Job = { File: string; Graph: Comfy.Graph }

let made (pair: Pair) (arm: Arm) = Path.Combine(folder, "made", $"{key pair.Mood}-{pair.Seed}-{string arm}.flac")

/// Pair by pair, the new settings first: their first clip shows whether ComfyUI takes the workflow.
let jobs =
    pairs
    |> List.collect (fun pair ->
        [ { File = made pair Like; Graph = like 60 60 pair }
          { File = made pair Ours; Graph = ours 60 pair } ])

/// Make the clips that are missing. The first may fail once; any other failure ends the run.
let make (client: Comfy.Client) (gpuUsed: CancellationToken -> Task<Result<int, string>>) (jobs: Job list) =
    task {
        let ct = CancellationToken.None
        let clock = Stopwatch.StartNew()

        let one (job: Job) =
            task {
                let! clip = Music.make client gpuUsed Gpu.targetMiB job.File job.Graph ct

                match clip with
                | Ok clip -> printfn "%s: %.1f s, peak %d MiB" (Path.GetFileName job.File) clip.Seconds clip.PeakMiB
                | Error error -> printfn "%s FAILED: %s" (Path.GetFileName job.File) error

                return clip
            }

        match jobs |> List.filter (fun job -> not (File.Exists job.File)) with
        | [] ->
            printfn "every clip is made already"
            return 0
        | first :: rest ->
            match! gpuUsed ct with
            | Error error ->
                printfn "STOPPED: %s" error
                return 1
            | Ok before when before + Music.neededMiB > Gpu.targetMiB ->
                printfn "STOPPED: %d MiB in use; a clip needs %d more, over %d" before Music.neededMiB Gpu.targetMiB
                return 1
            | Ok before ->
                printfn "%s: %d clips to make, %d MiB in use" (DateTime.Now.ToString "HH:mm:ss") (rest.Length + 1) before
                Directory.CreateDirectory(Path.Combine(folder, "made")) |> ignore

                let! start =
                    task {
                        match! one first with
                        | Ok clip -> return Ok clip
                        | Error _ ->
                            printfn "once more"
                            return! one first
                    }

                let! others =
                    if Result.isError start then
                        Task.FromResult []
                    else
                        rest
                        |> TaskSeq.ofList
                        |> TaskSeq.mapAsync one
                        |> TaskSeq.takeWhileInclusive Result.isOk
                        |> TaskSeq.toListAsync

                let clips = start :: others
                let good = clips |> List.choose Result.toOption
                let peak = good |> List.map _.PeakMiB |> List.fold max before
                printfn "%d of %d clips in %.0f s, highest reading %d MiB" good.Length (rest.Length + 1) clock.Elapsed.TotalSeconds peak

                match! Illustrate.freeAndSettle client gpuUsed (Ok before) with
                | Ok after -> printfn "ComfyUI's models are out: %A MiB in use" after
                | Error error -> printfn "ComfyUI kept its memory: %s" error

                let all = good.Length = rest.Length + 1
                printfn "%s: %s" (DateTime.Now.ToString "HH:mm:ss") (if all then "DONE" else "STOPPED: not all clips are made")
                return if all then 0 else 1
    }

let clientOf (address: string) = Comfy.client (new HttpClient()) { Comfy.defaults with Address = Uri address }

// ---------- Packing ----------

let ffmpeg (arguments: string list) =
    let start =
        ProcessStartInfo(@"I:\Program Files\Shutter Encoder\Library\ffmpeg.exe", "-nostdin" :: "-v" :: "error" :: "-y" :: arguments)

    Gpu.outputWithin (TimeSpan.FromMinutes 1.0) start CancellationToken.None

/// The integrated loudness (LUFS) of a clip after `filter`: the last reading in ffmpeg's ebur128 log.
let loudness (filter: string) (file: string) =
    let key = "lavfi.r128.I="

    ffmpeg [ "-i"; file; "-af"; $"{filter},ebur128=metadata=1,ametadata=print:file=-"; "-f"; "null"; "-" ]
    |> Task.map (
        Result.bind (fun log ->
            log.Split '\n'
            |> Array.tryFindBack _.StartsWith(key)
            |> Option.map (fun line -> Double.Parse(line.Substring(key.Length).Trim(), CultureInfo.InvariantCulture))
            |> Result.requireSome "ffmpeg read no loudness")
    )

/// The page's 20 files, all at the quietest one's loudness less 1 dB, one V0 MP3 each and no tags; clips.json for the page;
/// key.json, which stays here.
let pack () =
    taskResult {
        let site = Path.Combine(folder, "site", "clips")
        Directory.CreateDirectory site |> ignore

        let sides =
            [ for pair in pairs do
                  let second = if pair.First = Ours then Like else Ours

                  for letter, arm in [ "a", pair.First; "b", second ] do
                      {| Pair = pair; Letter = letter; Arm = arm; File = $"pair-%02d{pair.Number}-{letter}.mp3" |} ]

        let! levels = sides |> List.traverseTaskResultM (fun side -> loudness heard (made side.Pair side.Arm))
        let target = List.min levels - 1.0

        for side, level in List.zip sides levels do
            let gain = (target - level).ToString("F2", CultureInfo.InvariantCulture)
            let file = Path.Combine(site, side.File)

            let! _ =
                ffmpeg
                    [ "-i"; made side.Pair side.Arm; "-af"; $"{heard},volume={gain}dB"; "-ar"; "44100"; "-c:a"; "libmp3lame"
                      "-q:a"; "0"; "-map_metadata"; "-1"; "-id3v2_version"; "0"; file ]

            let! now = loudness "anull" file
            do! abs (now - target) <= 0.3 |> Result.requireTrue $"{side.File} is at {now} LUFS, not {target}"

        let page = pairs |> List.map (fun pair -> {| id = $"pair-%02d{pair.Number}"; mood = string pair.Mood |})

        let answers =
            sides |> List.map (fun side -> {| file = side.File; arm = string side.Arm; mood = string side.Pair.Mood; seed = side.Pair.Seed |})

        File.WriteAllText(Path.Combine(folder, "clips.json"), Json.serialize page)
        File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize answers)
        return sides.Length
    }

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ "check" ] ->
    for mood, text in words do
        if Music.tags mood <> text then
            failwith $"the library's words for {mood} have changed"

    printfn "%d jobs, %d seeds, ours first in %d pairs" jobs.Length (pairs |> List.distinctBy _.Seed).Length (pairs |> List.filter _.First.IsOurs).Length

    for pair in pairs do
        printfn "%A" pair

    printfn "%s\n%s" (Comfy.toApi (ours 60 pairs.Head)) (Comfy.toApi (like 60 60 pairs.Head))
| [ "try"; address ] when not (address.Contains ":8188") ->
    // 5 seconds, and a seed that is not in the test: does ComfyUI take both workflows? Nobody listens to these.
    let trial = Path.Combine(folder, "try")
    Directory.CreateDirectory trial |> ignore
    let pair = { pairs.Head with Seed = 1UL }

    [ { File = Path.Combine(trial, $"like-{Environment.TickCount64}.flac"); Graph = like 60 5 pair }
      { File = Path.Combine(trial, $"ours-{Environment.TickCount64}.flac"); Graph = ours 5 pair } ]
    |> make (clientOf address) (fun _ -> Task.FromResult(Ok 0))
    |> wait
    |> exit
| [ "make" ] -> make (clientOf "http://127.0.0.1:8188") Gpu.used jobs |> wait |> exit
| [ "pack" ] ->
    match wait (pack ()) with
    | Ok count -> printfn "%d files in %s/site/clips" count folder
    | Error error ->
        printfn "ERROR: %s" error
        exit 1
| _ ->
    printfn "check, try <url>, make or pack"
    exit 2
