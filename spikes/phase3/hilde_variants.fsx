// #112: Hilde's portrait with four rewordings of her Visual, two seeds each (the seeds of today's greyhollow-descent and
// greyhollow-trouble portraits, so each column compares like with like), through the app's own portraitPrompt, graph and
// ComfyUI client. Needs ComfyUI on 8188. Run from spikes/ after a build: dotnet fsi phase3/hilde_variants.fsx <out folder>
// A file called `stop` in the out folder ends the run after the current picture.
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore

let gear = "battered plate-and-mail, a warhammer, a round shield bearing an anvil"

let variants =
    [ "1-jaw-braids",
      $"stocky dwarf woman with a woman's face, bare lip and chin, two thin auburn braids hanging from her jaw, {gear}"
      "2-sideburn-braids", $"stocky dwarf woman with a smooth-cheeked woman's face, braided auburn sideburns, {gear}"
      "3-no-beard-words", $"stocky dwarf woman with long auburn hair in two thick braids, {gear}"
      "4-braided-crown",
      $"stocky dwarf woman with a round rosy-cheeked face and full lips, auburn hair coiled in a braided crown, two long plaits over her shoulders, {gear}" ]

let pages =
    match Images.readSet (Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "images", "dev.jsonl")) with
    | Ok stories ->
        stories
        |> List.pick (fun (scenario, _, pages) -> if scenario = "greyhollow-descent" then Some pages else None)
    | Error error -> failwith error

let world = Evolve.fold Evolve.empty pages.Head.Events
let hilde = world.Characters[CharacterId "hilde"]
let style = Illustrate.styleFor None world.Bible

let gpuUsed () =
    let start = ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits")
    start.RedirectStandardOutput <- true
    use query = Process.Start start
    int (query.StandardOutput.ReadToEnd().Trim())

let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
let client = Comfy.client http Comfy.defaults

let jobs =
    [ for story in [ "greyhollow-descent"; "greyhollow-trouble" ] do
          for name, visual in variants -> story, name, visual ]

let rec draw (jobs: (string * string * string) list) =
    match jobs with
    | [] -> printfn "done"
    | _ when File.Exists(Path.Combine(out, "stop")) -> printfn "stopped on request, %d not drawn" jobs.Length
    | (story, name, visual) :: rest ->
        let width, height = Illustrate.portraitSize

        let picture: Illustrate.Picture =
            { Prompt = Illustrate.portraitPrompt style { hilde with Visual = visual }
              Seed = Illustrate.portraitSeed story hilde.Id
              Width = width
              Height = height
              References = [] }

        // nvidia-smi every second while ComfyUI draws: the peak, not only what is left afterwards.
        let drawing =
            Comfy.run client (Illustrate.graph picture) CancellationToken.None |> Async.AwaitTask |> Async.StartAsTask

        let rec watch peak =
            let peak = max peak (gpuUsed ())
            if drawing.Wait 1000 then peak else watch peak

        let peak = watch 0

        match drawing.Result with
        | Error error -> printfn "%s %s: %s" story name error
        | Ok made ->
            File.WriteAllBytes(Path.Combine(out, $"{name}--{story}.png"), made.Bytes)
            File.WriteAllText(Path.Combine(out, $"{name}--{story}.txt"), picture.Prompt)
            printfn "%s %s: %.1f s, peak %d MiB" story name made.Seconds peak

            // 30.5 GB, as dev.ps1 counts it.
            if peak > 30500 then
                printfn "over 30.5 GB, stopping: %d not drawn" rest.Length
            else
                draw rest

draw jobs
