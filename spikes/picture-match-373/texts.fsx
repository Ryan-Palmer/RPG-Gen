// A blind set for the two setting questions: shots with their place, and places' looks, from saved runs. No model.
// `dotnet fsi texts.fsx <out.json> <pages.jsonl>...`: the last shot at each place of each story, and the middle one at a place
// with five or more; places the story made, not where it starts, and at most three shots of one place name.
// (texts.json was made before the last two rules and read the runs' stories as one.)
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, files =
    match fsi.CommandLineArgs |> List.ofArray with
    | _ :: out :: files -> out, files
    | _ -> failwith "texts.fsx <out.json> <pages.jsonl>..."

let shots =
    [ for file in files do
          for scenario, seed, pages in Images.readSet file |> Result.defaultWith failwith do
              let start = (Illustrate.worldAt pages 0).PartyLocation

              for page in pages do
                  match page.Shot with
                  | Some shot ->
                      let world = Illustrate.worldAt pages page.Number

                      match World.tryLocation world.PartyLocation world with
                      | Some place when place.Id <> start -> (file, scenario, seed, place.Name), place, shot.Shot
                      | _ -> ()
                  | None -> () ]

/// One shot of each place in each story, then a second from the busiest places, and every different look.
let chosen =
    shots
    |> List.groupBy (fun (key, _, _) -> key)
    |> List.collect (fun (_, own) -> [ List.last own; if own.Length > 4 then own[own.Length / 2] ])
    |> List.sortBy (fun (_, place, shot) -> Illustrate.seedOf [ place.Name; shot ])
    |> List.groupBy (fun (_, place, _) -> place.Name)
    |> List.collect (snd >> List.truncate 3)
    |> List.sortBy (fun (_, place, shot) -> Illustrate.seedOf [ place.Name; shot ])
    |> List.truncate 120

let looks =
    shots
    |> List.map (fun (_, place, _) -> place.Visual.Trim())
    |> List.distinct
    |> List.filter (fun look -> look.Length > 12)
    |> List.sortBy (fun look -> Illustrate.seedOf [ look ])
    |> List.truncate 60

{| Shots =
    chosen
    |> List.mapi (fun index (_, place, shot) ->
        {| Id = index + 1
           Place = place.Name
           Description = place.Description
           Shot = shot |})
   Looks = looks |> List.mapi (fun index look -> {| Id = index + 1; Look = look |}) |}
|> fun set -> File.WriteAllText(out, JsonSerializer.Serialize(set, JsonSerializerOptions(Json.options, WriteIndented = true)))

printfn "%d shots of %d, %d looks" chosen.Length shots.Length looks.Length
