// #555, #430: pages where the party gains just the pay of a job that they were told of and never took. No model.
//   dotnet fsi spikes/coin-555/offers.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder > "20261224")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq
let told (turn: Saved.Turn) =
    turn.Before.Hooks |> List.filter (fun hook -> hook.Holder.IsContactPerson && hook.Taken.IsNone && hook.Place |> Option.exists _.Told)

for turn in turns do
    let gains = Evolve.pageEvents turn.Page |> List.sumBy (function GoldChanged(who, gold) when gold > 0 && List.contains who turn.Before.Party -> gold | _ -> 0)
    for hook in told turn do
        match hook.Holder with
        | ContactPerson who ->
            let sum = SideQuests.gold turn.Before hook.Pay
            if gains > 0 then
                let here = World.present turn.After |> List.exists (fun person -> person.Id = who)
                printfn "%s %s p%d | gains %d, job pays %d%s | asker %s %s | %s" turn.Run turn.Story turn.Page.Number gains sum (if gains = sum then " SAME" else "") (Id.character who) (if here then "here" else "AWAY") turn.Page.Input
        | _ -> ()
printfn "%d pages; %d times a job told and not taken stands" turns.Length (turns |> List.sumBy (told >> List.length))
