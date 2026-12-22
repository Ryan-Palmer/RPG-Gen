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
let private neededMiB = 9500

/// The same for ACE-Step 1.5 XL: its four files (14,500) and room to work. An estimate until the first clip.
let private xlNeededMiB = 17500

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
                        let! made = Music.make client Gpu.used targetMiB (Path.Combine(folder, job.File)) job.Graph ct

                        match made with
                        | Ok made -> printfn "%s: %.1f s, peak %d MiB" job.File made.Seconds made.PeakMiB
                        | Error error -> eprintfn "%s failed: %s" job.File error

                        return made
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

/// One clip of the listening test (#47): what made it, for the key, and its job under a name that does not tell.
type Blind =
    { Mood: MusicMoods.MusicMood
      Made: string
      Job: Job }

/// The listening test's v1 clips and XL clips. v1 is a take nobody has heard (5), at 50 steps for every mood, so no
/// mood's clips are all XL, and also at 100 and 150 steps for three moods. Letters are shuffled in each mood, the same
/// way every time, so a second run makes only what is missing.
let comparison: Blind list * Blind list =
    let v1 mood =
        [ for steps in
              (if List.contains mood [ MusicMoods.Calm; MusicMoods.Battle; MusicMoods.Mystery ] then
                   [ 50; 100; 150 ]
               else
                   [ 50 ]) -> $"v1, {steps} steps", Music.graphWithSteps steps { Mood = mood; Take = 5; Seconds = 60 } ]

    let xl mood =
        MusicXl.scores mood
        |> List.mapi (fun index score ->
            let seed =
                Music.seed
                    { Mood = mood
                      Take = index + 1
                      Seconds = 60 }

            $"1.5 XL, {score.Bpm} bpm, {score.Key}: {score.Words}", MusicXl.graph score seed 60)

    let shuffle = Random 47

    MusicMoods.all
    |> List.collect (fun mood ->
        let arms = List.map (fun made -> true, made) (v1 mood) @ List.map (fun made -> false, made) (xl mood)
        let letters = [ 'a' .. 'z' ] |> List.take arms.Length |> List.randomShuffleWith shuffle

        List.map2
            (fun letter (isV1, (made, graph)) ->
                isV1,
                { Mood = mood
                  Made = made
                  Job =
                    { File = $"{MusicMoods.key mood}-{letter}.mp3"
                      Graph = graph } })
            letters
            arms)
    |> List.partition fst
    |> fun (v1, xl) -> List.map snd v1, List.map snd xl

/// Make the listening test's clips and its key. ComfyUI is freed between the models, so XL never loads beside v1; if XL
/// has no room, the v1 clips stay and a later run makes the rest.
let compare (folder: string) =
    task {
        let v1, xl = comparison
        Directory.CreateDirectory folder |> ignore

        File.WriteAllLines(
            Path.Combine(folder, "key.txt"),
            v1 @ xl |> List.sortBy _.Job.File |> List.map (fun blind -> $"{blind.Job.File}\t{blind.Made}")
        )

        match! drawJobs neededMiB folder (List.map _.Job v1) with
        | 0 -> return! drawJobs xlNeededMiB folder (List.map _.Job xl)
        | failed -> return failed
    }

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
