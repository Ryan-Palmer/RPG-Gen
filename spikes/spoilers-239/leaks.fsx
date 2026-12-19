// #239, offline: where hidden state reaches the players' words on saved story runs. No model.
// For each turn page (the opening and round pages skipped), with the world and pages before it:
//  - Unrevealed: what the DM's arc made and no page had named (PlayersView.unrevealed), and people tagged hidden. Which
//    of the page's words name one: the beat (the Resolver brought it in), the narration, the summary, the shot.
//    "summary/shot only": named there and not in the narration (the Resolver's own leak path).
//    "narration, not the beat": the Narrator named it with nothing in the beat to bring it in (the Narrator's path).
//    "Narrator only": named in the narration and in none of the beat, summary or shot: the #239 mark (the Narrator now
//    sees only what those name).
//  - Echoes: a 5-word run (PlotMetrics.leaks) shared by the summary or shot and a DM-only line the Resolver read: a cast
//    entry's role, an arc-made person's Concept, a Meanwhile step, an agenda, the scene question, an unreached beat.
//    The same for the narration, for comparison.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/spoilers-239/leaks.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let nameOf (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Name
    | EntityRef.Location id -> world.Locations.TryFind id |> Option.map _.Name
    | EntityRef.Item id -> world.Items.TryFind id |> Option.map _.Name
    | EntityRef.Quest _ -> None

/// The DM-only lines the Resolver read before the page, with what they are.
let dmLines (world: World) =
    let notebook = world.Notebook

    [ match world.Arc with
      | Some arc ->
          for entry in arc.Cast do
              "role", entry.Role

          for beat in arc.Beats do
              if beat.Reached.IsNone then
                  "beat", beat.What
      | None -> ()
      for KeyValue(_, wants) in notebook.Agendas do
          "agenda", wants
      for note in notebook.Pending do
          match note with
          | Meanwhile step -> "meanwhile", step
          | _ -> ()
      match notebook.Scene with
      | Some scene -> "scene", scene.Question
      | None -> () ]

let tally (folder: string) =
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        printfn "\n== %s (%d stories)" (System.IO.Path.GetFileName folder) stories.Length

        let rows =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before

                          let arcUnknown =
                              PlayersView.unrevealed before "" world
                              |> Set.toList
                              |> List.choose (fun entity -> nameOf world entity |> Option.map (fun name -> "arc", name))

                          let hiddenPeople =
                              world.Characters.Values
                              |> Seq.filter (fun character ->
                                  character.Tags.Contains "hidden" && not (List.contains character.Id world.Party))
                              |> Seq.map (fun character -> "hidden", character.Name)
                              |> Seq.toList

                          let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""

                          for kind, name in arcUnknown @ hiddenPeople do
                              let inBeat = PlayersView.named name page.Beat
                              let inNarration = PlayersView.named name page.Narration
                              let inSummary = PlayersView.named name page.Summary
                              let inShot = PlayersView.named name shot

                              if inBeat || inNarration || inSummary || inShot then
                                  yield
                                      "named",
                                      $"{scenario}/{seed} p{page.Number} {kind} '{name}': beat {inBeat} narration {inNarration} summary {inSummary} shot {inShot}",
                                      (kind, inBeat, inNarration, inSummary || inShot)

                          for kind, line in dmLines world do
                              let summaryEcho = PlotMetrics.leaks line page.Summary || PlotMetrics.leaks line shot
                              let narrationEcho = PlotMetrics.leaks line page.Narration

                              if summaryEcho || narrationEcho then
                                  yield
                                      "echo",
                                      $"{scenario}/{seed} p{page.Number} {kind}: summary/shot {summaryEcho} narration {narrationEcho}: {line}",
                                      (kind, false, narrationEcho, summaryEcho) ]

        let turnPages =
            stories
            |> List.sumBy (fun (_, _, pages) ->
                pages
                |> List.indexed
                |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
                |> List.length)

        printfn "turn pages: %d" turnPages

        for _, text, _ in rows do
            printfn "  %s" text

        let named =
            rows |> List.filter (fun (what, _, _) -> what = "named") |> List.map (fun (_, _, row) -> row)

        let echoes =
            rows |> List.filter (fun (what, _, _) -> what = "echo") |> List.map (fun (_, _, row) -> row)

        printfn
            "named: %d; summary/shot only (not narration): %d; narration, not the beat: %d; Narrator only (not the beat, summary or shot): %d"
            named.Length
            (named |> List.filter (fun (_, _, narration, summary) -> summary && not narration) |> List.length)
            (named |> List.filter (fun (_, beat, narration, _) -> narration && not beat) |> List.length)
            (named
             |> List.filter (fun (_, beat, narration, summary) -> narration && not beat && not summary)
             |> List.length)

        printfn
            "echoes: summary/shot %d, narration %d"
            (echoes |> List.filter (fun (_, _, _, summary) -> summary) |> List.length)
            (echoes |> List.filter (fun (_, _, narration, _) -> narration) |> List.length)

