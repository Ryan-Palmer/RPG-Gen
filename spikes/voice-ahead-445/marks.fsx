// The marks of docs/design/voice-ahead.md, sections 9 and 11, with the server's own steps (Pictures.pageThenPicture, Voice.makeAhead).
//   dotnet fsi spikes/voice-ahead-445/marks.fsx <new folder> [chain] [fake]
// `chain`: only the chain (marks 8 and 9), up to the first line of its last page.
// Needs Gemma in play mode, ComfyUI on 8188 and the voice sidecar on 8766 (slot.sh starts and stops the sidecar); `fake` needs
// none of them, to try the script. Build RPGGen.slnx first, at 71538790: since then the server's log takes a note, not a string. (at-the-line.fsx is the script of section 6's marks.)
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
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

let args = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let folder = Path.GetFullPath args.Head
let isFake = List.contains "fake" args
let onlyChain = List.contains "chain" args
if Directory.Exists folder then failwith $"{folder} is there already: give a new folder"
Directory.CreateDirectory folder |> ignore
let stories = Store.StoriesRoot(Path.Combine(folder, "stories"))
let clock = Stopwatch.StartNew()
let now () = clock.Elapsed.TotalSeconds
let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let comfy = Comfy.client (new HttpClient()) Comfy.defaults

// ---------- The story: four pages in a row, a new person's first line on each but the first ----------

let run = "I:/Repos/RPGGen/evals/runs/20261224-054406-379-blind-new/pages.jsonl"

/// Who speaks first on pages 1 to 3 (the blind readers of #379, count.fsx). Every quote of the page is given to them, so the
/// chain does not depend on the model.
let speakers = [ "Orrin Sedge"; "Silas"; "Tove Marrin" ]

let pages =
    Images.readSet run
    |> Result.defaultWith failwith
    |> List.pick (fun (scenario, seed, pages) -> if scenario = "compass-answers" && int seed = 2 then Some pages else None)
    |> List.truncate 4
    |> List.map (fun page -> { page with Image = None; Audio = None })

let who: Voice.Who =
    fun pages _ ->
        Speakers.people pages
        |> List.tryFind (fun person -> Some person.Name = List.tryItem (pages.Length - 2) speakers)
        |> Option.map (fun person -> Speakers.quotes (List.last pages).Narration |> List.map (fun quote -> quote, person))
        |> Option.defaultValue []
        |> Task.FromResult

