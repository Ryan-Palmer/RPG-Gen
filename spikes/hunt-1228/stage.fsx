// Writes a stage of the hunt of 28 December as a scenario set, and plays it (GPU) unless "write" follows. Run it from the repo's root.
//   dotnet fsi spikes/hunt-1228/stage.fsx <stage> <lines.json> [write]
//   lines.json: { story: { "opening", "setup"?, "script", "from"?: [run, scenario, seed, page] } }
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let stage, lines = fsi.CommandLineArgs[1], (JsonNode.Parse(File.ReadAllText fsi.CommandLineArgs[2])).AsObject()
let folder = $"evals/scenarios/hunt-1228-{stage}"
Directory.CreateDirectory folder |> ignore
let options = JsonSerializerOptions(WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

for story in lines do
    let scenario = story.Value.DeepClone().AsObject()

    match scenario["from"] with
    | null -> ()
    | from ->
        let start = JsonObject()
        [ "Run", 0; "Scenario", 1; "Seed", 2; "Page", 3 ] |> List.iter (fun (name, index) -> start[name] <- from[index].DeepClone())
        scenario["from"] <- start

    File.WriteAllText($"{folder}/{story.Key}.json", scenario.ToJsonString options)

if Array.tryItem 3 fsi.CommandLineArgs <> Some "write" then
    let watch = Stopwatch.StartNew()
    let play = ProcessStartInfo(Path.GetFullPath ".run/s-hunt3/RPGGen.Eval.exe", $"run hunt-1228-{stage} --seeds 1 --label hunt3-{stage}", RedirectStandardOutput = true)
    use playing = Process.Start play
    File.WriteAllText($".run/hunt3-{stage}.log", playing.StandardOutput.ReadToEnd())
    playing.WaitForExit()
    printfn "exit %d minutes %.2f" playing.ExitCode watch.Elapsed.TotalMinutes
