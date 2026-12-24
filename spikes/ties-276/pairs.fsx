// #276, offline: the pairs of cast people a tie could join, and what each rule leaves out. No model. Counts only, unless
// --show (for seen arcs). Reads arcs as the arc writer left them with act 1 in detail, before the opening.
// Usage: dotnet fsi spikes/ties-276/pairs.fsx [--show] <run folder> ...
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let show = List.contains "--show" arguments

let drafted (pages: Page list) =
    pages
    |> List.collect Evolve.pageEvents
    |> List.scan Evolve.evolve Evolve.empty
    |> List.tryPick (fun world ->
        world.Arc |> Option.filter (fun arc -> arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Detailed)))

for run in arguments |> List.filter ((<>) "--show") do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let rows =
            [ for name, seed, pages in stories do
                  match drafted pages with
                  | None -> ()
                  | Some arc ->
                      let people: CastEntry list = arc.Cast |> List.filter _.Kind.IsCastPerson
                      let pairs = [ for first in people do for other in people do if first.Key < other.Key then yield (first: CastEntry), (other: CastEntry) ]
                      let shares (first: CastEntry, other: CastEntry) =
                          arc.Beats |> List.exists (fun beat -> List.contains first.Key beat.Needs && List.contains other.Key beat.Needs)
                      let owns (entry: CastEntry) = arc.Acts |> List.exists (fun act -> act.Front.Owner = Some entry.Key)
                      let words (entry: CastEntry) = entry.Role + " " + Option.defaultValue "" entry.Wants
                      let speaks (first: CastEntry, other: CastEntry) = PlayersView.named other.Name (words first) || PlayersView.named first.Name (words other)
                      let apart = pairs |> List.filter (shares >> not)
                      let quiet = apart |> List.filter (speaks >> not)
                      let free = quiet |> List.filter (fun (first, other) -> not (owns first && owns other))
                      let none = quiet |> List.filter (fun (first, other) -> not (owns first || owns other))
                      if show then
                          printfn $"\n## {name}/{seed}"
                          for entry in people do
                              let mark = if owns entry then " *" else ""
                              printfn $"  {entry.Name}{mark}: {entry.Role} | {entry.Wants}"
                          for first, other in none do printfn $"    - {first.Name} + {other.Name}"
                      yield people.Length, pairs.Length, apart.Length, quiet.Length, free.Length, none.Length ]
        let some pick = rows |> List.filter (fun row -> pick row > 0) |> List.length
        let sum pick = rows |> List.sumBy pick
        let line name pick = printfn $"  {name}: {sum pick}, in {some pick} arcs"
        printfn $"{System.IO.Path.GetFileName run}: arcs {rows.Length}"
        line "people" (fun (a, _, _, _, _, _) -> a)
        line "pairs" (fun (_, a, _, _, _, _) -> a)
        line "share no beat" (fun (_, _, a, _, _, _) -> a)
        line "nor name each other" (fun (_, _, _, a, _, _) -> a)
        line "at most one owns a front" (fun (_, _, _, _, a, _) -> a)
        line "neither does" (fun (_, _, _, _, _, a) -> a)
