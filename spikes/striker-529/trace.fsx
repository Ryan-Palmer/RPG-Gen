// #529, second count: how each creature of the 28 blows came to be as the log has it. No model.
//   dotnet fsi spikes/striker-529/trace.fsx <cases.json: N, Run, Story, Page>
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let cases = [ for one in (JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])).RootElement.EnumerateArray() -> one.GetProperty("N").GetInt32(), one.GetProperty("Run").GetString(), one.GetProperty("Story").GetString(), one.GetProperty("Page").GetInt32() ]
let runs = cases |> List.groupBy (fun (_, run, _, _) -> run)
for run, group in runs do
    match RPGGen.Eval.StoryJudge.readStories ("I:/Repos/RPGGen/evals/runs/" + run) with
    | Error e -> printfn $"{e}"
    | Ok stories ->
        for n, _, name, number in group do
            for story in stories do
                let turns = Saved.turns (run, story) |> Seq.toList
                match turns |> List.tryFind (fun turn -> turn.Story = name && turn.Page.Number = number) with
                | None -> ()
                | Some turn ->
                    printfn $"\n## {n} {run} {name} p{number}; party at {Id.location turn.Before.PartyLocation}"
                    let name id = turn.After.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)
                    let party id = List.contains id turn.After.Party
                    for page in turn.Earlier @ [ turn.Page ] do
                        if page.Number > 0 then
                            let told =
                                Evolve.pageEvents page
                                |> List.choose (function
                                    | CharacterCreated who -> Some $"made {who.Name} {who.Attitude} block={who.StatBlock} at {Id.location who.Location}"
                                    | AttitudeChanged(who, to') -> Some $"{name who} becomes {to'}"
                                    | CharacterMoved(who, at) when not (party who) -> Some $"{name who} moves to {Id.location at}"
                                    | PartyMoved(at, _) -> Some $"PARTY to {Id.location at}"
                                    | LifeChanged(who, life) when not (party who) -> Some $"{name who} {life}"
                                    | FightBegan _ -> Some "FIGHT"
                                    | CombatantLeft(who, how) -> Some $"{name who} left {how}"
                                    | event when event.IsFightEnded -> Some "FIGHT ENDS"
                                    | _ -> None)
                            let demoted = page.Timings.TryFind "hostiledemoted" |> Option.defaultValue 0.0
                            let refusedAttitude = page.Rejected |> List.filter (fun no -> no.Op.IsSetAttitude) |> List.map (fun no -> $"{no.Op} {no.Errors}")
                            if not told.IsEmpty || demoted > 0.0 || not refusedAttitude.IsEmpty then
                                let all = String.concat "; " told
                                printfn $"  p{page.Number} r={page.Round} demoted={demoted} {all} {refusedAttitude}"
