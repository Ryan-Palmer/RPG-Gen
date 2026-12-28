// A thrown weapon (#535), or a thing a person took up (#565), that the answer of the same page makes again; and what
// `Throws.dropMoved` does now with the answer. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"
let pages =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect (fun (run, story) ->
        story.Pages |> List.indexed |> List.filter (fun (i, p) -> i > 0 && i = p.Number) |> List.map (fun (i, p) -> run, story, i, p))
    |> Seq.distinctBy (fun (_, _, _, page) -> page.Input, page.Narration)
    |> Array.ofSeq
let made (page: Page) = page.Events |> List.choose (function ItemCreated item -> Some item | _ -> None)
let thrown = pages |> Array.filter (fun (_, _, _, p) -> p.Events |> List.exists _.IsWeaponThrown)
printfn "pages %d, with a thrown weapon %d" pages.Length thrown.Length
for run, story, n, page in thrown do
    let world = Evolve.ofPages (List.truncate n story.Pages)
    let flung = page.Events |> List.choose (function WeaponThrown id -> world.Items.TryFind id | _ -> None)
    if made page |> List.exists (fun item -> flung |> List.exists (fun other -> other.Kind = item.Kind)) then
        // The world as the answer is applied: up to the last mark of a throw.
        let last = page.Events |> List.findIndexBack _.IsWeaponThrown
        let _, again, _ = Throws.dropMoved (Evolve.fold world (List.truncate (last + 1) page.Events)) page.Requested
        printfn "  made twice: %s %s/%d p%d round %A; dropped now %d" run story.Scenario story.Seed n page.Round again.Length
let took = pages |> Array.filter (fun (_, _, _, p) -> p.Events |> List.exists (function TookUp(_, OwnThing.Thing _) -> true | _ -> false))
printfn "with a thing taken up %d" took.Length
for run, story, n, page in took do
    let ids = page.Events |> List.choose (function TookUp(_, OwnThing.Thing id) -> Some id | _ -> None)
    let items = made page
    for item in items |> List.filter (fun item -> List.contains item.Id ids) do
        if items |> List.exists (fun other -> other.Id <> item.Id && other.Name = item.Name) then
            printfn "  made twice: %s %s/%d p%d %s" run story.Scenario story.Seed n item.Name