// ---------- Where each metric hit came from (#239 review) ----------
// ArcLeaks (unreached beats' What and Lead, unbound cast roles) and NoteEchoes (scene question and endings, agendas,
// Meanwhile), read from the world before the page as PlotMetrics does. Each 5-word run the narration shares with such a
// line is classed by where it also stands:
//   beat: the Resolver's beat (the Narrator is told to stage it);
//   earlier: an earlier page's narration, beat, summary or shot of the story (the slice carries the story so far);
//   request: the rebuilt Narrator request outside the beat and earlier pages (players' slice, facts, the player's words):
//     a hole in this change;
//   here: the beat was reached or the cast entry bound on this very page (the line was the page's business);
//   none: in none of these (the Narrator's own words).
// It also rebuilds the Narrator request for every turn page and checks it directly: no name the players have not met
// (outside the page's beat, summary and shot) and no 5-word run of an arc role in it.

let private runsOf (text: string) =
    Pacing.words text |> Array.windowed 5 |> Array.map (String.concat " ") |> Set.ofArray

let private shared (line: string) (text: string) = Set.intersect (runsOf line) (runsOf text)

/// The Narrator's request outside the beat, as Pipeline.narrationRequest builds it (the round note left out).
let private request (before: Page list) (page: Page) =
    let world = Evolve.ofPages before
    let after = Evolve.fold world page.Events
    let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
    let seen = PlayersView.seen before (String.concat "\n" [ page.Beat; page.Summary; shot ]) after
    let events = page.Events |> List.filter (fun event -> not event.IsRoundBegan)
    let facts = RPGGen.Engine.Slice.playersFacts seen world after events
    String.concat "\n" (RPGGen.Engine.Slice.playersSlice seen before :: page.Input :: facts)

