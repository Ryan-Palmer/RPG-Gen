// #258, offline: would the replay (rewrite.fsx) keep a look for every person a run wrote one for? The step already wrote
// the look, so each is put back to plain first, as rewrite.fsx does. No model. Prints counts only, never the looks.
// Usage: dotnet fsi spikes/everyday-look-258/keeps.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

for source in fsi.CommandLineArgs |> Array.toList |> List.tail do
    match Images.readSet (Path.Combine(source, "pages.jsonl")) with
    | Error error -> eprintfn "%s" error
    | Ok stories ->
        let results =
            [ for _, _, pages in stories do
                  for index, page in List.indexed pages do
                      let before = pages |> List.take (index + 1)

                      for event in page.Arced |> Option.defaultValue [] do
                          match event with
                          | LookWritten(target, _, _) when target.IsCharacter ->
                              let plain =
                                  Evolve.fold
                                      (Evolve.ofPages before)
                                      [ LookWritten(target, PlayersView.publicLook, PlayersView.publicLook) ]

                              yield PlayersView.lookWritten before plain target "A young man, slight, fair hair."
                          | _ -> () ]

        let kept = results |> List.filter Result.isOk |> List.length
        printfn "%s: %d of %d kept" (Path.GetFileName source) kept results.Length
