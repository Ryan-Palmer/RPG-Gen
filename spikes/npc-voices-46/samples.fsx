// Sample voices for Ryan to hear, and the voice's costs (#46): each voice designed once from a fictional look with the
// app's own code, its lines spoken from the kept clip, then a page read by the narrator and two of them.
//   dotnet fsi samples.fsx <output folder> [fake]
// Needs the voice sidecar (GPU: about 6 GB with speech-to-text); `fake` uses the fake speaker. Build src/RPGGen.Server
// and src/RPGGen.Eval first.
#r "../../src/RPGGen.Server/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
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
let folder = args.Head
let isFake = List.contains "fake" args
let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let speaker = if isFake then Voice.fake 0.0 else Speech.sidecar http Speech.defaultAddress
let done' (work: Task<'result>) = work.GetAwaiter().GetResult()
let wanted (result: Result<'value, string>) = result |> Result.defaultWith failwith
Directory.CreateDirectory folder |> ignore

/// All the GPU memory in use, by everything on it. The run stops past 30.5 GB.
let memory () =
    if isFake then
        "no GPU"
    else
        let ask = ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits")
        ask.RedirectStandardOutput <- true

        match Process.Start ask with
        | null -> failwith "nvidia-smi did not start"
        | asked ->
            use asked = asked
            let used = asked.StandardOutput.ReadToEnd().Trim() |> int

            if used > 30_500 then
                failwith $"{used} MiB of GPU memory in use: stopped"

            $"{used} MiB"

let heard (wav: byte array) (expected: string) =
    if isFake then
        "not transcribed"
    else
        let text = done' (VoiceEval.sidecarTranscriber http Speech.defaultAddress wav) |> wanted
        let errors = VoiceEval.wordErrors (Speech.sentences expected |> String.concat " ") text
        let differences = errors.Differences |> List.map VoiceEval.describe |> String.concat "; "
        $"WER %.0f{100.0 * errors.Rate}%% ({differences}); heard: {text}"

/// The sound itself: its loudest sample, clipping and silences, by the voice eval's own measures.
let checks (wav: byte array) =
    let found = VoiceEval.parseWav wav |> wanted |> VoiceEval.analyse

    $"%.1f{found.Seconds} s, peak %.2f{found.Peak}, {found.ClippedSamples} clipped, silence before %.2f{found.LeadingSilence} inside %.2f{found.LongestInnerSilence} after %.2f{found.TrailingSilence}"

/// Speak the lines in turn into one WAV: its bytes, the seconds to the first sound and to the last.
let speak (lines: (string * Speech.Clip option) list) =
    task {
        let clock = Stopwatch.StartNew()

        let! chunks =
            lines
            |> List.indexed
            |> TaskSeq.ofList
            |> TaskSeq.collect (fun (index, (text, clip)) ->
                taskSeq {
                    let! speech = speaker.Speak text clip (index = 0) CancellationToken.None
                    for chunk in (wanted speech).Pcm do
                        yield clock.Elapsed.TotalSeconds, chunk
                })
            |> TaskSeq.toListAsync

        let pcm = chunks |> List.map snd |> Array.concat
        return Array.append (Speech.wavHeader Speech.defaultRate pcm.Length) pcm, fst chunks.Head, clock.Elapsed.TotalSeconds
    }
    |> done'

let save (name: string) (expected: string) (lines: (string * Speech.Clip option) list) =
    let wav, first, total = speak lines
    File.WriteAllBytes(Path.Combine(folder, $"{name}.wav"), wav)
    printfn "%s: made in %.1f s, first sound %.2f s; %s; %s" name total first (checks wav) (heard wav expected)

/// Fictional people, their looks as stories write them; what the page calls them; a short, a middling and a long line.
let voices =
    [ "keeper", Some "A man", "A man with a hunched back and skin like cured leather, wearing a stained woollen tunic."
      "guard", Some "A man", "A stout man in a blue-and-gold livery, looking deeply offended."
      "innkeeper", Some "A woman", "A broad, red-cheeked woman of fifty with flour on her sleeves and a loud laugh."
      "scholar", Some "A woman", "A thin young woman in an ink-stained robe, blinking behind round spectacles."
      "smuggler", Some "A man", "A man with a jagged scar across his nose and a heavy leather coat."
      "goblin", None, "A small green goblin with ragged ears, yellow teeth and a coat of stolen buttons."
      // Two looks as play really writes them: one that is mostly scene, and one that does not say man or woman.
      "passenger", Some "A man", "A slumped figure in a gondola, draped in heavy, dark clothing that obscures their frame against the low seat. The person remains motionless in the shadows of the vessel, head bowed amidst the damp wood and velvet cushions."
      "sexton", None, "a weathered face with deep wrinkles and a stained apron" ]

let lines =
    [ "short", "\"Who goes there?\""
      "middling", "\"Mind your own business, and mind the tide while you are at it.\""
      "long", "\"They moved it with such haste, as if the saints themselves were weeping. I saw a dark boat, and a man who never looked up. Do not ask me for his name.\"" ]

/// A refused design (it ran on, stopped early or was silent) is reported, and that person has no lines.
let designed =
    printfn "before designing: %s" (memory ())

    voices
    |> List.choose (fun (name, sounds, look) ->
        let description = $"""{sounds |> Option.map (fun who -> who + ", ") |> Option.defaultValue ""}{look}"""
        let clock = Stopwatch.StartNew()

        match done' (speaker.Design description Clips.words CancellationToken.None) with
        | Error error ->
            printfn "%s: REFUSED after %.1f s: %s; %s" name clock.Elapsed.TotalSeconds error (memory ())
            None
        | Ok wav ->
            File.WriteAllBytes(Path.Combine(folder, $"{name}-clip.wav"), wav)
            let seconds, used = clock.Elapsed.TotalSeconds, memory ()
            printfn "%s: designed in %.1f s, %s; %s; %s" name seconds used (checks wav) (heard wav Clips.words)
            Some(name, ({ Text = Clips.words; Wav = wav }: Speech.Clip)))
    |> Map.ofList

printfn "after designing: %s" (memory ())

for KeyValue(name, clip) in designed do
    for length, line in lines do
        let spoken = Speakers.quotes line |> List.map (fun quote -> quote, clip)
        save $"{name}-{length}" line (Speech.lines spoken line)

/// A page two of them speak on, cut as the server cuts it.
let page =
    "The fog lies thick on the chapel steps, and the rope hangs cut where the bell should be. \"Who goes there?\" the keeper calls, his lamp held high. Ysolde raises both hands and tells him she has come about the bell. \"Then you have come too late,\" he mutters. \"It went out on the tide.\" Behind them a bench scrapes. \"He knows more than that,\" the innkeeper says, folding her arms. \"Ask him who paid for the boat.\""

let quotes = Speakers.quotes page
let speaking = [ "keeper"; "keeper"; "keeper"; "innkeeper"; "innkeeper" ]

let mixed =
    List.zip quotes speaking
    |> List.choose (fun (quote, name) -> designed.TryFind name |> Option.map (fun clip -> quote, clip))

save "page-narrator-only" page (Speech.lines [] page)
save "page-with-voices" page (Speech.lines mixed page)

// What a drawn picture costs the next page: the voice parked, then two clips encoded again.
done' (speaker.Park CancellationToken.None) |> wanted
save "page-after-park" page (Speech.lines mixed page)
printfn "at the end: %s" (memory ())
