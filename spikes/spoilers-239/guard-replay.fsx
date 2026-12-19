// #239, offline: what the DM-lines guard (Core DmLines) would have done on saved story runs. No model.
// For each turn page, with the world and pages before it: each op the Resolver asked for (`Requested`) judged by
// `DmLines.check` (refused, or a field made plain), and the sentences `DmLines.strip` would take from the beat, the
// summary and the shot. Every catch is printed with the line it copies, to read by hand for wrong catches.
// DmLines was removed unwired (DECISIONS 19 Dec): restore `git show 7a0939e:src/RPGGen.Core/DmLines.fs` into Core (after
// PlayersView.fs) to run this again.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/spoilers-239/guard-replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let sentences (text: string) =
    System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
    |> Array.filter (fun sentence -> sentence.Trim() <> "")
    |> Array.toList

let replay (folder: string) =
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
                          let guard = DmLines.guardFor before world
                          let where = $"{scenario}/{seed} p{page.Number}"

                          for op in page.Requested do
                              match DmLines.check guard op with
                              | Error reason -> yield "refused", where, $"{reason}: %A{op}"
                              | Ok checkedOp when checkedOp <> op -> yield "plain", where, $"%A{op}"
                              | Ok _ -> ()

                          let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""

                          for field, written in [ "beat", page.Beat; "summary", page.Summary; "shot", shot ] do
                              for sentence in sentences written do
                                  match DmLines.copied guard.Lines guard.Known sentence with
                                  | Some line ->
                                      let kind =
                                          match line with
                                          | DmLines.Truth _ -> "Truth"
                                          | DmLines.Beat _ -> "Beat"
                                          | DmLines.Role _ -> "Role"
                                          | DmLines.Agenda _ -> "Agenda"
                                          | DmLines.Meanwhile _ -> "Meanwhile"

                                      yield $"strip {field}", where, $"[{kind}] \"{sentence}\" <- {DmLines.text line}"
                                  | None -> () ]

        let turnPages =
            stories
            |> List.sumBy (fun (_, _, pages) ->
                pages
                |> List.indexed
                |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
                |> List.length)

        for what, where, text in rows do
            printfn "  [%s] %s %s" what where text

        printfn "turn pages: %d" turnPages

        for what in [ "refused"; "plain"; "strip beat"; "strip summary"; "strip shot" ] do
            let hits = rows |> List.filter (fun (kind, _, _) -> kind = what)

            printfn
                "%s: %d (pages %d)"
                what
                hits.Length
                (hits |> List.map (fun (_, where, _) -> where) |> List.distinct |> List.length)

for run in runs do
    replay run
