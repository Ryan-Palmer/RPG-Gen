// #551: which events of the acts written out have no place in the world, and why. No model.
//   dotnet fsi spikes/act-places-551/count.fsx [first run stamp] [last run stamp]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let arg index other = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue other
let first, last = arg 1 "20261227", arg 2 "20261227-2330"

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> let name = Path.GetFileName run in name >= first && name < last && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok found -> found |> List.map (fun (scenario, seed, pages) -> $"{Path.GetFileName run} {scenario}/{seed}", List.ofSeq pages) |> Array.ofList
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

let key = StoryArc.beatKey
type Row = { Story: string; Act: int; Beat: Beat; Kind: string; Asked: bool; Page: int; Pages: int; Plan: string }

let rows =
    [ for name, pages in stories do
          let events = pages |> List.collect (fun page -> Evolve.pageEvents page |> List.map (fun event -> page.Number, event))
          let world = Evolve.ofPages pages
          let arc = world.Arc.Value
          for act in arc.Acts do
              if act.Detailed then
                  let detailed = events |> List.tryPick (function page, ActDetailed(number, beats, _) when number = act.Number -> Some(page, beats) | _ -> None)
                  for beat in StoryArc.beatsOf act.Number arc do
                      let own = detailed |> Option.bind (fun (_, beats) -> beats |> List.tryFind (fun other -> other.Key = beat.Key))
                      let had cast = own |> Option.bind (StoryArc.placeNeed cast)
                      let kind =
                          if (StoryArc.placeOf arc beat).IsSome then "in the world"
                          elif (StoryArc.placeNeed arc.Cast beat).IsSome then
                              if beat.Reached.IsSome then "place never made, event over"
                              elif beat.Lost.IsSome then "place never made, event lost"
                              else "place never made, event waits"
                          elif own.IsNone then "no place: event added later"
                          elif (had arc.Cast).IsSome then "no place: lost in a revision"
                          else "no place in the plan"
                      { Story = name; Act = act.Number; Beat = beat; Kind = kind; Asked = false
                        Page = detailed |> Option.map fst |> Option.defaultValue -1; Pages = pages.Length
                        Plan = StoryArc.beatsOf act.Number arc |> List.map _.What |> String.concat "|" } ]

printfn "%d stories, %d events" stories.Length rows.Length
for act, some in rows |> List.groupBy _.Act |> List.sortBy fst do
    printfn "act %d: %d events in %d different plans" act some.Length (some |> List.distinctBy _.Plan |> List.length)
    for kind, few in some |> List.groupBy _.Kind do printfn "   %3d  %s" few.Length kind
printfn ""
for row in rows |> List.filter (fun row -> row.Kind <> "in the world") |> List.distinctBy (fun row -> row.Beat.What) do
    let (_, pages) = stories |> Array.find (fst >> (=) row.Story)
    let arc = (Evolve.ofPages pages).Arc.Value
    let needs = row.Beat.Needs |> List.choose (fun need -> StoryArc.tryCast need arc) |> List.map (fun entry -> sprintf "%s (%A%s)" entry.Name entry.Kind (if entry.Bound.IsSome then ", bound" else "")) |> String.concat ", "
    printfn "%s act %d %s%s, plan p%d of %d | %s | reached %A lost %A\n   %s\n   needs: %s" row.Story row.Act (key row.Beat.Key) (if row.Beat.Turn then " TURN" else "") row.Page row.Pages row.Kind row.Beat.Reached row.Beat.Lost row.Beat.What needs
