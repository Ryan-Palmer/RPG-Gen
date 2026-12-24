// #322, #317: saved pages whose act was refused as an attack on nobody though no blow is struck, and pages where the
// party's own act began a fight. One line each: run, story, page, actor, how it ended, intent, the player's words. No model.
// Usage: dotnet fsi spikes/ready-322/candidates.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let mark = "no attack is made: nobody here is its target"

for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
    let path = Path.Combine(run, "pages.jsonl")

    if File.Exists path && File.ReadLines path |> Seq.exists (fun line -> line.Contains mark || line.Contains "\"FightBegan\"") then
        match Images.readSet path with
        | Error error -> eprintfn "%s: %s" run error
        | Ok stories ->
            for name, seed, pages in stories do
                let party = (Evolve.ofPages pages).Party

                for page in pages do
                    for action in page.Actions |> List.filter (fun action -> List.contains action.Actor party) do
                        let ended =
                            match action.Kind with
                            | Impossible reason when reason.StartsWith mark -> Some "refused"
                            | Attack _ when page.Events |> List.exists _.IsFightBegan && page.Round = Some 1 -> Some "fight"
                            | _ -> None

                        match ended with
                        | Some ended ->
                            [ Path.GetFileName run |> string
                              $"{name}/{seed}"
                              string page.Number
                              Id.character action.Actor
                              ended
                              action.Intent
                              page.Input.ReplaceLineEndings " " ]
                            |> String.concat "\t"
                            |> printfn "%s"
                        | None -> ()
