// The 40 places of step B (#507) with their two lines, one file for both arms. No model.
//   dotnet fsi spikes/earned-507/places.fsx <spots.jsonl> <lines.tsv> <ids.txt> <out.jsonl>     (needs the new build)
// The saved stories know no telling: a truth earned before the last three pages, which head's note no longer holds, counts
// as told, so both arms' notes hold the same truths.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Spot = { Id: string; Truth: string; Run: string; Story: string; Pages: Page list }

let chosen = File.ReadAllLines fsi.CommandLineArgs[3] |> Set.ofArray

let lines =
    File.ReadAllLines fsi.CommandLineArgs[2]
    |> Array.map _.Split('\t')
    |> Array.filter (fun parts -> parts.Length = 4)
    |> Array.map (fun parts -> parts[0], parts)
    |> Map.ofArray

let places =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
          let spot = Json.deserialize<Spot> line |> Result.defaultWith failwith

          if chosen.Contains spot.Id then
              let notebook = (Evolve.ofPages spot.Pages).Notebook

              let known =
                  { notebook with
                      Secrets =
                          notebook.Secrets
                          |> List.map (fun secret ->
                              match secret.EarnedOn with
                              | Some page when secret.Truth <> spot.Truth && spot.Pages.Length - page > 3 ->
                                  { secret with ToldOn = Some page }
                              | _ -> secret) }

              let pages =
                  spot.Pages
                  |> List.mapi (fun index page -> if index = spot.Pages.Length - 1 then { page with Plotted = Some known } else page)

              let waits = Notebook.waiting (Evolve.ofPages pages)
              if not (List.contains spot.Truth waits) then failwith $"{spot.Id} does not wait"
              let parts = lines[spot.Id]

              {| Id = spot.Id; Truth = spot.Truth; Person = parts[1]; Ask = parts[2]; Other = parts[3]; Pages = pages |} ]

File.WriteAllLines(fsi.CommandLineArgs[4], places |> List.map Json.serialize)
printfn $"{places.Length} places"
