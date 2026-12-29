// #365: where the plan puts each act's turning point, over every plan of the saved runs. No model.
//   dotnet fsi spikes/act-lands-365/turns.fsx [list]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let ofLands = Lands.openings |> Map.values |> Seq.map _.Bible.Title |> Set.ofSeq
let names (world: World) = world.Locations.Values |> Seq.map _.Name |> Set.ofSeq

let rows =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName run
          let file = Path.Combine(run, "pages.jsonl")

          if name >= "20261217" && File.Exists file then
              let found = try (match Images.readSet file with Ok found -> found |> List.map (fun (a, b, pages) -> a, b, List.ofSeq pages) | Error _ -> []) with _ -> []

              for scenario, seed, pages in found do
                  match pages with
                  | first :: _ when first.Number = 0 ->
                      let before = first.Events |> List.takeWhile (_.IsArcDrafted >> not)

                      match first.Events |> List.tryPick (function ArcDrafted arc -> Some arc | _ -> None) with
                      | Some arc when not (StoryArc.fromFile arc) && arc.Acts.Length = 3 ->
                          let world = Evolve.fold Evolve.empty before

                          for act in 1..3 do
                              for beat in StoryArc.turnOf act arc |> Option.toList do
                                  let needed = StoryArc.placeNeed arc.Cast beat
                                  let placed, more = StoryArc.placedByWords world 0 arc.Cast beat
                                  let place = StoryArc.placeNeed (arc.Cast @ more) placed
                                  let start = beat.Act > 0 && place |> Option.exists (fun place -> place.Key = arc.Opening.Place)

                                  let kind =
                                      match place with
                                      | None -> "no place"
                                      | Some _ when start -> "the start"
                                      | Some place when (StoryArc.namesake world place).IsSome || (names world).Contains place.Name -> "beside the start"
                                      | Some _ -> "a new place of the plan"

                                  {| Story = $"{name} {scenario}/{seed}"; Ours = ofLands.Contains world.Bible.Title; Act = act; Kind = kind; Needed = needed.IsSome; Place = place |> Option.map _.Name |> Option.defaultValue ""; What = beat.What; World = world.Bible.Title |}
                      | _ -> ()
                  | _ -> () ]
    |> List.distinctBy (fun row -> row.What, row.Act)

for ours, group in rows |> List.groupBy _.Ours do
    for act in 1..3 do
        let all = group |> List.filter (fun row -> row.Act = act)
        let kinds = all |> List.countBy _.Kind |> List.sortByDescending snd |> List.map (fun (kind, count) -> $"{kind} {count}") |> String.concat ", "
        let where = if ours then "our lands" else "other worlds"
        printfn $"{where}, act {act}: {all.Length} plans: {kinds}; by the plan's needs {all |> List.filter _.Needed |> List.length}"

if fsi.CommandLineArgs |> Array.contains "list" then
    for row in rows |> List.filter (fun row -> row.Ours && row.Act = 2) do
        printfn $"{row.World} | {row.Kind} | {row.Place} | {row.What}"
