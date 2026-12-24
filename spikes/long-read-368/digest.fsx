/// #368: the long stories as the readers get them. No model.
///   dotnet build src/RPGGen.Eval; dotnet fsi spikes/long-read-368/digest.fsx <out folder>
/// For each story of `stories.txt` (run, scenario, seed), numbered R01..: `pages.md` (the player's words and the page),
/// `log.md` (beat, summary, dice, facts, ops asked for and refused, chronicle), `shown/<n>.txt` (the storyteller's
/// request for page n, built by this build's code) and `world/<n>.txt` (the Resolver's state after page n, and the notebook).
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = @"I:\Repos\RPGGen\evals\runs"
let out = fsi.CommandLineArgs[1]

let write (path: string) (text: string) =
    Directory.CreateDirectory(Path.GetDirectoryName path) |> ignore
    File.WriteAllText(path, text)

let story (run: string) (scenario: string) (seed: int) =
    let pages =
        File.ReadAllLines(Path.Combine(runs, run, "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> List.filter (fun line -> line.Scenario = scenario && line.Seed = seed)
        |> List.map _.Page

    // A party that died, or a closed book, takes no more turns (#279).
    match Metrics.endOf pages with
    | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
    | None -> pages

let bullets (lines: string list) = lines |> List.map (fun line -> "- " + line) |> String.concat "\n"

let logOf (before: World) (after: World) (page: Page) =
    [ $"## Page {page.Number}"
      $"BEAT: {page.Beat}"
      $"SUMMARY: {page.Summary}"
      if not page.Rolls.IsEmpty then "DICE:\n" + Slice.rolls after page.Rolls
      "WHAT THE LOG SAYS HAPPENED:\n" + bullets (Slice.facts before after page.Events)
      if not page.Requested.IsEmpty then
          "OPS ASKED FOR:\n" + bullets (page.Requested |> List.map Json.serialize)
      if not page.Rejected.IsEmpty then
          "OPS REFUSED:\n" + bullets (page.Rejected |> List.map (fun no -> $"""{Json.serialize no.Op}: {String.Join("; ", no.Errors)}"""))
      match page.Chronicle with
      | Some entry -> $"CHRONICLE WRITTEN AFTER THIS PAGE (whole story):\n{entry.WholeStory}"
      | None -> () ]
    |> String.concat "\n\n"

let shownOf (earlier: Page list) (before: World) (after: World) (page: Page) =
    let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
    let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
    let seen = PlayersView.seenOn earlier page.Events writing after
    let facts = Slice.playersFacts seen before after (page.Events |> List.filter (fun event -> not event.IsRoundBegan))
    Prompts.narrateUser (Slice.narratorsState seen earlier) page.Input page.Beat facts (Prompts.wornPhrases (earlier |> List.map _.Narration))

File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "stories.txt"))
|> Array.filter (fun line -> line.Trim() <> "")
|> Array.iteri (fun index line ->
    let parts = line.Split ' '
    let pages = story parts[0] parts[1] (int parts[2])
    let folder = Path.Combine(out, $"R{index + 1:D2}")
    printfn "R%02d %s: %d pages, last %d" (index + 1) line pages.Length (List.last pages).Number

    let told (page: Page) =
        let player = if page.Number = 0 then "" else $"PLAYER: {page.Input}\n\n"
        $"## Page {page.Number}\n\n{player}{page.Narration}"

    write (Path.Combine(folder, "pages.md")) (pages |> List.map told |> String.concat "\n\n")

    let worlds = pages |> List.scan (fun earlier page -> earlier @ [ page ]) [] |> List.map Evolve.ofPages |> List.toArray

    let logs =
        [ for page in pages do
              let earlier = pages |> List.filter (fun other -> other.Number < page.Number)
              let after = worlds[earlier.Length + 1]

              write
                  (Path.Combine(folder, "world", $"{page.Number}.txt"))
                  (Slice.stateSlice after (earlier @ [ page ]) + "\n\nTHE DM'S NOTEBOOK (never shown to the storyteller):\n" + NotebookPrompts.notebookText after)

              if page.Number > 0 then
                  write (Path.Combine(folder, "shown", $"{page.Number}.txt")) (shownOf earlier worlds[earlier.Length] after page)
                  logOf worlds[earlier.Length] after page ]

    write (Path.Combine(folder, "log.md")) (String.concat "\n\n" logs))
