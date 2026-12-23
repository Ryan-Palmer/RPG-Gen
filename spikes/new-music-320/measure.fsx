// #320 slice 2, measures 1 to 4 (docs/design/music-refresh.md section 4), with the server's own code: the voice, the
// illustrator and the maker of new clips. Nothing is written outside <new folder>: the story is copied there and the clips
// stay there.
//   dotnet fsi spikes/new-music-320/measure.fsx <story folder> <new folder>
// Needs Gemma in play mode (dev.ps1 up lmstudio), ComfyUI and the voice sidecar. Build RPGGen.slnx first. About 25 minutes.
// It ends at the first reading over 30,500 MiB.
//   dotnet fsi spikes/new-music-320/measure.fsx words <new folder>
// The listening test of section 5: for Calm and Tension three clips with today's words and three with mixed words, under
// shuffled letters; key.json says which is which. About 3 minutes.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "C:/Program Files/dotnet/shared/Microsoft.AspNetCore.App/11.0.1/Microsoft.AspNetCore.Http.Abstractions.dll"
#r "C:/Program Files/dotnet/shared/Microsoft.AspNetCore.App/11.0.1/Microsoft.AspNetCore.Http.Features.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/Giraffe.dll"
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
open RPGGen.Server

module Music = RPGGen.Engine.Music

let source, folder =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; source; folder ] -> source, Path.GetFullPath folder
    | _ -> failwith "say the story folder (or words) and a new folder"

if Directory.Exists folder then
    failwith $"{folder} is there already"

