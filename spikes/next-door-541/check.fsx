// #541: the named-target check (#132) with and without its new line, on the Interpreter's own answer of every saved page that keeps one
// (since 20 December), round pages too. No model.
//   dotnet fsi spikes/next-door-541/check.fsx
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let compared =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261219")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.choose (fun turn ->
        turn.Page.Interpreted
        |> Option.map (fun trace ->
            let view = Interpret.view turn.Before turn.Earlier
            let old = Targets.refuseAbsent view.Seen.World view.Slice turn.Page.Input trace.Answer
            (turn.Run, turn.Story, turn.Page.Number), old <> Interpret.refuseAbsent view turn.Page.Input trace.Answer))
    |> List.ofSeq

let differ = compared |> List.filter snd
printfn $"{compared.Length} pages with the Interpreter's answer; {differ.Length} differ"
for at, _ in differ do printfn $"  %A{at}"