let header: StoryHeader =
    { LogVersion = 1
      Id = "chain"
      Title = "Chain"
      Seed = 2UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

// ---------- The card, read five times a second. Past 30.5 GB the script stops ----------

let readings = ConcurrentQueue<int>()

let smi =
    if isFake then
        None
    else
        ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits -lms 200", RedirectStandardOutput = true, UseShellExecute = false)
        |> Process.Start
        |> Option.ofObj

/// The one way out: the memory mark is told however far the run came, ComfyUI keeps no model, and nothing of ours runs on.
let finish (code: int) =
    if not readings.IsEmpty then
        let most = Seq.max readings
        printfn "mark 6, GPU memory: %d MiB (%d): %s" most Gpu.targetMiB (if most <= Gpu.targetMiB then "pass" else "FAIL")

    if not isFake then
        (Comfy.free comfy CancellationToken.None).GetAwaiter().GetResult() |> printfn "ComfyUI freed: %A"

    smi |> Option.iter _.Kill()
    exit code

smi
|> Option.iter (fun smi ->
    smi.OutputDataReceived.Add(fun line ->
        match Int32.TryParse line.Data with
        | true, used ->
            readings.Enqueue used

            if used > Gpu.targetMiB then
                printfn "%d MiB of GPU memory in use: stopped" used
                finish 3
        | _ -> ())

    smi.BeginOutputReadLine())

// ---------- The voice, noting its work ----------

/// A voice being made: whose (its description), from when to when, and whether it came out.
type Design = { Of: string; From: float; To: float; Made: bool }

let designs = ConcurrentQueue<Design>()
/// One for each voice begun.
let begun = ConcurrentQueue<string>()
/// Sound: when it came, and its seconds.
let sounds = ConcurrentQueue<float * float>()

/// The fake one makes a voice in 7 s, and a second of sound in 1.5 s (as slow as in section 10's run).
let speaker =
    let real =
        if isFake then
            let fake = Voice.fake 0.0

            { fake with
                Speak =
                    fun text clip first ct ->
                        task {
                            let! spoken = fake.Speak text clip first ct

                            return
                                spoken
                                |> Result.map (fun speech ->
                                    { speech with
                                        Pcm =
                                            speech.Pcm
                                            |> TaskSeq.mapAsync (fun pcm ->
                                                task {
                                                    do! Task.Delay(TimeSpan.FromSeconds(1.5 * Speech.seconds speech.Rate pcm.LongLength), ct)
                                                    return pcm
                                                }) })
                        }
                Design =
                    fun description words ct ->
                        task {
                            do! Task.Delay(7000, ct)
                            return! fake.Design description words ct
                        } }
        else
            Speech.sidecar http Speech.defaultAddress

    { real with
        Speak =
            fun text clip first ct ->
                task {
                    match! real.Speak text clip first ct with
                    | Error error -> return Error error
                    | Ok speech ->
                        return
                            Ok
                                { speech with
                                    Pcm =
                                        speech.Pcm
                                        |> TaskSeq.map (fun pcm ->
                                            sounds.Enqueue(now (), Speech.seconds speech.Rate pcm.LongLength)
                                            pcm) }
                }
        Design =
            fun description words ct ->
                task {
                    let from = now ()
                    begun.Enqueue description

                    try
                        let! made = real.Design description words ct
                        designs.Enqueue { Of = description; From = from; To = now (); Made = made.IsOk }
                        return made
                    with error ->
                        designs.Enqueue { Of = description; From = from; To = now (); Made = false }
                        return Error error.Message
                } }

let isMaking () = begun.Count > designs.Count

let log = printfn "  %s"
let voice = Voice.start speaker who stories log

/// The plot step at its slowest tenth (section 9's estimate).
let plotSeconds = 4.0

let draw: Pictures.Illustrator =
    if isFake then
        Pictures.fake stories (TimeSpan.FromSeconds 1.0)
    else
        fst (Pictures.comfy stories Comfy.defaults.Address)

let engraver =
    Pictures.engraver draw log
    |> Pictures.withPlotter (fun _ _ -> task { do! Task.Delay(TimeSpan.FromSeconds plotSeconds) })
    |> Pictures.withVoice voice

// ---------- A turn's text ----------

let storyteller = Llm.agent (Llm.chatClient http Llm.defaults) "Marks" "You tell a fantasy story in plain prose." 0.0f

/// The same question each time: a page's worth of prose. Its seconds and letters.
let text () =
    task {
        let from = now ()

        if isFake then
            do! Task.Delay 1000
            return now () - from, 0
        else
            let! items =
                Llm.stream storyteller $"{pages[1].Narration}\n\nTell what happens next, in about 150 words." CancellationToken.None
                |> TaskSeq.toListAsync

            let letters = items |> List.sumBy (fun item -> match item with Llm.Delta(text, _) -> text.Length | _ -> 0)
            if letters = 0 then failwith "Gemma wrote nothing"
            return now () - from, letters
    }

let wake () =
    task {
        if not isFake then
            let! response = http.PostAsync(Uri(Speech.defaultAddress, "/unpark"), null)
            response.EnsureSuccessStatusCode() |> ignore
    }

let mean (values: float list) = if values.IsEmpty then nan else List.average values
let tell mark (passes: bool) = printfn "mark %s: %s" mark (if passes then "pass" else "FAIL")
let seconds (count: float) = Task.Delay(TimeSpan.FromSeconds(max 0.0 count))
let clipOf (person: Character) = Path.Combine(Store.folder stories header.Id, Clips.path person)
let people = Speakers.people pages |> List.filter (fun person -> List.contains person.Name speakers)

/// A part that fails is told, and the parts after it still run.
let part (name: string) (work: unit -> Task<unit>) =
    task {
        try
            do! work ()
        with error ->
            printfn "%s: NOT MEASURED, %s" name error.Message
    }

/// When the sound is over for the reader, as web/src/voice.ts plays it: each piece when it comes, or when the one before ends.
/// (Section 9's run took the first sound plus the length, which is too early when the voice is made slower than it is heard.)
let heardUntil () =
    sounds |> Seq.fold (fun over (at, length) -> max over (at + 0.05) + length) 0.0

/// The silences the reader hears between two pieces of a page, the shortest too: a slow voice is many of them (told for #14, no mark).
let pauses () =
    sounds
    |> List.ofSeq
    |> List.mapFold (fun over (at, length) ->
        let start = max over (at + 0.05)
        (if over > 0.0 then start - over else 0.0), start + length) 0.0
    |> fst
    |> List.filter (fun pause -> pause > 0.001)

let chain () =
    task {
        if people.Length <> speakers.Length then failwithf "not the three people: %A" (people |> List.map _.Name)

        // Not counted: the first of each is slow.
        let! warm = speaker.Design "A woman, tall, grey cloak" Clips.words CancellationToken.None
        warm |> Result.map ignore |> Result.defaultWith failwith
        let! _ = text ()
        let! _ = text ()
        designs.Clear()
        begun.Clear()

        // ---------- Marks 4 and 5: the chain ----------
        Store.create stories header |> Result.defaultWith failwith
        printfn "The chain: each page asked for 20 s after the sound of the one before is over"

        let! waits =
            pages
            |> List.indexed
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (index, page) ->
                task {
                    sounds.Clear()
                    let shown = now ()

                    let turn =
                        Pictures.pageThenPicture engraver stories header (List.truncate index pages) (fun _ _ -> Task.FromResult(Ok page)) ignore ignore CancellationToken.None

                    while sounds.IsEmpty do
                        if now () - shown > 240.0 then failwith $"page {index} was not read in four minutes"
                        do! Task.Delay 100

                    if onlyChain && index = pages.Length - 1 then
                        // Nothing after its first line is needed. The script ends, and the reading with it.
                        let waited = designs |> Seq.filter (fun design -> design.From > shown) |> Seq.length
                        printfn "  page %d: first sound %.1f s after the page; voices made before it: %d" index (fst (Seq.head sounds) - shown) waited
                        return waited
                    else

                    // Until the reading is over: no sound for 3 s after some came (between sentences it is under 1 s).
                    while now () - fst (Seq.last sounds) < 3.0 do
                        if now () - shown > 240.0 then failwith $"page {index} was not read in four minutes"
                        do! Task.Delay 100

                    let first, length = fst (Seq.head sounds), sounds |> Seq.sumBy snd
                    let before = designs |> Seq.filter (fun design -> design.From > shown && design.From < first) |> List.ofSeq
                    let over = heardUntil ()
                    do! seconds (over + 20.0 - now ())
                    let running = isMaking ()
                    let act = now ()
                    do! Pictures.settled engraver
                    let settled = now () - act
                    let! stored = turn
                    stored |> Result.map ignore |> Result.defaultWith failwith
                    let ahead = designs |> Seq.filter (fun design -> design.From > first) |> List.ofSeq
                    printfn "  page %d: first sound %.1f s after the page, %.1f s of sound (%.2f s to make each second); voices made before it: %d; after it: %s; the act %.1f s after the sound was over, a voice running: %b, the turn began after %.2f s" index (first - shown) length ((fst (Seq.last sounds) - first) / length) before.Length (ahead |> List.map (fun design -> sprintf "%.1f s%s" (design.To - design.From) (if design.Made then "" else " (stopped)")) |> String.concat ", ") (act - over) running settled
                    let silences = pauses ()
                    printfn "    pauses heard in the page: %d (%d over 0.1 s), longest %.2f s, %.1f s in all" silences.Length (silences |> List.filter (fun pause -> pause > 0.1) |> List.length) (if silences.IsEmpty then 0.0 else List.max silences) (List.sum silences)
                    // The next page's text, as in play.
                    let! _ = text ()
                    return before.Length
                })
            |> TaskSeq.toListAsync

        let chain = List.ofSeq designs
        let made = chain |> List.filter _.Made |> List.countBy _.Of
        for person in people do printfn "  %s: clip %b, made %A" person.Name (File.Exists(clipOf person)) (made |> List.tryFind (fun (look, _) -> Some look = Clips.description None person) |> Option.map snd)
        let clips = Directory.GetFiles(Path.Combine(Store.folder stories header.Id, "clips"), "*.wav")
        let changed = clips |> Array.filter (fun clip -> chain |> List.filter _.Made |> List.exists (fun design -> abs ((File.GetLastWriteTime clip - DateTime.Now).TotalSeconds + now () - design.To) < 2.0) |> not)
        tell $"{(if onlyChain then 8 else 4)}, first lines that waited, of {speakers.Length}: {List.sum waits} (0)" (List.sum waits = 0)
        tell $"5, voices made more than once: {made |> List.filter (snd >> (<>) 1) |> List.length}, clips written later than their voice: {changed.Length} (0)" (made |> List.forall (snd >> (=) 1) && changed.Length = 0)
        let times = chain |> List.filter _.Made |> List.map (fun design -> design.To - design.From) |> List.sort
        printfn "  voices made in %A s" (times |> List.map (fun time -> Math.Round(time, 1)))

    }

