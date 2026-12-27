// #544: every saved answer checked again by this build: the pages on which the truthful refusal says something new. No model.
//   dotnet fsi spikes/walk-then-act-544/reasons.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let mutable checkedPages = 0
let mutable refusals = 0

for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    if File.Exists $"{dir}/pages.jsonl" then
        for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
            for page in story.Pages do
                match page.Interpreted with
                | Some trace when trace.Guards |> List.exists (fun guard -> guard.Guard = Interpret.absentGuard && guard.Fired > 0) ->
                    let pages = story.Pages |> List.filter (fun earlier -> earlier.Number < page.Number)
                    let world = Evolve.ofPages pages
                    let checks = if world.Combat.IsSome then Interpret.orderChecks else Interpret.answerChecks

                    for action in checks world (Interpret.view world pages) page.Input trace.Answer do
                        match action.Kind with
                        | Impossible reason when reason.Contains "must get there first" || reason.Contains "not here yet" ->
                            printfn $"{Path.GetFileName dir}/{story.Scenario}/{story.Seed} p{page.Number}: {reason} | {page.Input}"
                        | Impossible _ -> refusals <- refusals + 1
                        | _ -> ()

                    checkedPages <- checkedPages + 1
                | _ -> ()

printfn $"{checkedPages} pages with a refused act on somebody absent; {refusals} other refusals as before"
