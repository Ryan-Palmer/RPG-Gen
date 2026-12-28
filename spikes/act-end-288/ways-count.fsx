/// #288: every won look or question of the saved stories, asked of the built `WayClue.tell`, with the ways it told
/// carried forward. Run it on today's build and on the new one. No model.
/// dotnet fsi spikes/act-end-288/ways-count.fsx <out.tsv>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private out = fsi.CommandLineArgs[1]

let private count (run: string) (story: string) (pages: Page list) =
    pages
    |> List.indexed
    |> List.fold
        (fun (world: World, told: Set<BeatKey>, rows: string list) (number, page) ->
            let before = { world with WaysFound = told }

            let said =
                if number = 0 || page.Round.IsSome || before.Arc.IsNone then
                    None
                else
                    WayClue.tell before (List.truncate number pages) page.Rolls None

            let told', rows' =
                match said with
                | Some(events, words) ->
                    let key =
                        events
                        |> List.pick (function
                            | WayFound(key, _, _) -> Some key
                            | _ -> None)

                    let arc = before.Arc.Value
                    let beat = (StoryArc.tryBeat key arc).Value
                    let place = StoryArc.placeNeed arc.Cast beat
                    let name = place |> Option.map _.Name |> Option.defaultValue "?"

                    let here = StoryArc.placeOf arc beat = Some before.PartyLocation

                    let row =
                        String.concat
                            "\t"
                            [ run; story; string number; string beat.Act; StoryArc.beatKey key; name; string here ]

                    told.Add key, row :: rows
                | None -> told, rows

            // The page's own events, with its own telling left out of what counts as told.
            let after = Evolve.fold world (Evolve.pageEvents page)
            after, told', rows')
        (Evolve.empty, Set.empty, [])
    |> fun (world, _, rows) -> world, List.rev rows

let private results =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              let run = Path.GetFileName folder

              match StoryJudge.readStories folder with
              | Ok stories ->
                  for story in stories do
                      let pages = List.ofSeq story.Pages

                      try
                          let world, rows = count run $"{story.Scenario}-s{story.Seed}" pages

                          if world.Arc.IsSome then
                              let openAct =
                                  world.Arc.Value.Acts |> List.exists (fun act -> act.Began.IsSome && act.Ended.IsNone)

                              yield Some(run, $"{story.Scenario}-s{story.Seed}", pages.Length, openAct, rows)
                      with problem ->
                          yield None
              | Error _ -> () ]

let private read = List.choose id results

File.WriteAllLines(
    out,
    [ for _, _, _, _, rows in read do
          yield! rows ]
)

File.WriteAllLines(
    out + ".stories",
    [ for run, story, pages, openAct, _ in read -> $"{run}\t{story}\t{pages}\t{openAct}" ]
)

printfn $"stories {read.Length}; unreadable {results.Length - read.Length}"