let clips = Path.Combine(folder, "music")
Directory.CreateDirectory clips |> ignore
let wait (work: Task<'result>) = work.GetAwaiter().GetResult()
let log = eprintfn "  %s"

// ---------- The card, read ten times a second ----------

type Reading = { At: DateTime; MiB: int; Busy: int }

let readings = ConcurrentQueue<Reading>()

let smi =
    let start =
        ProcessStartInfo(
            "nvidia-smi",
            "--query-gpu=memory.used,utilization.gpu --format=csv,noheader,nounits -lms 100",
            RedirectStandardOutput = true,
            UseShellExecute = false
        )

    Process.Start start |> Option.ofObj |> Option.get

let finish (code: int) =
    smi.Kill()
    exit code

/// Set at the first reading over the target: whatever runs is stopped.
let over = new CancellationTokenSource()

smi.OutputDataReceived.Add(fun line ->
    match line.Data |> Option.ofObj |> Option.map _.Split(',') with
    | Some [| memory; busy |] ->
        let reading =
            { At = DateTime.Now
              MiB = int memory
              Busy = int busy }

        readings.Enqueue reading

        if reading.MiB > Music.targetMiB && not over.IsCancellationRequested then
            printfn "OVER THE TARGET: %d MiB" reading.MiB
            over.Cancel()
    | _ -> ())

smi.BeginOutputReadLine()
Thread.Sleep 1000

let since (start: DateTime) = readings |> Seq.filter (fun reading -> reading.At >= start) |> List.ofSeq

let now () = Seq.last readings

/// The step's answer, its seconds and the highest reading meanwhile. Ends the run if the card went over the target.
let measured (work: unit -> 'result) =
    let start = DateTime.Now
    let result = work ()
    let seconds = (DateTime.Now - start).TotalSeconds
    Thread.Sleep 200
    let peak = since start |> List.map _.MiB |> List.max

    if over.IsCancellationRequested then
        printfn "stopped: %d MiB" peak
        finish 1

    result, seconds, peak

let client = Comfy.client (new HttpClient()) Comfy.defaults

// ---------- The listening test ----------

if source = "words" then
    let shuffle = Random 320

    let key =
        [ for mood in [ MusicMoods.Calm; MusicMoods.Tension ] do
              let mixed = Music.mixes mood |> List.randomSampleWith shuffle 3

              // Numbers the library has not used.
              let todays = [ for take in 81..83 -> "today", Music.clip mood take ]

              let varied =
                  mixed
                  |> List.mapi (fun index words ->
                      "mixed",
                      { Music.clip mood (91 + index) with
                          Words = words })

              for index, (arm, clip) in todays @ varied |> List.randomShuffleWith shuffle |> List.indexed do
                  let name = $"{MusicMoods.key mood}-{char (int 'a' + index)}.mp3"

                  let made, seconds, peak =
                      measured (fun () ->
                          Music.make
                              client
                              Gpu.used
                              Music.targetMiB
                              (Path.Combine(clips, name))
                              (Music.graph clip)
                              over.Token
                          |> wait)

                  printfn "%s: %.1f s, peak %d, %A" name seconds peak (made |> Result.map ignore)

                  {| Name = name
                     Arm = arm
                     Words = clip.Words
                     Seed = Music.seed mood clip.Take |} ]

    File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize key)
    Comfy.free client CancellationToken.None |> wait |> printfn "freed: %A"
    finish 0

// ---------- The server's parts, on a copy of the story ----------

let id = DirectoryInfo(source).Name
let stories = Store.StoriesRoot(Path.Combine(folder, "stories"))
let copy = Path.Combine(folder, "stories", id)

for file in Directory.GetFiles(source, "*", SearchOption.AllDirectories) do
    let target = Path.Combine(copy, Path.GetRelativePath(source, file))
    Path.GetDirectoryName target |> Option.ofObj |> Option.iter (Directory.CreateDirectory >> ignore)
    File.Copy(file, target)

let story = Store.load stories id |> Result.defaultWith failwith

let last = List.last story.Pages
let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let voice = Voice.start (Speech.sidecar http Speech.defaultAddress) Voice.fakeWho stories log
let draw, _ = Pictures.comfy stories Comfy.defaults.Address

let picture () =
    let drawn, seconds, peak =
        measured (fun () -> Voice.quietWhile voice log (fun () -> draw story last.Number over.Token) |> wait)

    match drawn with
    | Ok drawn -> printfn "  picture: %.1f s in all, the page alone %.1f s, peak %d" seconds drawn.Timings["page"] peak
    | Error error -> printfn "  NO PICTURE: %s" error

    seconds

let park () = Voice.parkedWhile voice CancellationToken.None Task.FromResult |> wait

printfn "At the start: %d MiB (Gemma should be loaded, the voice in any state)" (now ()).MiB

printfn "1. At rest after a page's picture and reading, the voice parked"

for page in 1..5 do
    picture () |> ignore
    let (), seconds, peak = measured (fun () -> Voice.readPage voice id story.Pages |> wait)
    printfn "  reading: %.1f s, peak %d" seconds peak
    let parked = park ()
    Thread.Sleep 2000
    printfn "  page %d: at rest %d MiB (park: %A)" page (now ()).MiB parked

printfn "2. Ten clips"
let compose = NewMusic.comfy voice Comfy.defaults.Address clips log

let times =
    [ for index in 0..9 do
          let mood = MusicMoods.all[index % MusicMoods.all.Length]
          let watch = Stopwatch.StartNew()
          let idle = ref 0.0

          let outcome, seconds, peak =
              measured (fun () -> compose mood (fun () -> idle.Value <- watch.Elapsed.TotalSeconds) over.Token |> wait)

          printfn "  %A: %A, made in %.1f s, memory back at %.1f s, peak %d" mood outcome idle.Value seconds peak
          idle.Value ]

printfn "3. A turn sent at twelve moments of a clip"
let maker = NewMusic.maker compose log
let length = List.average times
let before = (now ()).MiB
NewMusic.want MusicMoods.Calm maker

for step in 1..12 do
    // The clip begins (again) here: the one before was stopped, and is wanted still.
    Thread.Sleep(TimeSpan.FromSeconds(length * float step / 13.0))
    let at = now ()
    let start = DateTime.Now
    let waited = ref 0.0
    let backAt = ref start

    NewMusic.during maker (fun () ->
        waited.Value <- (DateTime.Now - start).TotalSeconds
        // The turn: the next clip waits until the memory is back, and we see when that is.
        task {
            while (now ()).MiB > before + Illustrate.freedMargin && (DateTime.Now - start).TotalSeconds < 40.0 do
                do! Task.Delay 50

            backAt.Value <- DateTime.Now
        })
    |> _.GetAwaiter().GetResult()

    printfn
        "  %.1f s in (%d MiB, GPU %d%%): the turn began after %.2f s, the memory was back after %.1f s, peak %d"
        (length * float step / 13.0)
        at.MiB
        at.Busy
        waited.Value
        (backAt.Value - start).TotalSeconds
        (since start |> List.map _.MiB |> List.max)

    if over.IsCancellationRequested then
        finish 1

// The last one is wanted still: let it be made.
Thread.Sleep(TimeSpan.FromSeconds(length + 15.0))

printfn "4. A picture straight after a clip, and one with none before it"

let after, without =
    [ for _ in 1..3 do
          let outcome, _, _ = measured (fun () -> compose MusicMoods.Calm ignore over.Token |> wait)
          printfn "  clip: %A" outcome
          let after = picture ()
          after, picture () ]
    |> List.unzip

printfn "  after a clip %.1f s, without %.1f s (means of three)" (List.average after) (List.average without)
printfn "The highest reading of all: %d MiB" (readings |> Seq.map _.MiB |> Seq.max)

File.WriteAllLines(
    Path.Combine(folder, "readings.csv"),
    readings |> Seq.map (fun one -> $"{one.At:O},{one.MiB},{one.Busy}")
)

finish 0
