// #339 offline (no model): how often each thing that counts pages, or pushes the party, reached a turn page of the saved
// stories that have an arc. The note a page was written under is the one the step before it left.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/pushes.fsx [<fewest turn pages>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map int |> Option.defaultValue 8

let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

let kinds (before: Page list) (world: World) (page: Page) =
    let arced = page.Arced |> Option.defaultValue []

    [ for note in world.Notebook.Pending do
          match note with
          | Meanwhile _ -> "told: a clock's step (Meanwhile)"
          | Complication(Some _) -> "told: a complication (stall nudge or drift push)"
          | Complication None -> "told: a complication with no clock"
          | SceneOver _ -> ()
      match world.Notebook.Scene with
      | Some scene when Notebook.sceneAge before scene >= Notebook.sceneLong -> "told: the scene has run long"
      | _ -> ()
      if not (Notebook.agendasHere world).IsEmpty then
          "told: what someone here wants"
      if not (Notebook.cluesOnOffer world page.Number).IsEmpty then
          "told: a clue on offer"
      if (StoryArc.nextTurn world).IsSome then
          "told: the story's next turn"
      if not (StoryArc.due world).IsEmpty then
          "told: the story may bring in"
      if (StoryArc.callback before).IsSome then
          "plotter: bring back someone"
      if not (Notebook.stranded (before @ [ page ])).IsEmpty then
          "a stranded secret's clues move to anywhere"
      for event in arced do
          match event with
          | BeatPushed _ -> "a beat pushed to the party"
          | BeatOpened _ -> "a beat opened"
          | BeatReached _ -> "a beat reached"
          | ActEnded _ -> "an act ended"
          | ArcRevised(cause, _) ->
              match cause with
              | Drift _ -> "reviser asked: drift"
              | FrontFilled _ -> "reviser asked: front filled"
              | FrontStopped _ -> "reviser asked: front stopped"
              | BeatLost _ -> "reviser asked: beat lost"
              | ActBreak _ -> "reviser asked: act break"
          | _ -> () ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        match
            (try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.mapError string
             with error ->
                 Error error.Message)
        with
        | Error _ -> [||]
        | Ok stories ->
            [| for _, _, story in stories do
                   if story |> List.filter isTurn |> List.length >= fewest && (Evolve.ofPages story).Arc.IsSome then
                       yield
                           (story |> List.truncate 12 |> List.map _.Narration |> String.concat "\n"),
                           [ let worlds = Pacing.worldsOf story

                             for index in 1 .. story.Length - 1 do
                                 if isTurn story[index] then
                                     yield kinds (List.truncate index story) worlds[index - 1] story[index] |> List.distinct ] |])

/// The longest copy of each story: the same one is saved in several runs, known by its first pages.
let rows =
    all |> Array.groupBy fst |> Array.map (fun (_, copies) -> copies |> Array.map snd |> Array.maxBy List.length)

let pages = rows |> Array.sumBy List.length
printfn "%d stories with an arc and %d or more turn pages: %d turn pages" rows.Length fewest pages

rows
|> Array.collect (fun story -> story |> List.toArray |> Array.collect List.toArray |> Array.map id)
|> Array.countBy id
|> Array.sortBy fst
|> Array.iter (fun (kind, count) ->
    let stories = rows |> Array.filter (List.exists (List.contains kind)) |> Array.length
    printfn "%5d pages (%4.1f%%), %4d stories  %s" count (100.0 * float count / float pages) stories kind)
