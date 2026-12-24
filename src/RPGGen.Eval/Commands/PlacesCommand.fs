/// The `places` command: what a place is, for the map (PlaceSet, #349).
module RPGGen.Eval.PlacesCommand

open System.IO

/// `places [--set blind] [--repeats N] --label L`: prints and saves ids and kinds, never a place's words.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = PlaceSet.load (Path.Combine(Context.repoRoot, "evals", "places", set + ".json"))
        let! run = SetRun.start "places" set $"{items.Length} places" repeats label
        let! outcomes = items |> SetRun.ask run (PlaceSet.ask run.Engine)

        let missed =
            outcomes
            |> List.filter (PlaceSet.right >> not)
            |> List.map (fun outcome ->
                let said = outcome.Said |> Option.map string |> Option.defaultValue "no answer"
                let wanted = outcome.Wanted |> List.map string |> String.concat " or "
                $"{outcome.Id}: {said}, wanted {wanted}")
            |> List.countBy id
            |> List.map (fun (line, count) -> $"{line} (x{count})")

        let marks = PlaceSet.marks outcomes

        let before =
            let keys =
                items
                |> List.choose (fun item -> item.KindsBefore |> Option.map (fun kinds -> item.Id, kinds))
                |> Map.ofList

            if keys.IsEmpty then
                []
            else
                outcomes
                |> List.map (fun outcome ->
                    { outcome with
                        Wanted = keys[outcome.Id] })
                |> PlaceSet.marks

        return
            SetRun.finish
                run
                marks
                {| Missed = missed
                   Marks = marks
                   MarksByTheOldKey = before |}
    }
