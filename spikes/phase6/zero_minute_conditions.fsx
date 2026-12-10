// #131: accepted AddCondition ops with 0 minutes (Prone aside: it never had a timer) in a saved story run (kept "until removed" by (a)), and whether
// each condition is still on the character at the story's last page, and for how many pages it stayed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/phase6/zero_minute_conditions.fsx <run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let report (folder: string) =
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Runner.SavedPage> line with
            | Ok saved -> saved
            | Error error -> failwith error)
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)

    let rows =
        stories
        |> List.collect (fun ((scenario, seed), saved) ->
            let pages = saved |> List.map _.Page

            let worlds =
                pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

            [ for index in 1 .. pages.Length - 1 do
                  let page = pages[index]
                  let rejected = page.Rejected |> List.map _.Op

                  for op in page.Requested do
                      match op with
                      | AddCondition(who, condition, Some 0) when condition <> Prone && not (List.contains op rejected) ->
                          let has (world: World) =
                              world.Characters.TryFind who
                              |> Option.exists (fun character -> character.Conditions.ContainsKey condition)

                          let stayed = worlds |> List.skip index |> List.takeWhile has |> List.length
                          let pc =
                              worlds[index].Characters.TryFind who
                              |> Option.exists (fun character -> character.Kind = PlayerCharacter)

                          yield scenario, seed, page.Number, Id.character who, condition, pc, stayed, has (List.last worlds), pages.Length - 1 - index
                      | _ -> () ])

    printfn "%s: %d accepted zero-minute conditions" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) rows.Length

    for scenario, seed, number, who, condition, pc, stayed, atEnd, left in rows do
        printfn
            "  %s s%d p%d %s %A%s: on for %d page(s)%s (pages after it: %d)"
            scenario seed number who condition (if pc then " (PC)" else "") stayed (if atEnd then ", still on at the end" else "") left

for folder in fsi.CommandLineArgs |> Array.tail do
    report folder
