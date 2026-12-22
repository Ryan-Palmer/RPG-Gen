// #288 offline (no model): the marks of docs/design/act-one.md over story runs (folder names in the main checkout's
// evals/runs). Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/marks.fsx <run> [<run>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error problem -> printfn "%s: %A" run problem
    | Ok stories ->
        let rows =
            [ for _, _, story in stories do
                  let worlds =
                      story |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for before: World, page: Page in List.zip (List.truncate story.Length worlds) story do
                      if page.Number > 0 && page.Round.IsNone && before.Arc.IsSome then
                          yield
                              StoryArc.nextTurn before |> Option.map _.Pushed.IsSome,
                              StoryArc.eventsOf page |> List.exists _.IsBeatReached ]

        let events (picked: Event -> bool) =
            stories
            |> List.sumBy (fun (_, _, story) ->
                story |> List.sumBy (fun page -> StoryArc.eventsOf page |> List.filter picked |> List.length))

        let hits (brought: bool) =
            let found = rows |> List.filter (fun (line, _) -> line = Some brought)
            $"{found |> List.filter snd |> List.length} of {found.Length}"

        printfn
            "%s: %d stories, %d turn pages, beats %d, acts ended %d, pushes %d; beat happened on brought lines %s, other lines %s"
            run
            stories.Length
            rows.Length
            (events _.IsBeatReached)
            (events _.IsActEnded)
            (events _.IsBeatPushed)
            (hits true)
            (hits false)
