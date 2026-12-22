/// The blind listening test (#47, docs/design/music.md section 5): v1 at more steps, ACE-Step 1.5 XL, and one kept clip
/// of each mood as a yardstick. `music compare` makes the clips and packs them for the listening page.
module RPGGen.Eval.MusicCompareCommand

open System
open System.Diagnostics
open System.Globalization
open System.IO
open System.Threading
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// Memory XL may need on top of what is in use (MiB; measured: 18,400).
let private neededMiB = 19500

/// The page that carries the clips takes no more than this.
let private mostBytes = 60_000_000L

/// Where a clip comes from.
type Source =
    | V1 of Comfy.Graph
    | Xl of Comfy.Graph
    /// A clip of the library that Ryan kept, by its file name.
    | Yardstick of string

/// One clip of the test. Its id ("calm-a") does not tell its source; the rest is for the key.
type Entry =
    { Id: string
      Mood: MusicMoods.MusicMood
      Source: Source
      Steps: int
      Seed: uint64
      Words: string }

let private seconds = 60

let private clip mood take : Music.Clip =
    { Mood = mood
      Take = take
      Seconds = seconds }

/// v1 is a take nobody has heard (5): the kept ones were picked by ear at 50 steps, which would favour 50.
let private v1 mood =
    if List.contains mood [ MusicMoods.Calm; MusicMoods.Battle; MusicMoods.Mystery ] then
        [ for steps in [ 50; 100; 150 ] ->
              V1(Music.graphWithSteps steps (clip mood 5)), steps, clip mood 5, Music.tags mood ]
    else
        []

let private xl mood =
    MusicXl.scores mood
    |> List.mapi (fun index score ->
        let clip = clip mood (index + 1)
        Xl(MusicXl.graph score (Music.seed clip) seconds), 50, clip, $"{score.Words} {score.Bpm} bpm, {score.Key}")

/// The first take Ryan kept.
let private yardstick mood =
    let kept =
        Seq.initInfinite ((+) 1)
        |> Seq.find (fun take -> not (List.contains (mood, take) Music.rejected))
        |> clip mood

    [ Yardstick(Music.fileName kept), 50, kept, Music.tags mood ]

/// Every clip, by mood and letter. The letters are shuffled in each mood, the same way every time, so a second run
/// makes only what is missing.
let entries: Entry list =
    let shuffle = Random 47

    MusicMoods.all
    |> List.collect (fun mood ->
        v1 mood @ xl mood @ yardstick mood
        |> List.randomShuffleWith shuffle
        |> List.mapi (fun index (source, steps, clip, words) ->
            { Id = $"{MusicMoods.key mood}-{char (int 'a' + index)}"
              Mood = mood
              Source = source
              Steps = steps
              Seed = Music.seed clip
              Words = words }))

let private fileOf (entry: Entry) = entry.Id + ".mp3"

/// The gain (dB) that brings each clip to the quietest one, from their loudness in LUFS. One dB lower still, because some
/// clips peak a little over full scale.
let gains (loudness: float list) =
    let target = List.min loudness - 1.0
    loudness |> List.map (fun level -> target - level)

/// The ffmpeg that Ryan's Shutter Encoder brought (ComfyUI's MP3 node has no 192 kbit/s).
let private ffmpeg (arguments: string list) =
    let start =
        ProcessStartInfo(
            @"I:\Program Files\Shutter Encoder\Library\ffmpeg.exe",
            "-nostdin" :: "-v" :: "error" :: arguments
        )

    Gpu.outputWithin (TimeSpan.FromMinutes 1.0) start CancellationToken.None

/// The integrated loudness in ffmpeg's ebur128 log: its last reading.
let loudnessIn (log: string) : Result<float, string> =
    let key = "lavfi.r128.I="

    log.Split '\n'
    |> Array.tryFindBack _.StartsWith(key)
    |> Option.map (fun line -> Double.Parse(line.Substring(key.Length).Trim(), CultureInfo.InvariantCulture))
    |> Result.requireSome "ffmpeg read no loudness"

/// The part of a clip Ryan hears: the first 50 seconds, faded out over the last three. XL ends its pieces 3 to 8 seconds
/// early and leaves silence, which would tell the arm; so would the lengths (v1's 59.9 seconds, XL's 60).
let private heard = "atrim=0:50,afade=t=out:st=47:d=3"

