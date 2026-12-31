/// How often a person's description is now shown in part, sentence by sentence, where the whole of it would have been hidden. No model.
/// dotnet fsi spikes/told-read/partly.fsx <folder with runs> [<file for the sentences, in .run>]
#I "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let shown =
    [ for file in Directory.EnumerateFiles(args[0], "pages.jsonl", SearchOption.AllDirectories) do
          let folder = DirectoryInfo(Path.GetDirectoryName file)
          let loaded = try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with _ -> Error "torn"

          match loaded with
          | Ok story when not story.Pages.IsEmpty ->
              let known = PlayersView.knownPart story.Pages

              for page in story.Pages do
                  for event in page.Events do
                      match event with
                      | DescriptionUpdated(EntityRef.Character id, text) ->
                          match story.World.Characters.TryFind id with
                          | Some person -> yield text, known person text
                          | None -> ()
                      | _ -> ()
          | _ -> () ]
    |> List.distinct

let partly = shown |> List.filter (fun (text, known) -> known <> "" && known <> text)
printfn "descriptions %d, whole %d, in part %d, hidden %d" shown.Length (shown |> List.filter (fun (text, known) -> text = known) |> List.length) partly.Length (shown |> List.filter (snd >> (=) "") |> List.length)

args |> Array.tryItem 1 |> Option.iter (fun path ->
    File.WriteAllLines(path, partly |> List.map (fun (text, known) -> $"SHOWN: {known} || ALL: {text}")))
