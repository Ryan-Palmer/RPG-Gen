// The confirming run of the highest of three (#345; docs/design/npc-voices.md, 12): the app's own Voice.readPage gives two
// made-up boys a new voice each, up to 8 times over, from the real sidecar.
//   dotnet fsi spikes/voices-345/boys.fsx <new folder> [fake]
//   voice/.venv/Scripts/python.exe spikes/voices-345/pitch.py <folder>/kept   (and <folder>/takes)
// Needs the voice sidecar on 8766 (GPU: about 6 GB); `fake` uses the fake speaker. Build RPGGen.slnx first. Writes
// kept/<boy>-<n>.wav, what the app keeps, and takes/<boy>-<n>-<take>.wav, all it chose from. No line is spoken.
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
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let args = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let folder = Path.GetFullPath args.Head
let isFake = List.contains "fake" args
if Directory.Exists folder then failwith $"{folder} is there already: give a new folder"

let kept, takes, stories = Path.Combine(folder, "kept"), Path.Combine(folder, "takes"), Path.Combine(folder, "stories")
for made in [ kept; takes; stories ] do Directory.CreateDirectory made |> ignore

let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let speaker = if isFake then Voice.fake 0.0 else Speech.sidecar http Speech.defaultAddress

/// Stop past 30.5 GB of GPU memory in use, by everything on it.
let checkMemory () =
    if not isFake then
        let ask = ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits")
        ask.RedirectStandardOutput <- true

        match Process.Start ask with
        | null -> failwith "nvidia-smi did not start"
        | asked ->
            use asked = asked
            let used = asked.StandardOutput.ReadToEnd().Trim() |> int

            if used > 30_500 then
                printfn "%d MiB of GPU memory in use: stopped" used
                exit 3

let repo = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let anyone = (SpeakerSet.load (Path.Combine(repo, "evals/speakers/dev.jsonl"))).Head.People.Head

let page =
    match Images.readSet (Path.Combine(repo, "evals/images/dev.jsonl")) with
    | Ok((_, _, page :: _) :: _) -> { page with Narration = "\"The lamps are all out, sir.\"" }
    | other -> failwithf "no page: %A" (Result.map List.length other)

let boys =
    [ "1-boy", "Pip", "a skinny boy of nine, patched coat"
      "3-dwarf-boy", "Odd", "A dwarf boy, sturdy, short black hair, a leather apron." ]

let clock = Stopwatch.StartNew()

/// One boy's new voice, by the app. No round starts after 8 and a half minutes (one takes about 66 s).
let give round (file, name, look) =
    task {
        checkMemory ()

        let boy =
            { anyone with
                Id = CharacterId(Slug.ofName name)
                Name = name
                Pronouns = Some Pronouns.He
                Class = None
                StatBlock = None
                Concept = ""
                Visual = look }

        let made = ConcurrentQueue<byte array>()

        let recorded =
            { speaker with
                Speak = (Voice.fake 0.0).Speak
                Park = fun _ -> Task.FromResult(Ok())
                Design =
                    fun description words ct ->
                        task {
                            let! take = speaker.Design description words ct

                            match take with
                            | Ok wav ->
                                made.Enqueue wav
                                File.WriteAllBytes(Path.Combine(takes, $"{file}-{round}-{made.Count}.wav"), wav)
                            | Error error -> printfn "%s-%d: a take was refused (%s)" file round error

                            return take
                        } }

        let who: Voice.Who =
            fun pages _ -> Speakers.quotes (List.last pages).Narration |> List.map (fun quote -> quote, boy) |> Task.FromResult

        let story = $"{file}-{round}"
        let started = clock.Elapsed.TotalSeconds
        do! Voice.readPage (Voice.start recorded who (Store.StoriesRoot stories) ignore) story [ page ]
        let clip = Path.Combine(Store.folder (Store.StoriesRoot stories) story, Clips.path boy)

        if File.Exists clip then
            File.Copy(clip, Path.Combine(kept, $"{file}-{round}.wav"))
            let picked = made |> Seq.findIndex ((=) (File.ReadAllBytes clip))
            let read = made |> Seq.map (Pitch.ofWav >> Option.map (sprintf "%.0f") >> Option.defaultValue "none") |> String.concat ", "
            printfn "%s: kept take %d of %d (read as %s Hz), %.0f s" story (picked + 1) made.Count read (clock.Elapsed.TotalSeconds - started)
        else
            printfn "%s: NO VOICE" story
    }

for round in 1..8 do
    if clock.Elapsed.TotalMinutes < 8.5 then
        for boy in boys do (give round boy).GetAwaiter().GetResult()

printfn "done in %.0f s" clock.Elapsed.TotalSeconds
