// The marks of docs/design/voice-ahead.md, section 5: the app's own Voice.readPage reads six saved pages up to the end of a
// new person's first line, twice with their voice kept, then with none.
//   dotnet fsi spikes/voice-ahead-445/marks.fsx <new folder> [fake]
// Needs the voice sidecar on 8766 (GPU, play mode); `fake` uses the fake speaker, to try the script. Build RPGGen.slnx
// first. Writes heard/<page>-<reading>.wav, each as the reader hears it, its silences included.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

type Picked = { Source: string; Lead: float; Before: string; Line: string; Person: Character }

let args = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let folder = Path.GetFullPath args.Head
let isFake = List.contains "fake" args
if Directory.Exists folder then failwith $"{folder} is there already: give a new folder"
let heard = Path.Combine(folder, "heard")
Directory.CreateDirectory heard |> ignore
let stories = Store.StoriesRoot(Path.Combine(folder, "stories"))
let repo = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let pages = Jsonl.read<Picked> (Path.Combine(__SOURCE_DIRECTORY__, "pages.jsonl")) |> Result.defaultWith failwith

let anyPage =
    match Images.readSet (Path.Combine(repo, "evals/images/dev.jsonl")) with
    | Ok((_, _, page :: _) :: _) -> page
    | other -> failwithf "no page: %A" (Result.map List.length other)

let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)

/// The fake one makes a voice in 7 s and its sound at once, so the silence to expect is 7 s less the sound before the line.
let speaker =
    if isFake then
        let fake = Voice.fake 0.0

        { fake with
            Design =
                fun description words ct ->
                    task {
                        do! Task.Delay(7000, ct)
                        return! fake.Design description words ct
                    } }
    else
        Speech.sidecar http Speech.defaultAddress

/// The most GPU memory seen in use (MiB). Past 30.5 GB the script stops.
let most = ConcurrentQueue<int>()

let watch =
    task {
        while not isFake do
            match! Gpu.used CancellationToken.None with
            | Ok used ->
                most.Enqueue used
                if used > Gpu.targetMiB then
                    printfn "%d MiB of GPU memory in use: stopped" used
                    exit 3
            | Error error -> printfn "no GPU reading: %s" error

            do! Task.Delay 1000
    }

/// A piece of sound: when it came (seconds from the start of the reading), and whether it is the person's line.
type Piece = { At: float; Pcm: byte array; Line: bool }

/// What a reader heard: the first sound, and the silence before the person's line and before any other piece, as
/// web/src/voice.ts plays it (each piece when it comes, or when the one before ends).
type Heard = { First: float; Before: float; Others: float; Designed: float }

let rate = Speech.defaultRate

let playedAt (pieces: Piece list) =
    pieces
    |> List.mapFold
        (fun (nextAt: float option) piece ->
            let at = max (defaultArg nextAt 0.0) (piece.At + 0.05)
            let gap = nextAt |> Option.map (fun nextAt -> at - nextAt) |> Option.defaultValue 0.0
            (piece, gap), Some(at + Speech.seconds rate piece.Pcm.LongLength))
        None
    |> fst

