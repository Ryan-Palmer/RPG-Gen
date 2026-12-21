// #255 offline: on how many saved turn pages does a told line (lore, fact, quest, promise reason) newly drop because it
// names a person the world hides by tag that is not arc-made (PlayersView.namesHidden)? No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/hidden-names-255/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let private newlyHidden (seen: PlayersView.Seen) =
    seen.World.Characters.Values
    |> Seq.filter (fun character ->
        character.Tags.Contains "hidden"
        && not (seen.ArcMade.Contains(EntityRef.Character character.Id))
        && not (PlayersView.showsCharacter seen character.Id))
    |> Seq.map _.Name
    |> Seq.toList

let private replay (folder: string) =
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error _ -> 0, 0
    | Ok stories ->
        let rows =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let after = Evolve.fold (Evolve.ofPages before) page.Events
                          let seen = PlayersView.seenOn before page.Events "" after
                          let names = newlyHidden seen

                          let texts =
                              [ yield! seen.World.Lore
                                for KeyValue(key, value) in seen.World.Facts do
                                    yield $"{key} {value}"
                                for quest in seen.World.Quests.Values do
                                    yield $"{quest.Title}. {quest.Goal}"
                                    yield! quest.Notes
                                for promise in Promises.opened seen.World do
                                    yield promise.For ]

                          if
                              texts
                              |> List.exists (fun text ->
                                  names |> List.exists (fun name -> PlayersView.named name text))
                          then
                              yield $"{scenario}/{seed} p{page.Number}" ]

        let turns =
            stories
            |> List.sumBy (fun (_, _, pages) ->
                pages
                |> List.indexed
                |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
                |> List.length)

        turns, rows.Length

let results = fsi.CommandLineArgs |> Array.skip 1 |> Array.map replay
printfn "turn pages %d, pages with a newly dropped line %d" (results |> Array.sumBy fst) (results |> Array.sumBy snd)
