// #276, offline: every first moment in saved runs when somebody the party has met could be given a tie (Ties.others): the
// story's pages up to it, the person, and the people they may be tied to. No model.
//   --show: print them (only for runs that are for tuning); without it, counts only.
//   --freeze <file>: write them, one line each. Refuses to overwrite: a frozen set stays as it is.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/ties-276/moments.fsx [--show] [--freeze <file>] <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let show = List.contains "--show" arguments
let freeze = arguments |> List.tryFindIndex ((=) "--freeze") |> Option.map (fun index -> arguments[index + 1])
let runs = arguments |> List.filter (fun argument -> not (argument.StartsWith "--") && Some argument <> freeze)

/// The first page of a story after which each person could be asked about, not in a fight.
let moments (pages: Page list) =
    let after = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    let _, found =
        List.zip pages after
        |> List.fold
            (fun (asked: Set<CharacterId>, found) (page, world) ->
                if world.Combat.IsSome then
                    asked, found
                else
                    let people =
                        Asked.company world
                        |> List.filter (fun person -> person.Attitude <> Hostile && not (asked.Contains person.Id))

                    let ready = people |> List.filter (fun person -> not (Ties.others world person).IsEmpty)
                    asked + Set.ofList (people |> List.map _.Id), found @ (ready |> List.map (fun person -> page.Number, person, world)))
            (Set.empty, [])

    found

let items =
    [ for run in runs do
          match Images.readSet (Path.Combine(run, "pages.jsonl")) with
          | Error error -> failwith $"{run}: {error}"
          | Ok stories ->
              let mine =
                  [ for scenario, seed, pages in stories do
                        for number, person, world in moments pages do
                            {| Key = $"{Path.GetFileName run}/{scenario}/{seed}/{Id.character person.Id}"
                               Scenario = scenario
                               Seed = seed
                               Person = person.Id
                               Others = Ties.others world person |> List.map _.Key
                               Pages = pages |> List.truncate (number + 1) |}, person, world ]

              printfn $"{Path.GetFileName run}: {mine.Length} moments in {mine |> List.distinctBy (fun (item, _, _) -> item.Scenario, item.Seed) |> List.length} of {stories.Length} stories; pages before it {mine |> List.map (fun (item, _, _) -> item.Pages.Length)}"
              yield! mine ]

if show then
    for item, person, world in items do
        let arc = world.Arc.Value
        printfn $"\n## {item.Key}: {person.Name}: {person.Concept} | {person.StatBlock} {person.Attitude}"
        for other in Ties.others world person do
            printfn $"   + {other.Name}: {other.Role} | {other.Wants}"

match freeze with
| Some file when File.Exists file -> failwith $"{file} exists: a frozen set stays as it is"
| Some file -> File.WriteAllLines(file, items |> List.map (fun (item, _, _) -> Json.serialize item))
| None -> ()
