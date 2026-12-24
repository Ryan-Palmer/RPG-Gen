// The packs the two blind readers open (#376-#378, docs/design/portraits.md): `dotnet fsi pack.fsx <out folder> <head run> <new run> [<pages>]`.
// For each of the 24 odd pages 1, 5 and 9, or those named, "3,7,11" (the even ones are the same to the pixel in both arms), in a mixed order: `<id>-1.png`, `<id>-2.png` and `<id>.txt`; `<out folder>-key.json` says which arm is which. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, head, fresh, wanted =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; out; head; fresh ] -> out, head, fresh, [ 1; 5; 9 ]
    | [ _; out; head; fresh; pages ] -> out, head, fresh, pages.Split ',' |> Array.map int |> List.ofArray
    | _ -> failwith "pack.fsx <out folder> <head run> <new run> [<pages>]"

let picture run scenario number =
    Path.Combine(@"I:\Repos\RPGGen\evals\runs", run, "stories", scenario, "pages", $"{number}.png")

let clock (GameTime minutes) =
    $"{minutes % 1440 / 60:D2}:{minutes % 60:D2}"

Directory.CreateDirectory out |> ignore

let stories =
    Images.readSet (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/images/setting.jsonl"))
    |> Result.defaultWith failwith

let key =
    [ for scenario, _, pages in stories do
          for page in pages do
              if List.contains page.Number wanted then
                  scenario, pages, page ]
    |> List.sortBy (fun (scenario, _, page) -> Illustrate.seedOf [ "376-order"; scenario; string page.Number ])
    |> List.mapi (fun index (scenario, pages, page) ->
        let id = index + 1

        let headFirst =
            Illustrate.seedOf [ "376-lot"; scenario; string page.Number ] / 8UL % 2UL = 0UL

        let one, two = if headFirst then head, fresh else fresh, head
        File.Copy(picture one scenario page.Number, Path.Combine(out, $"{id}-1.png"), true)
        File.Copy(picture two scenario page.Number, Path.Combine(out, $"{id}-2.png"), true)

        let shown = pages |> List.filter (fun other -> other.Number <= page.Number)
        let world = PlayersView.world shown (Illustrate.worldAt pages page.Number)

        File.WriteAllLines(
            Path.Combine(out, $"{id}.txt"),
            [ $"TIME: {clock world.Clock}. WEATHER: {world.Weather}."
              match World.tryLocation world.PartyLocation world with
              | Some place -> $"PLACE: {place.Name}. {place.Description}"
              | None -> "PLACE: ?"
              "PEOPLE HERE:"
              for character in PlayersView.present world do
                  let party =
                      if List.contains character.Id world.Party then
                          "party"
                      else
                          "with them"

                  $"- {character.Name} ({party}; {character.Life}): {Illustrate.looks character}"
              $"THE PLAYER WROTE: {page.Input}"
              "THE PAGE SAYS:"
              page.Narration ]
        )

        {| Id = id
           Scenario = scenario
           Page = page.Number
           One = if headFirst then "head" else "new"
           Cast =
            Illustrate.cast world (Illustrate.shotOf page world).Shot page.Cast
            |> List.map (_.Id >> Id.character)
           Heroes = world.Party |> List.map Id.character |})

File.WriteAllText(out + "-key.json", JsonSerializer.Serialize key)
printfn "packed %d; head first on %d" key.Length (key |> List.filter (fun row -> row.One = "head") |> List.length)
