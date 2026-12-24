// #327 offline: a rolled name generator tried before it is proposed. Names are built from two parts per people, by a
// seeded roll; this counts how often two worlds of 7 people share a name word, and how many whole names exist.
// Usage: dotnet fsi spikes/world-first-327/names.fsx
open System
let starts = "Al Bar Bel Bre Cor Dag Dor Ed El Fen Gar Gis Had Hel Ib Is Jor Kes Lor Mar Mel Nor Od Os Per Quil Ros Sab Tam Tor Ul Var Wen Yor Zel".Split ' '
let ends = "a an ard as bert da den dis dra eth fred gar go ic id iel in is ka la lin lo mar mund na nor o ra ric ro sa sten ta tha vin wen win wyn".Split ' '
let all = [| for first in starts do for last in ends -> first + last |]
let rng = Random 327
let world () = Array.init 7 (fun _ -> rng.GetItems(all, 1)[0]) |> Set.ofArray
let worlds = Array.init 600 (fun _ -> world ())
let pairs = [ for i in 0 .. 599 do for j in i + 1 .. 599 -> if Set.isEmpty (Set.intersect worlds[i] worlds[j]) then 0.0 else 1.0 ]
printfn $"{all.Length} names; two worlds of 7 share one: {100.0 * List.average pairs:F1}%%"
printfn $"""a sample: {String.Join(", ", rng.GetItems(all, 24))}"""
