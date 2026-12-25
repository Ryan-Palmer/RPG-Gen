// #486 offline (no model): the clues in the DM's notebook that wait (their secret open and not parked), by holder; and how often
// a person or a thing that could give one was lost while it waited. Counts only, by world. Saved eval stories.
// Usage: dotnet build src/RPGGen.Eval -o .run/heal-build ; bash spikes/heal-486/run.sh .run/heal-build count.fsx
open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> not story.IsEmpty && story.Head.Number = 0 && story.Length > 6)
    |> Array.sortByDescending _.Length
    |> Array.distinctBy (fun story -> story |> List.truncate 3 |> List.map _.Narration)

let lost (world: World) (site: ClueSite) =
    match site with
    | WithPerson id ->
        match World.tryCharacter id world with
        | None -> Some "no longer in the world"
        | Some who when who.Life = Dead -> Some "dead"
        | Some who when who.Attitude = Hostile -> Some "hostile"
        | Some who when who.Tags.Contains "fled" -> Some "fled"
        | Some _ -> None
    | OnThing id ->
        match World.tryItem id world with
        | None -> Some "thing gone"
        | Some item when item.Tags.Contains "destroyed" -> Some "thing destroyed"
        | Some _ -> None
    | AtPlace _
    | Anywhere _ -> None

let waiting (world: World) =
    let parked = World.parked world

    [ for secret in Notebook.openSecrets parked world.Notebook do
          for clue in secret.Clues do
              if clue.FoundOn.IsNone then
                  (secret.Truth, clue.Text), clue.Site ]

let counted =
    stories
    |> Array.Parallel.map (fun story ->
        let worlds = Pacing.worldsOf story
        let start = worlds.Head
        let all = worlds |> List.collect waiting |> List.distinctBy fst
        let carried = all |> List.filter (fun (_, site) -> site.IsWithPerson || site.IsOnThing)

        let losses =
            List.pairwise worlds
            |> List.collect (fun (before, after) ->
                let was = waiting before |> Map.ofList

                [ for key, site in waiting after do
                      match was.TryFind key with
                      | Some held when held = site && (lost before site).IsNone -> yield! Option.toList (lost after site)
                      | _ -> () ])

        // A holder who was never any use: hostile or dead from the first page that the clue was there.
        let born =
            carried |> List.filter (fun (key, site) -> worlds |> List.tryFind (fun world -> waiting world |> List.exists (fst >> (=) key)) |> Option.exists (fun world -> (lost world site).IsSome))

        $"{start.Bible.Title}", all.Length, carried.Length, losses, born.Length)

printfn "%d stories; notebook clues that waited %d; held by a person or a thing %d, in %d stories" stories.Length (counted |> Array.sumBy (fun (_, all, _, _, _) -> all)) (counted |> Array.sumBy (fun (_, _, carried, _, _) -> carried)) (counted |> Array.filter (fun (_, _, carried, _, _) -> carried > 0) |> Array.length)
printfn "holder already lost when the clue was written: %d" (counted |> Array.sumBy (fun (_, _, _, _, born) -> born))
printfn "holder lost while the clue waited: %A, in %d stories" (counted |> Seq.collect (fun (_, _, _, losses, _) -> losses) |> Seq.countBy id |> List.ofSeq) (counted |> Array.filter (fun (_, _, _, losses, _) -> not losses.IsEmpty) |> Array.length)

for title, group in counted |> Array.groupBy (fun (title, _, _, _, _) -> title) do
    printfn "  %4d stories, %3d with a loss  %s" group.Length (group |> Array.filter (fun (_, _, _, losses, _) -> not losses.IsEmpty) |> Array.length) title
