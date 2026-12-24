// #389's live pages as a sheet for the readers of fell-reader.md. No model.
//   dotnet fsi spikes/story-bugs/fell-sheet.fsx <live.jsonl> <sheet.txt>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Engine

type Told = { Case: string; Kind: string; Foes: string; Way: string; Taken: string; Heroes: string; Input: string; Beat: string; Page: string }

let args = fsi.CommandLineArgs

File.ReadAllLines args[1]
|> Array.toList
|> List.map (fun line -> Json.deserialize<Told> line |> Result.defaultWith failwith)
|> List.randomShuffleWith (Random 3893)
|> List.mapi (fun index told ->
    let line name words = if words = "" then $"{name}: (none)" else $"{name}: {words}"

    String.concat
        "\n"
        [ $"=== f%02d{index + 1}"
          line "KIND" told.Kind
          line "FOES" told.Foes
          line "WAY" told.Way
          line "TAKEN" told.Taken
          line "HEROES AFTER" told.Heroes
          line "THE PLAYER WROTE" told.Input
          $"THE PAGE:\n{told.Page}\n" ])
|> String.concat "\n"
|> fun text -> File.WriteAllText(args[2], text)