let classify (folder: string) =
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        printfn "\n== %s: metric hits by source" (System.IO.Path.GetFileName folder)

        let rows =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before
                          let afterArc = (Evolve.ofPages (before @ [ page ])).Arc
                          let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
                          let asked = request before page

                          let earlier =
                              before
                              |> List.collect (fun earlierPage ->
                                  [ earlierPage.Narration
                                    earlierPage.Beat
                                    earlierPage.Summary
                                    earlierPage.Shot |> Option.map _.Shot |> Option.defaultValue "" ])
                              |> String.concat "\n"

                          let reachedHere (key: string) =
                              afterArc
                              |> Option.exists (fun arc ->
                                  arc.Beats
                                  |> List.exists (fun beat -> string beat.Key = key && beat.Reached = Some page.Number)
                                  || arc.Cast
                                     |> List.exists (fun entry ->
                                         string entry.Key = key
                                         && entry.Bound |> Option.exists (fun (_, bound) -> bound = page.Number)))

                          let arcLines =
                              match world.Arc with
                              | Some arc ->
                                  [ for beat in arc.Beats do
                                        if beat.Reached.IsNone then
                                            yield "ArcLeaks", string beat.Key, beat.What
                                            yield "ArcLeaks", string beat.Key, beat.Lead
                                    for entry in arc.Cast do
                                        if entry.Bound.IsNone then
                                            yield "ArcLeaks", string entry.Key, entry.Role ]
                              | None -> []

                          let noteLines =
                              let notebook = world.Notebook

                              [ match notebook.Scene with
                                | Some scene ->
                                    yield "NoteEchoes", "", scene.Question
                                    yield! scene.Endings |> List.map (fun ending -> "NoteEchoes", "", ending)
                                | None -> ()
                                yield! notebook.Agendas.Values |> Seq.map (fun wants -> "NoteEchoes", "", wants)
                                for note in notebook.Pending do
                                    match note with
                                    | Meanwhile step -> yield "NoteEchoes", "", step
                                    | _ -> () ]

                          // What the Resolver's note offered this page (ArcPrompts.noteLines): the due cast's roles and
                          // the next turn's beat.
                          let offered =
                              (StoryArc.due world |> List.map _.Role)
                              @ (StoryArc.nextTurn world |> Option.map _.What |> Option.toList)
                              |> Set.ofList

                          for metric, key, line in arcLines @ noteLines do
                              for run in shared line page.Narration do
                                  let source =
                                      if (runsOf page.Beat).Contains run then "beat"
                                      elif (runsOf earlier).Contains run then "earlier"
                                      elif (runsOf asked).Contains run then "request"
                                      else "none"

                                  let source =
                                      source
                                      + (if offered.Contains line then "/offered" else "")
                                      + (if key <> "" && reachedHere key then "/here" else "")

                                  yield
                                      "hit",
                                      metric,
                                      source,
                                      $"{scenario}/{seed} p{page.Number} {metric} [{source}] \"{run}\" <- {line}"

                          // The direct test: the rebuilt request outside the beat.
                          let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]

                          for entity in PlayersView.unrevealed before writing world do
                              match nameOf world entity with
                              | Some name when PlayersView.named name asked ->
                                  let where =
                                      asked.Split('\n')
                                      |> Array.tryFind (fun requestLine -> PlayersView.named name requestLine)
                                      |> Option.defaultValue ""

                                  yield
                                      "request",
                                      "name",
                                      "",
                                      $"{scenario}/{seed} p{page.Number} request names '{name}' in: {where.Trim()}"
                              | _ -> ()

                          match world.Arc with
                          | Some arc ->
                              for entry in arc.Cast do
                                  for run in shared entry.Role asked do
                                      let where =
                                          asked.Split('\n')
                                          |> Array.tryFind (fun requestLine -> (runsOf requestLine).Contains run)
                                          |> Option.defaultValue ""

                                      yield
                                          "request",
                                          (if entry.Bound.IsSome then "role (bound)" else "role (unbound)"),
                                          "",
                                          $"{scenario}/{seed} p{page.Number} request role run \"{run}\" bound {entry.Bound.IsSome} in: {where.Trim()}"
                          | None -> () ]

        for _, _, _, text in rows do
            printfn "  %s" text

        for metric in [ "ArcLeaks"; "NoteEchoes" ] do
            let hits = rows |> List.filter (fun (what, kind, _, _) -> what = "hit" && kind = metric)

            printfn
                "%s runs by source: %s"
                metric
                (hits
                 |> List.countBy (fun (_, _, source, _) -> source)
                 |> List.map (fun (source, count) -> $"{source} {count}")
                 |> String.concat ", ")

            printfn
                "%s pages with a run the note did not offer: %d"
                metric
                (hits
                 |> List.filter (fun (_, _, source, _) -> not (source.Contains "/offered"))
                 |> List.map (fun (_, _, _, text) -> String.concat " " (Array.truncate 3 (text.Trim().Split ' ')))
                 |> List.distinct
                 |> List.length)

        for check in [ "name"; "role (bound)"; "role (unbound)" ] do
            printfn
                "request checks, %s: %d"
                check
                (rows |> List.filter (fun (what, kind, _, _) -> what = "request" && kind = check) |> List.length)

for run in runs do
    tally run
    classify run
