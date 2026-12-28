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
    // The world that the answer is judged in: every event before the first thing that the answer made.
    let asked = page.Requested |> List.choose (function CreateItem spec -> Some spec.Description | _ -> None)
    let mark =
        page.Events
        |> List.tryFindIndex (function ItemCreated item -> item.Description <> "" && List.contains item.Description asked | _ -> false)
        |> Option.defaultValue page.Events.Length
    let _, again = Arms.dropMade (Evolve.fold world (List.truncate mark page.Events)) page.Requested
    let isDead = Evolve.fold world (List.truncate mark page.Events)
    for op in again do
        match op with
        | CreateItem { Destination = Destination who } -> printfn "  %s: %A as the answer is judged" who isDead.Characters[CharacterId who].Life
        | _ -> ()
        printfn "  %s %s/%d p%d: %A" run story.Scenario story.Seed n op
