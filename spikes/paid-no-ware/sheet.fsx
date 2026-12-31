// The four lines of the sheets, each saved answer judged by this build: who has what at the end. No model, so no question is asked.
// Usage: dotnet fsi spikes/paid-no-ware/sheet.fsx <runs folder> <line,line>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, lines = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',' |> Set.ofArray
let short (op: Op) = System.Text.RegularExpressions.Regex.Replace($"%A{op}", @"\s+", " ") |> fun text -> text.Substring(0, min 130 text.Length)

for folder in Directory.GetDirectories(runs, "202612*") |> Array.sort do
    let path = Path.Combine(folder, "outcomes.jsonl")
    if File.Exists path then
        match (try Jsonl.read<MechanicsSheet.Outcome> path with error -> Error error.Message) with
        | Error _ -> ()
        | Ok found ->
            for outcome in found |> Seq.filter (fun one -> lines.Contains one.Id) do
                let start = (MechanicsScenes.scene outcome.Scene).Page
                let world = Evolve.ofPages [ start ]
                for page in outcome.Pages |> List.filter (fun page -> page.Number > 0) do
                    printfn "\n## %s %s r%d right %A" (Path.GetFileName folder) outcome.Id outcome.Repeat outcome.Right
                    printfn "   %A" outcome.Broken
                    printfn "   FIRST"
                    page.FirstOps |> Option.defaultValue [] |> List.iter (short >> printfn "     %s")
                    printfn "   KEPT"
                    page.Requested |> List.iter (short >> printfn "     %s")
                    printfn "   REFUSED"
                    page.Rejected |> List.iter (fun one -> printfn "     %s <- %A" (short one.Op) one.Errors)