// ---------- Mark 1: an act at ten moments of a voice ----------

/// A voice being made for `moment` seconds, then the player's act: how long until the turn may begin.
let stopped (moment: float) =
    task {
        people |> List.iter (clipOf >> File.Delete)
        do! wake ()
        let ahead = Voice.makeAhead voice header.Id pages
        do! seconds moment
        let running = isMaking ()
        let act = now ()
        do! Voice.hurried voice ahead
        let settled = now () - act
        if not running then printfn "  %.1f s in: NO VOICE WAS RUNNING" moment
        if people |> List.exists (clipOf >> File.Exists) then printfn "  %.1f s in: A CLIP WAS KEPT" moment
        return act, settled, running
    }

let acts () =
    task {
        printfn "An act at ten moments of a voice"

        let! acts =
            [ 0.2; 0.7; 1.3; 2.0; 2.7; 3.4; 4.1; 4.8; 5.5; 6.2 ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun moment ->
                task {
                    let! act, settled, running = stopped moment
                    // How long the sidecar goes on: a park waits until it has let go (and takes about 0.5 s itself).
                    let! _ = speaker.Park CancellationToken.None
                    printfn "  %.1f s in: the turn may begin after %.3f s; the voice let go and was parked %.2f s after the act" moment settled (now () - act)
                    return settled, running
                })
            |> TaskSeq.toListAsync

        let running = acts |> List.filter snd |> List.map fst
        tell $"1, until the turn may begin: {running.Length} of 10 with a voice running, most %.3f{List.max running} s (0.3)" (running.Length = 10 && List.max running <= 0.3)

    }

