// #266 stage 2, offline: freezes the arcs that the ties call is tried on, as the arc writer left them with act 1 in
// detail, before the opening page (the moment play would ask). No model. The set is frozen: this refuses to overwrite.
//   marks: `253-dev-head-b`, without compass-woods 2 and 3 (their casts were partly read for the design);
//   tune:  `arc-long-new`, whose casts were read for the design.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/links-in-play/freeze-arcs.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]
let folder = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "ties")

let sources =
    [ "marks", "20261221-202904-253-dev-head-b", [ "compass-woods/2"; "compass-woods/3" ]
      "tune", "20261218-094744-arc-long-new", [] ]

/// The arc at the first moment act 1 is in detail.
let drafted (pages: Page list) =
    pages
    |> List.collect Evolve.pageEvents
    |> List.scan Evolve.evolve Evolve.empty
    |> List.tryPick (fun world ->
        world.Arc |> Option.filter (fun arc -> arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Detailed)))

for name, run, left in sources do
    let path = Path.Combine(folder, name + ".jsonl")

    if File.Exists path then
        failwith $"{path} exists: the set is frozen"

    match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        let items =
            [ for scenario, seed, pages in stories do
                  let key = $"{scenario}/{seed}"

                  if not (List.contains key left) then
                      match drafted pages with
                      | Some arc -> yield {| Key = key; Source = run; Arc = arc |}
                      | None -> printfn $"{name}: {key} never had act 1 in detail" ]

        let people (arc: Arc) = arc.Cast |> List.filter (fun entry -> entry.Kind = CastPerson) |> List.length
        File.WriteAllLines(path, items |> List.map Json.serialize)
        printfn $"{name}: {items.Length} arcs, with two or more cast people {items |> List.filter (fun item -> people item.Arc >= 2) |> List.length}"
