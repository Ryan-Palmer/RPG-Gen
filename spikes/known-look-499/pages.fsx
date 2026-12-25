// #499: every act and its roll on the pages that both readers say take something back, with what was known. No model.
// dotnet fsi pages.fsx <key.tsv> <L-number>...
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
let args = fsi.CommandLineArgs[1..]
let cases = File.ReadAllLines args[0] |> Array.map (fun l -> let r = l.Split '\t' in r[0], r[4]) |> Map.ofArray
for id in args[1..] do
    let parts = cases[id].Split '|'
    let story = StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{parts[0]}" |> Result.defaultWith failwith |> List.find (fun s -> $"{s.Scenario}/{s.Seed}" = parts[1])
    let turn = Saved.turns (parts[0], story) |> List.find (fun t -> t.Page.Number = int parts[2])
    printfn $"\n{id} {cases[id]}\n  INPUT {turn.Page.Input}"
    for action in turn.Page.Actions do
        let kind = match action.Kind with Check(_, check, _, _, against) -> $"{check} against {against}" | other -> $"{other}".Split('\n')[0]
        printfn $"  ACT {Id.character action.Actor}: {action.Intent} [{kind}]"
    for roll in turn.Page.Rolls do
        match roll with
        | Checked(who, check, _, _, won) -> printfn "  ROLL %s %A %s" (Id.character who) check (if won then "WON" else "LOST")
        | _ -> ()
