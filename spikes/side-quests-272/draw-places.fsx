// Draws places without a trouble for the second blind set's towns (#272, docs/design/jobs-place.md section 11). No model.
// dotnet fsi spikes/side-quests-272/draw-places.fsx
// History: it ran at 63d159a5. `Jobs.places` takes the troubles too since then.
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"

open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

let lands =
    [ "blind2-01", [ Setting.Coast ]
      "blind2-02", [ Setting.City ]
      "blind2-03", [ Setting.Mountain; Setting.Under ]
      "blind2-04", [ Setting.Water ]
      "blind2-05", [ Setting.Farm ]
      "blind2-06", [ Setting.Wild ] ]

let free =
    Places.places
    |> List.filter (fun place -> Troubles.troubles |> List.forall (fun trouble -> trouble.Place <> place.Name))

lands
|> List.fold
    (fun used (town, settings) ->
        let drawn =
            Jobs.places (Rng.forKey 503UL 0 town) (Set.ofList settings) free
            |> List.filter (fun place -> not (List.contains place.Name used))
            |> List.truncate 8

        for index, place in List.indexed drawn do
            let mark = if index < 6 then "" else " (spare)"
            printfn "%s | %s%s | See: %s | Ask: %s" town place.Name mark place.See place.Ask

        used @ List.map _.Name drawn)
    []
|> ignore
