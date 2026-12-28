// The pages of a played run on which a danger struck, for blind readers (#570, mark 6). No model.
// Usage: dotnet fsi spikes/danger-ends-570/strikes.fsx <run folder name> <out.json>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private args = fsi.CommandLineArgs |> Array.skip 1

let private startOf (scenario: string) =
    let file = Path.Combine("evals/scenarios/danger-ends", scenario + ".json")
    JsonDocument.Parse(File.ReadAllText file).RootElement.GetProperty("from").GetProperty("Page").GetInt32()

let private cases =
    [ for scenario, seed, pages in Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", args[0], "pages.jsonl")) |> Result.defaultValue [] do
          let start = startOf scenario

          for page in pages do
              // A strike ends a page that was no round; a fight on a round page was begun by the party.
              if page.Number > start && page.Round.IsNone && page.Events |> List.exists _.IsFightBegan then
                  let before = pages |> List.filter (fun one -> one.Number < page.Number)
                  let world = Evolve.ofPages before

                  match world.Notebook.Danger with
                  | Some danger when danger.Stage.IsStriking ->
                      let told (one: Page) = $"The player wrote: {one.Input}\nThe page: {one.Narration}"
                      let last = before |> List.rev |> List.truncate 3 |> List.rev |> List.map told |> String.concat "\n\n"
                      {| Id = $"{args[0]} {scenario}/{seed} p{page.Number}"
                         Text = $"Foe: {world.Characters[danger.Foe].Name}\n\n{last}\n\nTHE LAST PAGE, after which a fight begins:\n{told page}" |}
                  | _ -> () ]

File.WriteAllText(args[1], JsonSerializer.Serialize cases)
printfn "%d strikes" cases.Length
