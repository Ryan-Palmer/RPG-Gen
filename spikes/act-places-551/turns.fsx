// #551: the turning points of acts 2 and 3 as the spine writes them: how many have no place, and on how many the rule by words speaks. No model.
#load "words.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
let turns first =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(run, "pages.jsonl")
          if Path.GetFileName run >= first && Path.GetFileName run < "20261227-2330" && File.Exists file then
              let found = try (match Images.readSet file with Ok found -> found |> List.map (fun (_, _, pages) -> List.ofSeq pages) | Error _ -> []) with _ -> []
              for pages in found do
                  let world = Evolve.ofPages pages
                  match world.Arc with
                  | Some arc ->
                      let places = [ yield! world.Locations.Values |> Seq.map _.Name; yield! arc.Cast |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.map _.Name ]
                      for beat in arc.Beats do
                          if beat.Turn && beat.Act > 1 then pages.Length, beat.What, (StoryArc.placeNeed arc.Cast beat).IsSome, Words.byWords places beat.What
                  | None -> () ]
    |> List.distinctBy (fun (_, what, _, _) -> what)
for first in [ "20261217"; "20261227-19" ] do
    let all = turns first
    let none = all |> List.filter (fun (_, _, placed, _) -> not placed)
    printfn "turning points of acts 2 and 3 since %s: %d; no place %d, of them by words %d; no place in stories of 20 pages or more %d" first all.Length none.Length (none |> List.filter (fun (_, _, _, words) -> words.IsSome) |> List.length) (none |> List.filter (fun (pages, _, _, _) -> pages >= 20) |> List.length)
