// How many saved cases stand behind past.fsx and tags.fsx, each page counted once however many runs replay it (no model).
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption) |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.map (snd >> List.map _.Page >> List.sortBy _.Number)
            |> List.filter (fun pages -> pages.Length >= 8 && pages |> List.mapi (fun at page -> page.Number = at) |> List.forall id)
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (List.map _.Narration)
let copies = stories |> Array.indexed |> Array.filter (fun (at, _) -> at % 6 = 0) |> Array.map snd
let having what test =
    printfn "%s: %d copies; in their last five pages %d" what
        (copies |> Array.filter (List.exists test) |> _.Length)
        (copies |> Array.filter (List.rev >> List.truncate 5 >> List.exists test) |> _.Length)
printfn "%d copies" copies.Length
having "deals" (fun page -> page.Counter |> Option.exists (List.isEmpty >> not))
having "asides" (fun page -> page.Asides |> Option.exists (List.isEmpty >> not))
having "chronicle" _.Chronicle.IsSome
having "plot step" _.Plotted.IsSome
having "arc events" _.Arced.IsSome
// For each book: what it holds at the end, with the page that brought it about.
let found =
    stories |> Array.Parallel.collect (fun pages ->
        try
            let world = Evolve.ofPages pages
            if world.Combat.IsSome || world.Arc.IsNone || World.partyDead world then [||] else
            let since test = pages |> List.tryFindBack (Evolve.pageEvents >> List.exists test) |> Option.map _.Narration |> Option.defaultValue ""
            [| yield "books", (List.last pages).Narration
               for who in world.Characters.Values do
                   for tag in who.Tags do
                       if tag <> "hidden" then
                           let made = since ((=) (TagSet(Character who.Id, tag)))
                           if List.contains who.Id world.Party then yield "a hero's tag", made
                           elif who.Attitude <> Hostile then yield "another's tag", made
                   match who.FightsWith with
                   | Some(OwnThing.Thing id) when (PlayersView.unrevealed pages "" world).Contains(Item id) && not (who.Equipped.Contains id) -> yield "own thing unnamed", since ((=) (TookUp(who.Id, OwnThing.Thing id)))
                   | _ -> ()
               for item in world.Items.Values do
                   for tag in [ "wet"; "lit" ] do
                       if item.Tags.Contains tag then yield $"thing {tag}", since ((=) (TagSet(Item item.Id, tag)))
               for KeyValue(foe, _) in world.Bribed do yield "paid robbers", since _.IsRansomPaid
               for KeyValue(who, _) in world.Waiting do yield "waiting", since _.IsWaitSet |]
        with _ -> [||])
found |> Array.distinct |> Array.countBy fst |> Array.iter (fun (what, n) -> printfn "%s: %d pages" what n)
