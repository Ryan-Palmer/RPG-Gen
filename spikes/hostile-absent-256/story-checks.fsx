// #256 offline: the stored checks on saved story pages that this build's named-target check now refuses (a check with
// no target that a hostile verb aims at someone absent). Every stored action already passed the checks of the build
// that played it, so each hit is the new rule's. No model.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/hostile-absent-256/story-checks.fsx <runs folder> <story run> [<story run> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]

let storyRun (folder: string) =
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error _ -> 0, 0, []
    | Ok stories ->
        let checks =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      let checks = page.Actions |> List.filter _.Kind.IsCheck

                      if index > 0 && not checks.IsEmpty then
                          let before = pages |> List.take index
                          let view = Interpret.view (Evolve.ofPages before) before

                          for action in checks do
                              let now = Targets.refuseAbsent view.Seen.World view.Slice page.Input [ action ]
                              let named = not (Targets.absent view.Seen.World view.Slice page.Input).IsEmpty
                              yield $"{scenario}/{seed} p{page.Number}", page.Input, named, (List.exactlyOne now).Kind ]

        checks.Length,
        (checks |> List.filter (fun (_, _, named, _) -> named) |> List.length),
        checks
        |> List.choose (fun (where, input, _, kind) ->
            match kind with
            | Impossible reason -> Some(where, input, reason)
            | _ -> None)

let results =
    fsi.CommandLineArgs
    |> Array.skip 2
    |> Array.toList
    |> List.map (fun name -> name, storyRun (Path.Combine(root, name)))

for name, (count, named, hits) in results do
    printfn "%s: %d stored checks, %d naming someone absent, %d refused now" name count named hits.Length

    for where, input, reason in hits do
        printfn "  %s: %s -> %s" where input reason

printfn "total stored checks: %d" (results |> List.sumBy (fun (_, (count, _, _)) -> count))
