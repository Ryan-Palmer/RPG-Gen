// #447: the lines of lines.tsv said by the narrator, with the dash and with a comma for it (docs/design/npc-voices.md section 14).
//   dotnet fsi spikes/dash-447/run.fsx speak <new folder> <seconds> [fake]   one WAV a call; begins none after <seconds>
//   <the voice's python> spikes/dash-447/hear.py voice <folder>              what Whisper hears, on the CPU: heard.tsv
//   dotnet fsi spikes/dash-447/run.fsx score <folder>                        the marks
// Build RPGGen.slnx first.
#r "../../src/RPGGen.Server/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open FSharp.Control
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

/// The candidate for longer endings: every dash a comma. The one for a single last word is the app's own (Speech.sentences).
let everyDash (text: string) = Regex.Replace(text, @"\s*[—–]\s*|\s+-\s+", ", ")

let lines =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "lines.tsv"))
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun parts -> parts[0], parts[1])
    |> List.ofArray

/// Each line's two texts, side by side, so a run cut short has as many of each.
let calls =
    lines
    |> List.collect (fun (name, text) ->
        let comma =
            if name.StartsWith "one" then
                Speech.sentences text |> List.exactlyOne
            else
                everyDash text

        if comma = text then
            failwith $"{name}: nothing changes"

        [ $"{name}-dash", text; $"{name}-comma", comma ])

let speak (folder: string) (seconds: float) (speaker: Speech.Speaker) =
    if Directory.Exists folder then
        failwith $"{folder} is there already"

    Directory.CreateDirectory folder |> ignore
    let clock = Stopwatch.StartNew()

    for name, text in calls do
        if clock.Elapsed.TotalSeconds < seconds then
            let pcm =
                task {
                    match! speaker.Speak text None false CancellationToken.None with
                    | Error error -> return failwith $"{name}: {error}"
                    | Ok speech ->
                        let! chunks = TaskSeq.toListAsync speech.Pcm
                        return Array.concat chunks
                }

            let pcm = pcm.GetAwaiter().GetResult()
            File.WriteAllBytes(Path.Combine(folder, $"{name}.wav"), Array.append (Speech.wavHeader Speech.defaultRate pcm.Length) pcm)
            printfn "%5.0f s  %s  %.2f s of sound" clock.Elapsed.TotalSeconds name (Speech.seconds Speech.defaultRate pcm.Length)

let score (folder: string) =
    let heard =
        File.ReadAllLines(Path.Combine(folder, "heard.tsv"))
        |> Array.map (fun line -> line.Split '\t')
        |> Array.map (fun parts -> parts[0], parts[1])
        |> Map.ofArray

    let texts = Map.ofList calls

    // Lines that were said in both ways.
    let both =
        lines
        |> List.choose (fun (name, _) ->
            let errors way =
                heard
                |> Map.tryFind $"{name}-{way}"
                |> Option.map (fun words -> words, VoiceEval.wordErrors texts[$"{name}-{way}"] words)

            Option.map2 (fun dash comma -> name, dash, comma) (errors "dash") (errors "comma"))

    /// The last word was left out: the last of the differences is a word missed, and it is the last word of the text.
    let lost name (_, errors: VoiceEval.WordErrors) =
        match List.tryLast errors.Differences with
        | Some(VoiceEval.Missed word) -> word = List.last (VoiceEval.words texts[$"{name}-dash"])
        | _ -> false

    for name, dash, comma in both do
        for way, (words, errors) in [ "dash", dash; "comma", comma ] do
            let differences = errors.Differences |> List.map VoiceEval.describe |> String.concat ", "
            let mark = if lost name (words, errors) then "LOST" else "    "
            printfn "%s %-15s %s  [%s]" mark $"{name}-{way}" words differences

    for kind in [ "one"; "longer" ] do
        let some = both |> List.filter (fun (name, _, _) -> name.StartsWith kind)
        let lostDash = some |> List.filter (fun (name, dash, _) -> lost name dash)
        let back = lostDash |> List.filter (fun (name, _, comma) -> not (lost name comma))
        let lostComma = some |> List.filter (fun (name, _, comma) -> lost name comma)
        let errors pick = some |> List.sumBy (pick >> snd >> fun (errors: VoiceEval.WordErrors) -> errors.Differences.Length)

        printfn
            "%s: %d lines; last word lost: dash %d, comma %d; back %d of %d; words misheard in all: dash %d, comma %d"
            kind
            some.Length
            lostDash.Length
            lostComma.Length
            back.Length
            lostDash.Length
            (errors (fun (_, dash, _) -> dash))
            (errors (fun (_, _, comma) -> comma))

match fsi.CommandLineArgs |> Array.tail |> List.ofArray with
| [ "speak"; folder; seconds ] ->
    speak folder (float seconds) (Speech.sidecar (new HttpClient(Timeout = Timeout.InfiniteTimeSpan)) Speech.defaultAddress)
| [ "speak"; folder; seconds; "fake" ] -> speak folder (float seconds) (Voice.fake 0.0)
| [ "score"; folder ] -> score folder
| _ -> failwith "use: run.fsx speak <new folder> <seconds> [fake] | score <folder>"