/// The loudness of a clip after `filter`.
let private measure (filter: string) (file: string) =
    ffmpeg [ "-i"; file; "-af"; $"{filter},ebur128=metadata=1,ametadata=print:file=-"; "-f"; "null"; "-" ]
    |> Task.map (Result.bind loudnessIn)

/// Write `file` as every clip of the test is written: the gain, 44.1 kHz, 192 kbit/s, no tags.
let private encode (source: string) (file: string) (gain: float) =
    let volume = gain.ToString("F2", CultureInfo.InvariantCulture)

    ffmpeg
        [ "-y"
          "-i"
          source
          "-af"
          $"{heard},volume={volume}dB"
          "-ar"
          "44100"
          "-c:a"
          "libmp3lame"
          "-b:a"
          "192k"
          "-map_metadata"
          "-1"
          "-id3v2_version"
          "0"
          file ]

/// The page's clips, all levelled and encoded in the same way, its list (clips.json) and what made each clip (key.json,
/// which stays here).
let private pack (folder: string) =
    task {
        let clips = Path.Combine(folder, "clips")
        Directory.CreateDirectory clips |> ignore
        let files = entries |> List.map (fun entry -> Path.Combine(clips, fileOf entry))

        let sources =
            entries
            |> List.map (fun entry ->
                match entry.Source with
                | Yardstick kept -> Path.Combine(Music.libraryFolder Context.repoRoot, kept)
                | V1 _
                | Xl _ -> Path.Combine(folder, "made", fileOf entry))

        let! encoded =
            taskResult {
                let! loudness = sources |> List.traverseTaskResultM (measure heard)

                for source, file, gain in List.zip3 sources files (gains loudness) do
                    File.Delete file
                    let! _ = encode source file gain
                    // The new clip's own loudness: also the proof that ffmpeg wrote it.
                    let! now = measure "anull" file
                    let wanted = List.min loudness - 1.0

                    do! abs (now - wanted) <= 0.5 |> Result.requireTrue $"{file} is at {now} LUFS, not {wanted}"
            }

        match encoded with
        | Error error ->
            eprintfn "ERROR: %s" error
            return 1
        | Ok() ->
            let list =
                entries
                |> List.map (fun entry ->
                    {| id = entry.Id
                       mood = string entry.Mood
                       name = $"{entry.Mood} {Char.ToUpper entry.Id[entry.Id.Length - 1]}"
                       file = $"clips/{fileOf entry}"
                       volume = 1 |})

            // "calm-a<tab>8.2" for each clip made, in every run so far.
            let took =
                File.ReadAllLines(Path.Combine(folder, "seconds.txt"))
                |> Array.map (fun line -> line.Split '\t')
                |> Array.map (fun words -> words[0], Double.Parse(words[1], CultureInfo.InvariantCulture))
                |> Map.ofArray

            let key =
                entries
                |> List.map (fun entry ->
                    {| id = entry.Id
                       arm =
                        match entry.Source with
                        | V1 _ -> "v1"
                        | Xl _ -> "xl"
                        | Yardstick kept -> $"yardstick {kept}"
                       steps = entry.Steps
                       seed = entry.Seed
                       words = entry.Words
                       secondsToMake = Map.tryFind entry.Id took |})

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

/// Make the missing clips, then pack them all. ComfyUI is freed between the models, so XL never loads beside v1; if XL
/// has no room, the v1 clips stay and a later run makes the rest.
let compare (folder: string) =
    task {
        let made (job: MusicCommand.Job) (made: Music.Made) =
            let id = Path.GetFileNameWithoutExtension job.File
            let took = made.Seconds.ToString("F1", CultureInfo.InvariantCulture)
            File.AppendAllText(Path.Combine(folder, "seconds.txt"), $"{id}\t{took}\n")

        let draw needed (graphOf: Source -> Comfy.Graph option) =
            entries
            |> List.choose (fun entry ->
                graphOf entry.Source
                |> Option.map (fun graph ->
                    { MusicCommand.File = fileOf entry
                      MusicCommand.Graph = graph }))
            |> MusicCommand.drawJobs needed made (Path.Combine(folder, "made"))

        Directory.CreateDirectory folder |> ignore
        File.AppendAllText(Path.Combine(folder, "seconds.txt"), "")

        match!
            draw MusicCommand.neededMiB (function
                | V1 graph -> Some graph
                | _ -> None)
        with
        | 0 ->
            match!
                draw neededMiB (function
                    | Xl graph -> Some graph
                    | _ -> None)
            with
            | 0 -> return! pack folder
            | failed -> return failed
        | failed -> return failed
    }
