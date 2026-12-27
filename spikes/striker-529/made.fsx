// #529: who made these creatures Indifferent: the storyteller's first answer, the refusal, the final answer. No model.
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
let watch = [ "20261225-014425-400-head2","fight-23/1",11,"The Brine-Stained Brute"; "20261225-014501-400-new2","fight-23/1",11,"The Brine-Stained Brute"; "20261225-152554-rehearsal-greyhollow","greyhollow-long/1",13,"Iron Scavenger"
              "20261212-162417-nb-smoke","greyhollow-passive/1",14,"Rusted Sentinel"; "20261218-161907-arc-fix-smoke","compass-long/1",10,"The Brine-Stained Brute"; "20261225-123110-509-play-new","foe-21/1",7,"Syndicate Enforcer"
              "20261224-081847-398-l-new-a2","act-compass-1/2",5,"Silt's Men"; "20261224-395b-seen-head","R06/1",14,"The Dockside Scavengers"; "20261225-035703-339b-clocks-s3","compass-long/3",3,"The Silt-Walkers"
              "20261225-191404-435-last-greyhollow-1","greyhollow-long/1",24,"The Iron Sentry"; "20261224-210007-317-dangers-head","foe-19/1",15,"Dockworkers"; "20261212-205009-rc-long-new","bell-long/2",5,"Debt Collector"; "20261212-231823-r2-head-b","greyhollow-passive/2",10,"Dreg-Shambler" ]
for run, name, number, foe in watch do
    let folder = "I:/Repos/RPGGen/evals/runs/" + run
    let folder = if Directory.Exists folder then folder else Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", run + "*") |> Array.tryHead |> Option.defaultValue folder
    match RPGGen.Eval.StoryJudge.readStories folder with
    | Error e -> printfn $"{e}"
    | Ok stories ->
        for story in stories do
            if $"{story.Scenario}/{story.Seed}" = name then
                printfn $"\n## {Path.GetFileName folder} {name} {foe} (blow p{number})"
                for page in story.Pages |> List.filter (fun page -> page.Number <= number) do
                    let about (op: Op) = match op with CreateCharacter draft -> draft.Name = foe | SetAttitude(who, _) -> (sprintf "%A" who).ToLower().Contains(foe.ToLower().Split(' ') |> Array.last) | _ -> false
                    let show label ops = for op in ops |> List.filter about do (match op with CreateCharacter d -> printfn $"  p{page.Number} {label}: make {d.Name} {d.Attitude} {d.StatBlock}" | other -> printfn $"  p{page.Number} {label}: %A{other}")
                    show "first" (page.FirstOps |> Option.defaultValue [])
                    show "final" page.Requested
                    for no in (page.Rejected @ (page.FirstRejected |> Option.defaultValue [])) do if about no.Op then printfn $"  p{page.Number} REJECTED {no.Errors}"
                    for event in Evolve.pageEvents page do
                        match event with
                        | CharacterCreated who when who.Name = foe -> printfn $"  p{page.Number} EVENT made {who.Attitude} {who.StatBlock} repaired={page.Repaired}"
                        | _ -> ()
                    let nets = page.Timings |> Map.filter (fun key value -> key.StartsWith "hostile" && value > 0.0)
                    if not nets.IsEmpty then printfn $"  p{page.Number} %A{Map.toList nets}"
