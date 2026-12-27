// #365: which of our lands lies beside which, by the hand-written rows. No model.
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
let rows = Regions.regions
let told = Lands.openings |> Map.keys |> Set.ofSeq
printfn $"{rows.Length} lands, {told.Count} with an opening"
for row in rows do
    let mark = if told.Contains row.Id then "*" else " "
    let ways = row.Ways |> List.map (fun way -> sprintf "%s -> %A" way.Text way.To) |> String.concat " | "
    printfn $"{mark}{row.Id} ({row.Places.Length} places; %A{row.Settings}): {ways}"
