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
                pages |> List.indexed |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone) |> List.length)

        printfn "turn pages: %d" turnPages

        for _, text, _ in rows do
            printfn "  %s" text

        let named = rows |> List.filter (fun (what, _, _) -> what = "named") |> List.map (fun (_, _, row) -> row)
        let echoes = rows |> List.filter (fun (what, _, _) -> what = "echo") |> List.map (fun (_, _, row) -> row)

        printfn
            "named: %d; summary/shot only (not narration): %d; narration, not the beat: %d; Narrator only (not the beat, summary or shot): %d"
            named.Length
            (named |> List.filter (fun (_, _, narration, summary) -> summary && not narration) |> List.length)
            (named |> List.filter (fun (_, beat, narration, _) -> narration && not beat) |> List.length)
            (named |> List.filter (fun (_, beat, narration, summary) -> narration && not beat && not summary) |> List.length)

        printfn
            "echoes: summary/shot %d, narration %d"
            (echoes |> List.filter (fun (_, _, _, summary) -> summary) |> List.length)
            (echoes |> List.filter (fun (_, _, narration, _) -> narration) |> List.length)

for run in runs do
    tally run