let read (story: string) (page: Picked) (name: string) =
    task {
        let! parked = speaker.Park CancellationToken.None
        parked |> Result.defaultWith (fun error -> failwith $"not parked: {error}")
        let pieces, designs = ConcurrentQueue<Piece>(), ConcurrentQueue<float>()
        let clock = Stopwatch.StartNew()

        let timed =
            { speaker with
                Speak =
                    fun text clip first ct ->
                        task {
                            match! speaker.Speak text clip first ct with
                            | Error error -> return Error error
                            | Ok speech ->
                                if speech.Rate <> rate then failwith $"the voice is at {speech.Rate} Hz"

                                return
                                    Ok
                                        { speech with
                                            Pcm =
                                                speech.Pcm
                                                |> TaskSeq.map (fun pcm ->
                                                    pieces.Enqueue { At = clock.Elapsed.TotalSeconds; Pcm = pcm; Line = clip.IsSome }
                                                    pcm) }
                        }
                Design =
                    fun description words ct ->
                        task {
                            let from = clock.Elapsed.TotalSeconds
                            let! made = speaker.Design description words ct
                            designs.Enqueue(clock.Elapsed.TotalSeconds - from)
                            return made
                        } }

        let who: Voice.Who =
            fun _ _ ->
                Task.FromResult [ { Speakers.Start = page.Before.Length; Speakers.Length = page.Line.Length }, page.Person ]

        // It says "no story" once the page is read: only the line of voice.jsonl needs one.
        let voice = Voice.start timed who stories (printfn "  %s")
        do! Voice.readPage voice story [ { anyPage with Narration = page.Before + page.Line } ]
        let played = playedAt (List.ofSeq pieces)
        let line = played |> List.findIndex (fun (piece, _) -> piece.Line)

        let sound =
            played
            |> List.collect (fun (piece, gap) -> [ Array.zeroCreate<byte> (2 * int (gap * float rate)); piece.Pcm ])
            |> Array.concat

        File.WriteAllBytes(Path.Combine(heard, name + ".wav"), Array.append (Speech.wavHeader rate sound.Length) sound)

        return
            { First = (List.head played |> fst).At
              Before = snd played[line]
              Others = played |> List.indexed |> List.filter (fst >> (<>) line) |> List.sumBy (snd >> snd)
              Designed = Seq.sum designs }
    }

let run =
    task {
        // Not counted: the first voice after a start is slow.
        let! warm = speaker.Design "A woman, tall, grey cloak" Clips.words CancellationToken.None
        warm |> Result.map ignore |> Result.defaultWith failwith

        let! results =
            List.indexed pages
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (index, page) ->
                task {
                    let story = $"page-{index + 1}"
                    let clip = Path.Combine(Store.folder stories story, Clips.path page.Person)
                    let description = (Clips.description None page.Person).Value
                    let! kept = speaker.Design description Clips.words CancellationToken.None
                    Store.writeWhole clip (kept |> Result.defaultWith failwith)
                    let! one = read story page $"{index + 1}-kept-1"
                    let! two = read story page $"{index + 1}-kept-2"
                    File.Delete clip
                    let! fresh = read story page $"{index + 1}-new"
                    printfn "%d %s (%.1f s before the line)" (index + 1) page.Source page.Lead
                    for name, one in [ "kept 1", one; "kept 2", two; "new", fresh ] do
                        printfn "  %s: first sound %.2f s, silence before the line %.2f s, other silences %.2f s, voice made in %.1f s" name one.First one.Before one.Others one.Designed
                    let more (of': Heard -> float) = of' fresh - (of' one + of' two) / 2.0
                    return page.Lead, more _.First, more _.Before
                })
            |> TaskSeq.toListAsync

        printfn "\n| Sound before the line | First sound, new less kept | Silence before the line, new less kept |\n|---|---|---|"
        for lead, first, before in results do printfn "| %.1f s | %+.2f s | %+.2f s |" lead first before
        let firsts = results |> List.map (fun (_, first, _) -> first) |> List.sort
        let median = (firsts[2] + firsts[3]) / 2.0
        let tell mark (passes: bool) = printfn "mark %s: %s" mark (if passes then "pass" else "FAIL")
        tell $"1, first sound: median %.2f{median} s (0.5), most %.2f{List.last firsts} s (1)" (median <= 0.5 && List.last firsts <= 1.0)
        let late = results |> List.filter (fun (lead, _, _) -> lead >= 45.0) |> List.map (fun (_, _, before) -> before)
        tell $"2, silence after 45 s: {late.Length} pages, most %.2f{List.max late} s (1)" (List.max late <= 1.0)
        let longest = results |> List.map (fun (_, _, before) -> before) |> List.max
        tell $"3, silence on any page: %.2f{longest} s (5)" (longest <= 5.0)
        if not most.IsEmpty then tell $"4, GPU memory: {Seq.max most} MiB ({Gpu.targetMiB})" (Seq.max most <= Gpu.targetMiB)
    }

run.GetAwaiter().GetResult()
