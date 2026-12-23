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


/// The library's clips, each from its mood's own words.
let clips (moods: MusicMoods.MusicMood list) (takes: int) (seconds: int) : Music.Clip list =
    [ for take in 1..takes do
          for mood in moods do
              { Music.clip mood take with
                  Seconds = seconds } ]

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

/// Make the clips the folder does not hold yet and nobody turned down, one at a time, then free ComfyUI's memory. With none to make it
/// touches nothing, so models the app has loaded stay. It does not start when the
/// card has too little room, and stops at a clip that fails or goes over the target.
let draw (folder: string) (clips: Music.Clip list) =
    task {
        let ct = CancellationToken.None

        let missing =
            clips
            |> List.filter (fun clip ->
                let file = Music.fileName clip
                not (File.Exists(Path.Combine(folder, file)) || Music.turnedDown folder file))

        match! (if missing.IsEmpty then Task.FromResult(Ok 0) else Gpu.used ct) with
        | Ok _ when missing.IsEmpty ->
            printfn "every clip is already in %s" folder
            return 0
        | Error error ->
            eprintfn "ERROR: %s" error
            return 1
        | Ok before when before + Music.neededMiB > Music.targetMiB ->
            eprintfn
                "ERROR: %d MiB in use: a clip may need %d more, over the target of %d"
                before
                Music.neededMiB
                Music.targetMiB

            return 1
        | Ok before ->
            printfn "%d clips to make in %s; GPU %d MiB in use" missing.Length folder before
            use http = new HttpClient()
            let client = Comfy.client http Comfy.defaults

            let! outcomes =
                missing
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun clip ->
                    task {
                        let file = Music.fileName clip

                        let! outcome =
                            Music.make
                                client
                                Gpu.used
                                Music.targetMiB
                                (Path.Combine(folder, file))
                                (Music.graph clip)
                                ct

                        match outcome with
                        | Ok made ->
                            printfn "%s: %.1f s, peak %d MiB" file made.Seconds made.PeakMiB
                            Music.keepNew folder clip |> Result.defaultWith (eprintfn "%s: %s" file)
                        | Error error -> eprintfn "%s failed: %s" file error

                        return outcome
                    })
                |> TaskSeq.takeWhileInclusive Result.isOk
                |> TaskSeq.toListAsync

            let! after = Illustrate.freeAndSettle client Gpu.used before

            match after with
            | Ok after -> printfn "GPU %d MiB in use after" after
            | Error error -> eprintfn "ComfyUI did not free its memory: %s" error

            return if List.forall Result.isOk outcomes && Result.isOk after then 0 else 1
    }

/// Write the workflow for one mood's first take, as ComfyUI's API JSON.
let graph (file: string) =
    File.WriteAllText(file, Comfy.toApi (Music.graph (Music.clip MusicMoods.Calm 1)) + "\n")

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
