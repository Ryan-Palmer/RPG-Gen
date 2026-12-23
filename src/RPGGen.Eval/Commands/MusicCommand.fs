/// The music library's commands (#47, docs/design/music.md): `music draw` makes clips through ComfyUI, `music graph`
/// writes the ACE-Step workflow as JSON, `music moods` counts the moods code picks over a saved run (no model for both).
module RPGGen.Eval.MusicCommand

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The normal-play target (PLAN): a clip that takes the card over it is dropped, and the run ends.
let private targetMiB = 30500

/// Memory a v1 clip may need on top of what is in use (measured: 8,000).
let neededMiB = 9500

/// A clip to make: its file name and its workflow.
type Job = { File: string; Graph: Comfy.Graph }

let job (clip: Music.Clip) =
    { File = Music.fileName clip
      Graph = Music.graph clip }

/// The library's clips, without the takes Ryan turned down.
let clips (moods: MusicMoods.MusicMood list) (takes: int) (seconds: int) : Music.Clip list =
    [ for take in 1..takes do
          for mood in moods do
              if not (List.contains (mood, take) Music.rejected) then
                  { Music.Mood = mood
                    Music.Take = take
                    Music.Seconds = seconds } ]

/// "calm,battle" as moods.
let moodsOf (text: string option) : Result<MusicMoods.MusicMood list, string> =
    match text with
    | None -> Ok MusicMoods.all
    | Some text ->
        text.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
        |> List.ofArray
        |> FsToolkit.ErrorHandling.List.traverseResultM (fun word ->
            MusicMoods.all
            |> List.tryFind (fun mood -> MusicMoods.key mood = word)
            |> function
                | Some mood -> Ok mood
                | None ->
                    let known = MusicMoods.all |> List.map MusicMoods.key |> String.concat ", "
                    Error $"no mood '{word}' (moods: {known})")

/// Make the clips the folder does not hold yet, one at a time, then free ComfyUI's memory. With none to make it
/// touches nothing, so models the app has loaded stay. It does not start when the
/// card has too little room, and stops at a clip that fails or goes over the target.
let drawJobs (needed: int) (folder: string) (jobs: Job list) =
    task {
        let ct = CancellationToken.None

        let missing = jobs |> List.filter (fun job -> not (File.Exists(Path.Combine(folder, job.File))))

        match! (if missing.IsEmpty then Task.FromResult(Ok 0) else Gpu.used ct) with
        | Ok _ when missing.IsEmpty ->
            printfn "every clip is already in %s" folder
            return 0
        | Error error ->
            eprintfn "ERROR: %s" error
            return 1
        | Ok before when before + needed > targetMiB ->
            eprintfn "ERROR: %d MiB in use: a clip may need %d more, over the target of %d" before needed targetMiB
            return 1
        | Ok before ->
            printfn "%d clips to make in %s; GPU %d MiB in use" missing.Length folder before
            use http = new HttpClient()
            let client = Comfy.client http Comfy.defaults

            let! outcomes =
                missing
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun job ->
                    task {
                        let! outcome =
                            Music.make client Gpu.used targetMiB (Path.Combine(folder, job.File)) job.Graph ct

                        match outcome with
                        | Ok clip ->
                            printfn "%s: %.1f s, peak %d MiB" job.File clip.Seconds clip.PeakMiB

                            // The sound test's clips are no takes of the library, so they have no record.
                            if (Music.takeOf job.File).IsSome then
                                Music.keepNew folder job.File
                                |> FsToolkit.ErrorHandling.Result.teeError (eprintfn "%s: %s" job.File)
                                |> ignore
                        | Error error -> eprintfn "%s failed: %s" job.File error

                        return outcome
                    })
                |> TaskSeq.takeWhileInclusive Result.isOk
                |> TaskSeq.toListAsync

            let! freed = Comfy.free client ct

            let! after =
                Gpu.waitUntilAtMost
                    Gpu.used
                    (before + Illustrate.freedMargin)
                    (TimeSpan.FromMilliseconds 200.0)
                    client.Settings.FreeTimeout
                    ct

            match freed, after with
            | Ok(), Ok after -> printfn "GPU %d MiB in use after" after
            | Error error, _
            | _, Error error -> eprintfn "ComfyUI did not free its memory: %s" error

            return if List.forall Result.isOk outcomes && Result.isOk after then 0 else 1
    }

let draw (folder: string) (clips: Music.Clip list) = drawJobs neededMiB folder (List.map job clips)

/// Write the workflow for one mood's first take, as ComfyUI's API JSON.
let graph (file: string) =
    File.WriteAllText(
        file,
        Comfy.toApi (
            Music.graph
                { Mood = MusicMoods.Calm
                  Take = 1
                  Seconds = 60 }
        )
        + "\n"
    )

    printfn "%s" file
    0

/// Each story's pages: an eval run's (one pages.jsonl), or those of a folder of story folders ("stories").
let private storiesIn (folder: string) : Result<Page list list, string> =
    if File.Exists(Path.Combine(folder, "pages.jsonl")) then
        RescoreCommand.savedPages folder
        |> Result.map (
            List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            >> List.map (snd >> List.map _.Page >> List.sortBy _.Number)
        )
    else
        let root = Store.StoriesRoot folder

        Store.list root
        |> List.choose (fun header ->
            match Store.load root header.Id with
            | Ok story -> Some story.Pages
            | Error error ->
                eprintfn "%s left out: %s" header.Id error
                None)
        |> Ok

/// How often each mood is picked over saved stories, and how often the music changes.
let moods (folder: string) =
    match storiesIn folder with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok stories ->
        let picked = stories |> List.map MusicMoods.ofPages
        let pages = picked |> List.sumBy _.Length

        let changes =
            picked |> List.sumBy (List.pairwise >> List.filter (fun (one, next) -> one <> next) >> List.length)

        printfn "%d stories, %d pages, %d changes" picked.Length pages changes

        for mood, count in picked |> List.concat |> List.countBy id |> List.sortByDescending snd do
            printfn "%-8s %4d  %3.0f%%" (MusicMoods.key mood) count (100.0 * float count / float pages)

        0
