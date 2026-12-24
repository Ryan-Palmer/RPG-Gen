// The packs the two blind readers open (#373-#375): `dotnet fsi pack.fsx <out folder> <head runs> <new runs>`, runs with commas between.
// For each page of redraw.json: `<id>-1.png`, `<id>-2.png` (which arm is which: redraw.json) and `<id>.txt`. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, head, fresh =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; out; head; fresh ] -> out, head.Split ',', fresh.Split ','
    | _ -> failwith "pack.fsx <out folder> <head runs> <new runs>"

let stories =
    Images.readSet (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/images/setting.jsonl"))
    |> Result.defaultWith failwith
    |> List.map (fun (scenario, _, pages) -> scenario, pages)
    |> Map.ofList

let picture (runs: string array) (scenario: string) number =
    runs
    |> Array.map (fun run -> Path.Combine(@"I:\Repos\RPGGen\evals\runs", run, "stories", scenario, "pages", $"{number}.png"))
    |> Array.find File.Exists

let clock (GameTime minutes) = $"{minutes % 1440 / 60:D2}:{minutes % 60:D2}"

Directory.CreateDirectory out |> ignore

for row in JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "redraw.json"))).RootElement.EnumerateArray() do
    let id, scenario, number = row.GetProperty("Id").GetInt32(), string (row.GetProperty "Scenario"), row.GetProperty("Page").GetInt32()
    let one, two = if string (row.GetProperty "One") = "head" then head, fresh else fresh, head
    File.Copy(picture one scenario number, Path.Combine(out, $"{id}-1.png"), true)
    File.Copy(picture two scenario number, Path.Combine(out, $"{id}-2.png"), true)

    let pages = stories[scenario]
    let page = pages |> List.find (fun page -> page.Number = number)
    let world = PlayersView.world (pages |> List.filter (fun other -> other.Number <= number)) (Illustrate.worldAt pages number)

    File.WriteAllLines(
        Path.Combine(out, $"{id}.txt"),
        [ $"TIME: {clock world.Clock}. WEATHER: {world.Weather}."
          match World.tryLocation world.PartyLocation world with
          | Some place -> $"PLACE: {place.Name}. {place.Description}"
          | None -> "PLACE: ?"
          "PEOPLE HERE:"
          for character in PlayersView.present world do
              let party = if List.contains character.Id world.Party then "party" else "with them"
              $"- {character.Name} ({party}; {character.Life}): {Illustrate.looks character}"
          $"THE PLAYER WROTE: {page.Input}"
          "THE PAGE SAYS:"
          page.Narration ]
    )

printfn "packed"
