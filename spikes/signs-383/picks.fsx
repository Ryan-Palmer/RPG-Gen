// The pages that count (#383, section 6): v2's own event is a sound and nobody is there or needed. The first 40, in order. No model.
//   dotnet fsi spikes/signs-383/picks.fsx <runs folder> <v2's first run> <out ids>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs

let nobody (world: World) key (words: string) =
    let arc = world.Arc.Value
    let place = world.Locations.Values |> Seq.filter (fun place -> words.Contains(place.Name, StringComparison.OrdinalIgnoreCase)) |> Seq.sortByDescending _.Name.Length |> Seq.tryHead
    let isThere = place |> Option.exists (fun place -> world.Characters.Values |> Seq.exists (fun one -> one.Life <> Dead && one.Location = place.Id && not (List.contains one.Id world.Party)))
    let needs = arc.Beats |> List.filter (fun beat -> beat.Key = key) |> List.collect _.Needs
    not isThere && not (arc.Cast |> List.exists (fun one -> List.contains one.Key needs && (one.Kind = CastPerson || one.Kind = CastCreature)))

let rows =
    [ for run, story in Saved.stories args[1] do
          if run = args[2] then
              let turn = Saved.turns (run, story) |> List.last
              let why =
                  match turn.Page.Events |> List.tryPick (function WayFound(key, words, _) -> Some(key, words) | _ -> None) with
                  | None -> "no way told"
                  | Some(_, words) when not (words.Contains "ounds of movement") -> "another sentence"
                  | Some(key, words) when nobody turn.After key words -> "counts"
                  | Some _ -> "somebody is there"
              story.Scenario, why ]
    |> List.sort

rows |> List.countBy snd |> List.iter (printfn "%A")
let ids = rows |> List.filter (fun (_, why) -> why = "counts") |> List.map fst |> List.truncate 40
File.WriteAllLines(args[3], ids)
printfn $"{ids.Length} pages used"
