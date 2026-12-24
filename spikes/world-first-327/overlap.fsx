// #327, the roll with places: how much two plans of one world share, by the number of places rolled (#364's 151 rows). No model.
// Usage: dotnet fsi spikes/world-first-327/overlap.fsx
#load "../refs.fsx"
#load "settings.fsx"

open System
open RPGGen.Core
open RPGGen.Core.Tables

let rowsOf (settings: Set<Rows.Setting>) (needs: Set<Rows.Need>) =
    Places.places |> List.filter (fun row -> Rows.suits row.Settings settings && Rows.allowed row.Needs needs) |> List.toArray

let share (picked: int) (rows: 'a array) =
    let rng = Random 327
    let draw () = (let order = Array.copy rows in rng.Shuffle order; order |> Array.truncate picked |> Set.ofArray)
    List.init 2000 (fun _ -> float (Set.intersect (draw ()) (draw ())).Count) |> List.average

for id, settings, needs in Settings.worlds do
    let rows = rowsOf (Set.ofList settings) (Set.ofList needs) |> Array.map _.Name
    let shown = [ 5; 6; 7; 8; 14 ] |> List.map (fun picked -> $"{picked}: {share picked rows:F1}") |> String.concat "  "
    printfn $"{id,-11} {rows.Length,3} rows; places two plans share, of   {shown}"
