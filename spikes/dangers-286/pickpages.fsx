// #286: the threat question's items, picked by code from saved stand-offs (standoffs.fsx's rule; no arc person, no safe
// place). One stand-off a story, one page of it (the page moves along with the story's place in the list, so not always
// the first). Stories since 18 Dec are dealt in turn to the gate and to part B's cases; earlier ones are for tuning.
// Usage: dotnet fsi spikes/dangers-286/pickpages.fsx <out folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]

let picked =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && not (folder.Contains "-223-" || folder.Contains "crashed"))
    |> Array.sort
    |> Array.Parallel.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> [||]
        | Ok set ->
            [| for name, seed, pages in set do
                   if pages.Length > 10 && pages |> List.exists _.Plotted.IsSome then
                       let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

                       // After the page: the foe is with the party, as the plot step would see it.
                       let hits =
                           List.zip pages worlds
                           |> List.choose (fun (page, now) ->
                               let arc =
                                   now.Arc
                                   |> Option.map (fun arc -> arc.Cast |> List.choose StoryArc.entityOf |> Set.ofList)
                                   |> Option.defaultValue Set.empty

                               match Encounter.foesAt now now.PartyLocation with
                               | foe :: _ when
                                   page.Number > 0
                                   && page.Round.IsNone
                                   && now.Combat.IsNone
                                   && not (StoryArc.isSafe now)
                                   && now.Party |> List.exists (fun id -> now.Characters[id].Life = Alive)
                                   && not (arc.Contains(EntityRef.Character foe.Id))
                                   ->
                                   Some(page, foe)
                               | _ -> None)

                       if not hits.IsEmpty then
                           yield Path.GetFileName folder, $"{name}-s{seed}", pages.Length, hits |])

let old, recent = picked |> Array.partition (fun (run, _, _, _) -> run.CompareTo "20261218" < 0)

let item prefix index (run, story, _, hits: (Page * Character) list) =
    let page, foe = hits[index % min 4 hits.Length]

    {| Id = $"{prefix}{index + 1:D2}"
       Story = $"{run}/{story}"
       Page = page.Number
       Foe = foe.Name
       Concept = foe.Concept
       Beat = page.Beat
       Narration = page.Narration |}

let write name items = File.WriteAllText(Path.Combine(out, name), Json.serialize items)
let gate, cases = recent |> Array.indexed |> Array.partition (fun (index, _) -> index % 2 = 0)
write "threat-gate-raw.json" (gate |> Array.map snd |> Array.mapi (item "g"))
// Spread over the runs, not the first 50.
let step = max 1 (old.Length / 50)
write "threat-tune-raw.json" (old |> Array.indexed |> Array.filter (fun (index, _) -> index % step = 0) |> Array.map snd |> Array.truncate 50 |> Array.mapi (item "t"))
write "cases-raw.json" (cases |> Array.map (fun (_, (run, story, length, hits)) -> {| Story = $"{run}/{story}"; Page = (fst hits.Head).Number; Pages = length |}))
printfn "old %d, recent %d: gate %d, cases %d" old.Length recent.Length gate.Length cases.Length
