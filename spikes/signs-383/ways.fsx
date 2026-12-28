// The sentences by which code tells the way to an event (#469): of which kind, and is anybody living at that place? No model.
//   dotnet fsi spikes/signs-383/ways.fsx <runs folder> <first run stamp>
#load "../story-bugs/saved.fsx"
open System
open RPGGen.Core

let kindOf (words: string) =
    if words.Contains "ounds of movement" then "sounds of movement"
    elif words.Contains "racks led" then "fresh tracks"
    elif words.Contains "drag marks" then "drag marks"
    elif words.Contains "torn cloth" then "torn cloth"
    else "a person says so"

[ for turn in Saved.stories fsi.CommandLineArgs[1] |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, fsi.CommandLineArgs[2]) > 0) |> Seq.collect Saved.turns do
      for event in turn.Page.Events do
          match event with
          | WayFound(key, words, _) ->
              let world = turn.After
              let arc = world.Arc.Value
              let beat = arc.Beats |> List.tryFind (fun beat -> beat.Key = key)
              let needs = beat |> Option.map (fun beat -> beat.Needs |> List.choose (fun key -> arc.Cast |> List.tryFind (fun one -> one.Key = key))) |> Option.defaultValue []
              let living = needs |> List.filter (fun one -> one.Kind = CastPerson || one.Kind = CastCreature)
              let place = needs |> List.tryPick (fun one -> match one.Bound with Some(Location place, _) -> Some place | _ -> None)
              let isThere = place |> Option.exists (fun place -> world.Characters.Values |> Seq.exists (fun one -> one.Life <> Dead && one.Location = place && not (List.contains one.Id world.Party)))
              kindOf words, (if isThere then "somebody is there" elif not living.IsEmpty then "the event needs somebody" else "nobody at all")
          | _ -> () ]
|> List.countBy id
|> List.sort
|> List.iter (fun ((kind, who), count) -> printfn $"{count, 4}  {kind}: {who}")
