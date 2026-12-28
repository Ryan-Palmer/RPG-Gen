// #565: what `Arms.dropMade` leaves out of the saved rounds' answers. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let rounds =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.collect (fun (run, story) ->
        story.Pages |> List.indexed |> List.filter (fun (i, p) -> i > 0 && i = p.Number && p.Round.IsSome) |> List.map (fun (i, p) -> run, story, i, p))
    |> Seq.distinctBy (fun (_, _, _, page) -> page.Input, page.Narration)
    |> Array.ofSeq
let asks = rounds |> Array.sumBy (fun (_, _, _, page) -> page.Requested |> List.filter _.IsCreateItem |> List.length)
printfn "%d different rounds, %d things asked for" rounds.Length asks
for run, story, n, page in rounds do
    let world = Evolve.ofPages (List.truncate n story.Pages)
    // Code's own events of the round, before the answer's: up to the last thing taken up.
    let mark = page.Events |> List.tryFindIndexBack _.IsTookUp |> Option.map ((+) 1) |> Option.defaultValue 0
    let _, again = Arms.dropMade (Evolve.fold world (List.truncate mark page.Events)) page.Requested
    for op in again do printfn "  %s %s/%d p%d: %A" run story.Scenario story.Seed n op
