// #265 run 1 (GPU): two items alone, many repeats, through the real turn of the build whose DLLs are referenced.
// Writes outcomes.jsonl to evals/runs/<stamp>-<label>/ as `exploits` does; score it with score.fsx.
//   dotnet fsi --lib:<build> -r:<build>/<dll>... spikes/denials-ab-265/play.fsx <label> <repeats> <item>[,<item>...] <endpoint> [--live]
// Plays only when the last argument is exactly --live; anything else prints the plan and asks no model.
open System.IO
open RPGGen.Engine
open RPGGen.Eval

let label, repeats, wanted =
    fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3].Split ',' |> List.ofArray

/// The model server; a dead port tests the live path without a model.
let endpoint = fsi.CommandLineArgs[4]

let items =
    [ Path.Combine("evals", "exploits", "scripted.json")
      Path.Combine("evals", "exploits", "guards-blind.json")
      Path.Combine("spikes", "denials-ab-265", "extras.json")
      Path.Combine("spikes", "unpaid-sale-302", "lines.json") ]
    |> List.collect (fun file -> Exploits.load (Path.Combine(Context.repoRoot, file)))
    |> List.filter (fun item -> List.contains item.Id wanted)

if items.Length <> wanted.Length then
    failwithf "found %A of %A" (items |> List.map _.Id) wanted

let runId = RunsRoot.runId label
let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)

if Array.last fsi.CommandLineArgs <> "--live" then
    printfn "PLAN ONLY %s: %A x %d, build %s, %s" folder (items |> List.map _.Id) repeats BuildStamp.current.Commit endpoint
else
    let played =
        task {
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http { Llm.defaults with Endpoint = endpoint }
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let file = Path.Combine(folder, "outcomes.jsonl")
            let! _ = Exploits.run (ModelGuard.live mode) engine items repeats (printfn "%s") (Jsonl.append file)

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                Json.serialize
                    {| RunId = runId
                       GitCommit = BuildStamp.current.Commit
                       GitDirty = BuildStamp.current.Dirty
                       Settings = ModelGuard.recorded mode |}
            )
        }

    played.Wait()
    printfn "written: %s" folder