// ---------- Marks 2 and 3: text and picture, with a voice stopped and with none ----------

let pairs () =
    task {
        let story: Store.Story = { Header = header; Pages = pages }

        let arm (moment: float option) (drawn: bool) =
            task {
                let! act =
                    task {
                        match moment with
                        | Some moment ->
                            let! act, _, _ = stopped moment
                            return act
                        | None ->
                            do! wake ()
                            do! seconds 2.0
                            return now ()
                    }

                let! _, letters = text ()
                let told = now () - act

                let! picture =
                    task {
                        if drawn then
                            return! Voice.quietWhile voice log (fun () -> draw story 3 CancellationToken.None)
                        else
                            return Error "not asked for"
                    }

                match picture with Error error when drawn -> printfn "  NO PICTURE: %s" error | _ -> ()
                return told, (if picture.IsOk then Some(now () - act) else None), letters
            }

        // Not counted: the first picture may load more than the others.
        let! _ = arm None true
        printfn "Six pairs: a voice stopped, and none"

        let! pairs =
            [ 1.0; 5.0; 3.0; 2.0; 6.0; 4.0 ]
            |> List.indexed
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (index, moment) ->
                task {
                    let drawn = index < 3
                    let withVoice, without = (fun () -> arm (Some moment) drawn), (fun () -> arm None drawn)

                    let! (told, seen, letters), (toldNone, seenNone, lettersNone) =
                        task {
                            if index % 2 = 0 then
                                let! one = withVoice ()
                                let! two = without ()
                                return one, two
                            else
                                let! two = without ()
                                let! one = withVoice ()
                                return one, two
                        }

                    printfn "  stopped %.0f s in: text %.2f s (%d letters), none %.2f s (%d)%s" moment told letters toldNone lettersNone (match seen, seenNone with Some seen, Some none -> sprintf "; picture %.2f s, none %.2f s" seen none | _ -> "")
                    return told - toldNone, Option.map2 (-) seen seenNone, (toldNone, seenNone)
                })
            |> TaskSeq.toListAsync

        let texts = pairs |> List.map (fun (text, _, _) -> text)
        let pictures = pairs |> List.choose (fun (_, picture, _) -> picture)
        let spread (values: float list) = if values.IsEmpty then nan else List.max values - List.min values
        printfn "  with none, text differs by %.2f s from run to run, the picture by %.2f s" (pairs |> List.map (fun (_, _, (text, _)) -> text) |> spread) (pairs |> List.choose (fun (_, _, (_, picture)) -> picture) |> spread)
        tell $"2, text later by: mean %.2f{mean texts} s (0.5), most %.2f{List.max texts} s (1)" (mean texts <= 0.5 && List.max texts <= 1.0)
        let worst = if pictures.IsEmpty then nan else List.max pictures
        tell $"3, picture later by, {pictures.Length} of 3 pairs: mean %.2f{mean pictures} s (1), most %.2f{worst} s (2)" (pictures.Length = 3 && mean pictures <= 1.0 && worst <= 2.0)
        printfn "mark 7: work it out from the times above (count.fsx)"
    }

(task {
    do! part "marks 4 and 5" chain

    if not onlyChain then
        do! part "mark 1" acts
        do! part "marks 2 and 3" pairs
})
    .GetAwaiter()
    .GetResult()

finish 0
