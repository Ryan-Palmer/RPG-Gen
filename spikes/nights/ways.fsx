// Ways that a page measured though the party had walked them before: the minutes of the earlier walks. No model.
//   dotnet fsi spikes/nights/ways.fsx [<stories folder> <story>]
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let walks (pages: Page list) =
    pages
    |> List.scan (fun (world, _) page ->
        let after = Evolve.fold world (Evolve.pageEvents page)
        after, Some(page, world, after)) (Evolve.empty, None)
    |> List.choose snd

let late name (pages: Page list) =
    let walks = walks pages

    [ for page, before, after in walks do
          for event in page.Events do
              match event with
              | WayMeasured way when
                  before.PartyLocation <> after.PartyLocation && way.Joins before.PartyLocation after.PartyLocation
                  ->
                  let earlier =
                      walks
                      |> List.filter (fun (other, from, toward) ->
                          other.Number < page.Number && other.Number > 0
                          && from.PartyLocation <> toward.PartyLocation
                          && way.Joins from.PartyLocation toward.PartyLocation)
                      |> List.map (fun (_, from, toward) -> World.minutes toward.Clock - World.minutes from.Clock)

                  if not earlier.IsEmpty then
                      $"{name} p{page.Number}: {way.Miles} miles {way.Terrain}, walked before in {earlier}"
              | _ -> () ]

match List.ofArray fsi.CommandLineArgs with
| [ _; root; story ] ->
    match Store.load (Store.StoriesRoot root) story with
    | Ok story -> late "story" story.Pages |> List.iter (printfn "%s")
    | Error reason -> failwith reason
| _ ->
    let found =
        Saved.stories "I:/Repos/RPGGen/evals/runs"
        |> Seq.collect (fun (run, story) -> late $"{run} {story.Scenario}/{story.Seed}" story.Pages)
        |> Seq.toList

    found |> List.iter (printfn "%s")
    printfn "%d" found.Length
