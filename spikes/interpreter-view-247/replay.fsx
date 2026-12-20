// #247, offline: on how many saved turn pages the Interpreter's request changes with the players' view, and how many
// stored actions named someone or something that view does not offer (the words resolved to a hidden or unknown id).
// No model. For each exploration turn page (not a round page), with the pages before it and the world before it (as
// Pipeline.turn): `Interpret.view` against the full slice (`Slice.stateSlice`), and each action's character and item
// ids against `Schema.Ids.ofSeen`.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/interpreter-view-247/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let named (kind: ActionKind) =
    match kind with
    | Contest(_, opponent, _) -> [ Id.character opponent ], []
    | Attack(target, weapon) -> [ Id.character target ], weapon |> Option.map Id.item |> Option.toList
    | UseFeature(_, target) -> target |> Option.map Id.character |> Option.toList, []
    | Cast(_, targets) -> targets |> List.map Id.character, []
    | _ -> [], []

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
                          let view = Interpret.view world before
                          let ids = Schema.Ids.ofSeen view.Seen
                          let where = $"{scenario}/{seed} p{page.Number}"
                          let changed = view.Slice <> Slice.stateSlice world before

                          let unseen =
                              [ for action in page.Actions do
                                    if not action.Kind.IsImpossible then
                                        let characters, items = named action.Kind

                                        for id in characters do
                                            if not (List.contains id ids.Characters) then
                                                $"{action.Intent} -> {id}"

                                        for id in items do
                                            if not (List.contains id ids.Items) then
                                                $"{action.Intent} -> {id}" ]

                          yield where, changed, unseen ]

        let pagesChanged = rows |> List.filter (fun (_, changed, _) -> changed) |> List.length
        let hits = rows |> List.filter (fun (_, _, unseen) -> not unseen.IsEmpty)
        printfn "%s: %d turn pages, request changed on %d, actions naming an unseen id on %d" (System.IO.Path.GetFileName folder) rows.Length pagesChanged hits.Length

        for where, _, unseen in hits do
            for line in unseen do
                printfn "  %s: %s" where line

        rows.Length, pagesChanged, hits.Length

let totals = runs |> List.map replay
let sum pick = totals |> List.sumBy pick
let turnPages = sum (fun (count, _, _) -> count)
let changedPages = sum (fun (_, changed, _) -> changed)
let hitPages = sum (fun (_, _, hits) -> hits)
printfn "ALL: %d turn pages, request changed on %d, actions naming an unseen id on %d" turnPages changedPages hitPages
