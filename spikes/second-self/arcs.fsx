// For stories with a double of one of the plan's people: which beats need whom, and what became of them. No model.
//   dotnet fsi spikes/second-self/arcs.fsx <pairs.tsv>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
for line in File.ReadAllLines fsi.CommandLineArgs[1] do
    let part = line.Split '\t'
    match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{part[0]}" with
    | Error _ -> ()
    | Ok found ->
        let pages = (found |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = part[1])).Pages
        let last = pages |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        printfn $"\n=== {part[5]} {part[0]} {part[1]} p{part[2]}: {part[3]} for {part[4]}"
        match last.Arc with
        | None -> printfn "no arc"
        | Some arc ->
            for entry in arc.Cast do printfn "  cast %A %s %A bound %A: %s" entry.Key entry.Name entry.Kind entry.Bound entry.Role
            for beat in arc.Beats do printfn "  beat %s" ((sprintf "%A" beat).Replace("\n", " ") |> fun text -> System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " "))
