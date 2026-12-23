/// The blind sound test (#47, docs/design/music.md section 6): the same pieces decoded and saved in different ways, to
/// find what makes them sound harsh. `music listen` makes them and packs them for the listening page.
module RPGGen.Eval.MusicListenCommand

open System
open System.Diagnostics
open System.Globalization
open System.IO
open System.Threading
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// Memory a clip may need on top of what is in use (MiB): v1's 8,000 and full precision's larger decode (an estimate).
let private neededMiB = 11500

/// The page that carries the clips takes no more than this.
let private mostBytes = 60_000_000L

/// How ComfyUI's decoder computes. Half (bf16) is what it picks by itself on this card.
type Precision =
    | Half
    | Full

/// One way a piece is heard.
type Arm =
    /// Half precision, one V0 MP3: the library today.
    | Today
    /// The same again: how far apart two marks for one sound are.
    | TodayAgain
    /// Today's MP3 encoded once more at 192 kbit/s, as in the test of 22 December.
    | Twice
    /// Full precision, never an MP3.
    | Lossless
    /// Lossless, with the left channel on both sides: v1's decoder makes the two channels apart, and they cancel when
    /// one speaker plays both.
    | OneChannel

let private arms = [ Today; TodayAgain; Twice; Lossless; OneChannel ]

let private precisionOf (arm: Arm) =
    match arm with
    | Today
    | TodayAgain
    | Twice -> Half
    | Lossless
    | OneChannel -> Full

/// One clip of the test. Its id ("calm-a") does not tell its arm.
type Entry =
    { Id: string
      Clip: Music.Clip
      Arm: Arm }

/// Pieces Ryan has heard, each rated OK or better in at least one form.
let private pieces: Music.Clip list =
    [ MusicMoods.Calm, 5; MusicMoods.Mystery, 5; MusicMoods.Peril, 1; MusicMoods.Battle, 5 ]
    |> List.map (fun (mood, take) ->
        { Mood = mood
          Take = take
          Seconds = 60 })

/// Every clip, by piece and letter. The letters are shuffled in each piece, the same way every time.
let entries: Entry list =
    let shuffle = Random 4702

    pieces
    |> List.collect (fun clip ->
        arms
        |> List.randomShuffleWith shuffle
        |> List.mapi (fun index arm ->
            { Id = $"{MusicMoods.key clip.Mood}-{char (int 'a' + index)}"
              Clip = clip
              Arm = arm }))

/// The library's workflow, decoded at one precision and saved without loss.
let graph (precision: Precision) (clip: Music.Clip) : Comfy.Graph =
    let dtype =
        match precision with
        | Half -> "bf16"
        | Full -> "fp32"

    Music.graph clip
    |> List.collect (fun node ->
        match node.Name with
        | "decode" ->
            [ Comfy.node
                  "precision"
                  "VAEComputeDtype"
                  [ "vae", Comfy.Link("checkpoint", 2); "dtype", Comfy.Text dtype ]
              Comfy.node "decode" node.Class [ "samples", Comfy.link "sampler"; "vae", Comfy.link "precision" ] ]
        | "save" ->
            [ Comfy.node
                  "save"
                  "SaveAudio"
                  [ "audio", Comfy.link "decode"; "filename_prefix", Comfy.Text "rpggen-music" ] ]
        | _ -> [ node ])

let private madeFile (precision: Precision) (clip: Music.Clip) =
    $"{MusicMoods.key clip.Mood}-{clip.Take}-{(string precision).ToLowerInvariant()}.flac"

/// The gain (dB) that brings each clip to the quietest one, from their loudness in LUFS. One dB lower still, so that no
/// peak is cut.
let gains (loudness: float list) =
    let target = List.min loudness - 1.0
    loudness |> List.map (fun level -> target - level)

/// The ffmpeg that Ryan's Shutter Encoder brought.
let private ffmpeg (arguments: string list) =
    let start =
        ProcessStartInfo(
            @"I:\Program Files\Shutter Encoder\Library\ffmpeg.exe",
            "-nostdin" :: "-v" :: "error" :: "-y" :: arguments
        )

    Gpu.outputWithin (TimeSpan.FromMinutes 1.0) start CancellationToken.None

/// The integrated loudness in ffmpeg's ebur128 log: its last reading.
let loudnessIn (log: string) : Result<float, string> =
    let key = "lavfi.r128.I="

    log.Split '\n'
    |> Array.tryFindBack _.StartsWith(key)
    |> Option.map (fun line -> Double.Parse(line.Substring(key.Length).Trim(), CultureInfo.InvariantCulture))
    |> Result.requireSome "ffmpeg read no loudness"

/// The loudness of a clip after `filter`.
let private measure (filter: string) (file: string) =
    ffmpeg [ "-i"; file; "-af"; $"{filter},ebur128=metadata=1,ametadata=print:file=-"; "-f"; "null"; "-" ]
    |> Task.map (Result.bind loudnessIn)

