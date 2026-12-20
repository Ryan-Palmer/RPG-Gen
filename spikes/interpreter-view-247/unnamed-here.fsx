// #247 review fix 4, offline: on how many saved turn pages an arc-made person no words named stands at the party's
// place as the page begins (so the Interpreter cannot name them), and whether the player's words seem to address
// them (a word of their Visual in the input). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/interpreter-view-247/unnamed-here.fsx <run folder> [...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let rows =
    [ for folder in runs do
          match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
          | Error error -> failwith error
          | Ok stories ->
              for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before
                          let unknown = PlayersView.unrevealed before "" world

                          for character in World.present world do
                              if unknown.Contains(EntityRef.Character character.Id) then
                                  yield $"{System.IO.Path.GetFileName folder} {scenario}/{seed} p{page.Number}", character.Name, character.Visual, page.Input ]

printfn "pages with an unnamed arc person at the party's place: %d" (rows |> List.map (fun (where, _, _, _) -> where) |> List.distinct |> List.length)

for where, name, look, input in rows do
    printfn "  %s: %s (%s) | %s" where name look input
