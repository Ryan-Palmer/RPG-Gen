// The found clues behind the truths of step B's places, each with the page that counts as giving it (#507). No model.
//   dotnet fsi spikes/earned-507/place-clues.fsx <places.jsonl> <out.md>     (brief: clue-reader.md)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Place = { Id: string; Truth: string; Pages: Page list }

let cases =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
          let place = Json.deserialize<Place> line |> Result.defaultWith failwith

          for secret in (Evolve.ofPages place.Pages).Notebook.Secrets do
              if secret.Truth = place.Truth then
                  for index, clue in List.indexed secret.Clues do
                      match clue.FoundOn |> Option.bind (fun number -> place.Pages |> List.tryFind (fun page -> page.Number = number)) with
                      | Some page -> $"# {place.Id}-{index + 1}\nCLUE: {clue.Text}\nPlayer: {page.Input}\n\n{page.Narration.Trim()}\n\n"
                      | None -> () ]

File.WriteAllText(fsi.CommandLineArgs[2], String.concat "" cases)
printfn $"{cases.Length} clues"