/// The 20 seconds that are heard, with the one-channel arm's change.
let private heard (arm: Arm) =
    let part = "atrim=10:30,asetpts=PTS-STARTPTS,afade=t=in:d=0.3,afade=t=out:st=19:d=1"
    if arm.IsOneChannel then $"pan=stereo|c0=c0|c1=c0,{part}" else part

/// The MP3s an arm goes through, by their quality, in order.
let private mp3s (arm: Arm) =
    match arm with
    | Today
    | TodayAgain -> [ [ "-q:a"; "0" ] ]
    | Twice -> [ [ "-q:a"; "0" ]; [ "-b:a"; "192k" ] ]
    | Lossless
    | OneChannel -> []

/// `file` after each of the MP3 `passes`, written beside each other as `name`-<passes left>.mp3.
let rec private encoded (name: string) (passes: string list list) (file: string) =
    taskResult {
        match passes with
        | [] -> return file
        | quality :: rest ->
            let next = $"{name}-{rest.Length}.mp3"
            let! _ = ffmpeg ([ "-i"; file; "-c:a"; "libmp3lame" ] @ quality @ [ next ])
            return! encoded name rest next
    }

/// The sound of an entry before it is cut and levelled: ComfyUI's lossless file, or its MP3.
let private sourceOf (folder: string) (entry: Entry) =
    Path.Combine(folder, "made", madeFile (precisionOf entry.Arm) entry.Clip)
    |> encoded (Path.Combine(folder, "work", entry.Id)) (mp3s entry.Arm)

/// The page's clips (all lossless files, at one loudness, without ComfyUI's tags), its list (clips.json) and what made
/// each clip (key.json, which stays here).
let private pack (folder: string) =
    task {
        for part in [ "clips"; "work" ] do
            Directory.CreateDirectory(Path.Combine(folder, part)) |> ignore

        let files = entries |> List.map (fun entry -> Path.Combine(folder, "clips", entry.Id + ".flac"))

        let! packed =
            taskResult {
                let! sources = entries |> List.traverseTaskResultM (sourceOf folder)

                let! loudness =
                    List.zip entries sources
                    |> List.traverseTaskResultM (fun (entry, source) -> measure (heard entry.Arm) source)

                for (entry, source), (file, gain) in
                    List.zip (List.zip entries sources) (List.zip files (gains loudness)) do
                    File.Delete file
                    let volume = gain.ToString("F2", CultureInfo.InvariantCulture)
                    let filter = $"{heard entry.Arm},volume={volume}dB"

                    let! _ =
                        ffmpeg
                            [ "-i"
                              source
                              "-af"
                              filter
                              "-sample_fmt"
                              "s16"
                              "-map_metadata"
                              "-1"
                              "-bitexact"
                              file ]

                    // The new clip's own loudness: also the proof that ffmpeg wrote it.
                    let! now = measure "anull" file
                    let wanted = List.min loudness - 1.0
                    do! abs (now - wanted) <= 0.5 |> Result.requireTrue $"{file} is at {now} LUFS, not {wanted}"
            }

        match packed with
        | Error error ->
            eprintfn "ERROR: %s" error
            return 1
        | Ok() ->
            let list =
                entries
                |> List.map (fun entry ->
                    {| id = entry.Id
                       mood = string entry.Clip.Mood
                       name = $"{entry.Clip.Mood} {Char.ToUpper entry.Id[entry.Id.Length - 1]}"
                       file = $"clips/{entry.Id}.flac"
                       volume = 1 |})

            let key =
                entries
                |> List.map (fun entry ->
                    {| id = entry.Id
                       arm = string entry.Arm
                       take = entry.Clip.Take
                       seed = Music.seed entry.Clip |})

            File.WriteAllText(Path.Combine(folder, "clips.json"), Json.serialize list)
            File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize key)
            let bytes = files |> List.sumBy (fun file -> FileInfo(file).Length)
            printfn "%d clips, %.1f MB, in %s" files.Length (float bytes / 1e6) folder

            if bytes > mostBytes then
                eprintfn "ERROR: over %d MB" (mostBytes / 1_000_000L)
                return 1
            else
                return 0
    }

/// Make the missing pieces at both precisions (ComfyUI keeps the music between the two, so only the decoding differs),
/// then pack every clip.
let listen (folder: string) =
    task {
        let jobs: MusicCommand.Job list =
            List.allPairs pieces [ Half; Full ]
            |> List.map (fun (clip, precision) ->
                { File = madeFile precision clip
                  Graph = graph precision clip })

        match! MusicCommand.drawJobs neededMiB (Path.Combine(folder, "made")) jobs with
        | 0 -> return! pack folder
        | failed -> return failed
    }
