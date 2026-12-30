// The stand-offs of a saved run (#492): each page after which somebody who can speak waits for the party's answer. No model.
// Usage: dotnet fsi standoffs.fsx <run> <out.json>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]

let rows =
    match Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" with
    | Error error -> failwith error
    | Ok stories ->
        [ for scenario, seed, pages in stories do
              for upTo in 2 .. pages.Length do
                  let pages = List.truncate upTo pages
                  let world = Evolve.ofPages pages

                  match Dangers.live pages world |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe) with
                  | Some foe when Srd.talks foe.StatBlock && (List.last pages).Narration.IndexOfAny [| '"'; '“' |] >= 0 ->
                      {| Id = $"{scenario}-{seed}-{(List.last pages).Number}"; Run = run; Scenario = scenario; Seed = seed
                         Page = (List.last pages).Number; Foe = foe.Name; Stage = string world.Notebook.Danger.Value.Stage
                         Heroes = World.heroes world |> List.map _.Name
                         Narration = (List.last pages).Narration |}
                  | _ -> () ]

File.WriteAllText(fsi.CommandLineArgs[2], System.Text.Json.JsonSerializer.Serialize(rows, System.Text.Json.JsonSerializerOptions(WriteIndented = true)))
for row in rows do printfn "%s %s %s" row.Id row.Foe row.Stage
