// The harmful casts outside a fight in the saved story runs whose answer lists somebody who is no foe, or the caster alone:
// what the act says, and who is struck. No model.
//   dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/read-magic/bystanders.fsx [first run stamp]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: int; Page: Page }

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261208"

let told (world: World) (page: Page) =
    if world.Combat.IsSome || page.Round.IsSome then
        []
    else
        [ for action in page.Actions do
              match action.Kind with
              | Cast(SpellId key, targets) when List.contains action.Actor world.Party ->
                  match Spells.tryFind key, List.choose world.Characters.TryFind targets with
                  | Some spell, people when Spells.harms spell && people |> List.exists (fun person -> person.Attitude <> Hostile) ->
                      let actor = world.Characters[action.Actor]
                      let ally (person: Character) = List.contains person.Id world.Party

                      let now =
                          match SpellAim.aim world actor ally action.Intent spell targets with
                          | Ok struck -> struck |> List.map Id.character |> String.concat "+" |> sprintf "at [%s]"
                          | Error why -> "refused: " + why

                      let who (person: Character) = $"{person.Name} ({person.Attitude})"
                      $"""{key} | {action.Intent} | {people |> List.map who |> String.concat ", "} | {now}"""
                  | _ -> ()
              | _ -> () ]

let read (path: string) =
    File.ReadAllLines path
    |> Array.filter ((<>) "")
    |> Array.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)

[ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
      let path = Path.Combine(run, "pages.jsonl")
      if not (run.Contains "blind") && String.Compare(Path.GetFileName run, from) > 0 && File.Exists path then
          for _, lines in read path |> Array.groupBy (fun line -> line.Scenario, line.Seed) do
              yield!
                  ((Evolve.empty, []), lines)
                  ||> Array.fold (fun (world, found) line ->
                      (try Evolve.fold world (Evolve.pageEvents line.Page) with _ -> world), told world line.Page @ found)
                  |> snd ]
|> List.countBy id
|> List.sort
|> List.iter (fun (line, count) -> printfn "%dx %s" count line)
