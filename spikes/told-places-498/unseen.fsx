#load "lines-of.fsx"
open System.IO
open RPGGen.Engine
open ``Lines-of``
let folder = ".run/told498/step1"
let read name = File.ReadAllText $"{folder}/{name}.json" |> Json.deserialize<Case list> |> Result.defaultWith failwith
let written = File.ReadAllLines $"{folder}/author.tsv" |> Array.map (fun l -> let r = l.Split '\t' in r[0], r[1].Trim()) |> Array.filter (fun (_, l) -> l <> "SKIP") |> Map.ofArray
let spots = read "spots" |> List.choose (fun c -> written.TryFind c.Id |> Option.map (fun line -> { c with Input = line }))
File.WriteAllText($"{folder}/unseen.json", Json.serialize (spots @ read "ordinary"))
printfn "%d spots, %d ordinary" spots.Length (read "ordinary").Length
