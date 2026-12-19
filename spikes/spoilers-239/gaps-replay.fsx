// #239 review gaps, offline: on how many saved turn pages each new players'-view rule changes the Narrator's request.
// No model. For each turn page, with the pages before it and the world after it (as Pipeline.narrationRequest):
//  - lore: a line of lore, a fact or a quest (title, goal or a note) dropped for naming an unknown place or an unshown
//    arc-made thing (PlayersView.namesHidden), in the world or among the page's events;
//  - held: an item the old rule showed (not hidden, not lying in an unknown place) that the new one does not (held by
//    someone unshown, or inside something unshown);
//  - used: a hidden way out of the party's place shown because the party has gone by it;
//  - entered: a place the page's own events entered that the old rule counted unknown.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/spoilers-239/gaps-replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let oldShowsItem (seen: PlayersView.Seen) (id: ItemId) =
    match seen.World.Items.TryFind id with
    | Some item ->
        not (item.Tags.Contains "hidden")
        && match item.Holder with
           | InLocation place -> not (seen.Unknown.Contains place)
           | _ -> true
    | None -> false

let replay (folder: string) =
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        let rows =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before
                          let after = Evolve.fold world page.Events
                          let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
                          let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
                          let seen = PlayersView.seenOn before page.Events writing after
                          let oldSeen = PlayersView.seen before writing after
                          let where = $"{scenario}/{seed} p{page.Number}"
                          let world' = seen.World

                          let toldTexts =
                              [ yield! world'.Lore
                                for KeyValue(key, value) in world'.Facts do
                                    $"{key} {value}"
                                for quest in world'.Quests.Values do
                                    $"{quest.Title}. {quest.Goal}"
                                    yield! quest.Notes ]

                          for text in toldTexts do
                              if PlayersView.namesHidden seen text then
                                  yield "lore", where, text

                          for item in world'.Items.Values do
                              if oldShowsItem seen item.Id && not (PlayersView.showsItem seen item.Id) then
                                  yield "held", where, item.Name

                          match world'.Locations.TryFind world'.PartyLocation with
                          | Some here ->
                              for way in here.Exits do
                                  if way.Tags.Contains "hidden" && PlayersView.showsExit seen here.Id way then
                                      yield "used", where, way.Label
                          | None -> ()

                          for place in Set.difference oldSeen.Unknown seen.Unknown do
                              yield "entered", where, string place ]

        let turnPages =
            stories
            |> List.sumBy (fun (_, _, pages) ->
                pages
                |> List.indexed
                |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
                |> List.length)

        printfn "\n== %s: %d turn pages" (System.IO.Path.GetFileName folder) turnPages

        for what, where, text in rows do
            printfn "  [%s] %s %s" what where text

        for what in [ "lore"; "held"; "used"; "entered" ] do
            let pagesHit =
                rows
                |> List.filter (fun (kind, _, _) -> kind = what)
                |> List.map (fun (_, where, _) -> where)
                |> List.distinct

            printfn "%s: %d pages" what pagesHit.Length

        printfn "any: %d pages" (rows |> List.map (fun (_, where, _) -> where) |> List.distinct |> List.length)

for run in runs do
    replay run
