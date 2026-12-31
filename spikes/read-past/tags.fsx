// What clings to people and things that a next book finds (no model).
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let books =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.map (fun ((scenario, seed), saved) -> $"{Path.GetFileName run} {scenario}/{seed}", saved |> List.map _.Page |> List.sortBy _.Number)
            |> List.filter (fun (_, pages) -> pages.Length >= 8 && pages.Head.Number = 0)
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)
    |> Array.Parallel.choose (fun (name, pages) ->
        try
            let world = Evolve.ofPages pages
            if world.Combat.IsSome || world.Arc.IsNone then None else
            let last = List.last pages
            let closed = List.truncate (pages.Length - 1) pages @ [ { last with Arced = Some((last.Arced |> Option.defaultValue []) @ [ BookClosed last.Number ]) } ]
            Sequel.ofBook "Copy" closed |> Result.toOption |> Option.map (fun sequel -> name, world, sequel.World)
        with _ -> None)
printfn "%d books" books.Length
let count what (found: (World -> string seq)) = 
    printfn "== %s" what
    books |> Array.collect (fun (_, _, next) -> found next |> Seq.distinct |> Seq.toArray) |> Array.countBy id |> Array.sortByDescending snd |> Array.truncate 45 |> Array.map (fun (tag, n) -> $"{tag} {n}") |> String.concat ", " |> printfn "%s"
count "party tags" (fun world -> world.Party |> Seq.collect (fun id -> world.Characters[id].Tags))
count "others' tags" (fun world -> world.Characters.Values |> Seq.filter (fun who -> not (List.contains who.Id world.Party)) |> Seq.collect _.Tags)
count "item tags" (fun world -> world.Items.Values |> Seq.collect _.Tags)
printfn "== waiting %d, bribed %d, refused %d" (books |> Array.filter (fun (_, world, _) -> not world.Waiting.IsEmpty) |> _.Length) (books |> Array.filter (fun (_, world, _) -> not world.Bribed.IsEmpty) |> _.Length) (books |> Array.filter (fun (_, world, _) -> not world.Refusals.IsEmpty) |> _.Length)
printfn "== thrown and not yet picked up"
for name, world, _ in books do
    for KeyValue(item, left) in world.Lying do printfn "  %s %A %b" name item left.IsThrown
printfn "== party members who cannot act in the next book"
for name, _, next in books do
    for id in next.Party do
        if not (Sheet.canAct next.Characters[id]) then printfn "  %s %A %A" name id next.Characters[id].Tags
let lost isParty =
    books |> Array.filter (fun (_, world, next) ->
        next.Characters.Values |> Seq.exists (fun who ->
            List.contains who.Id next.Party = isParty && not (Set.isEmpty (world.Characters[who.Id].Tags - who.Tags - set [ "hidden" ])))) |> _.Length
printfn "== books whose party has a page's tag no more %d, books where somebody else has %d" (lost true) (lost false)
