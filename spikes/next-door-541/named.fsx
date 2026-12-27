// #541: blows that the named-target check (#132) refuses before the second rule sees them, at a foe that a page made next door: the
// Interpreter's own answer aims at it, the page's action says that nobody of that name is here. No model. Pages keep the answer since 20 December.
//   dotnet fsi spikes/next-door-541/named.fsx <out.json>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261219")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns

let found =
    turns
    |> Seq.collect (fun turn ->
        match turn.Page.Interpreted with
        | Some trace when turn.Page.Round.IsNone ->
            trace.Answer
            |> List.filter (fun answer -> answer.Kind.IsAttack)
            |> List.filter (fun answer ->
                turn.Page.Actions |> List.exists (fun action -> action.Actor = answer.Actor && action.Intent = answer.Intent && action.Kind.IsImpossible))
            |> List.choose (fun answer ->
                match answer.Kind, Combat.drawnIn 1UL turn.Page.Number turn.Earlier turn.Before [ answer ] with
                | Attack(target, _), _ :: _ ->
                    let now = Interpret.answerChecks turn.Before (Interpret.view turn.Before turn.Earlier) turn.Page.Input trace.Answer
                    let passes = now |> List.exists (fun action -> action.Intent = answer.Intent && action.Kind.IsAttack)
                    let why = turn.Page.Actions |> List.tryPick (fun action -> match action.Kind with Impossible reason when action.Intent = answer.Intent -> Some reason | _ -> None)
                    Some {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Foe = turn.Before.Characters[target].Name; Why = why; Passes = passes; Input = turn.Page.Input
                            Earlier = turn.Earlier |> List.tryItem (turn.Earlier.Length - 2) |> Option.map _.Narration |> Option.defaultValue ""
                            Before = (List.last turn.Earlier).Narration; Beat = turn.Page.Beat; Told = turn.Page.Narration |}
                | _ -> None)
        | _ -> [])
    |> Seq.distinctBy (fun one -> one.Foe, one.Input, one.Before, one.Told)
    |> List.ofSeq

printfn $"{found.Length} blows in {found |> List.distinctBy (fun one -> one.Run, one.Story) |> List.length} stories"
for one in found do printfn $"{one.Run} {one.Story} p{one.Page} {one.Foe}: {one.Why}; let through by this build: {one.Passes}"
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize found)
