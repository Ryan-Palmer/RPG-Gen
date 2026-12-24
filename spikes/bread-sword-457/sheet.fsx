// #457, mark 1: the blind reader's sheet. Every distinct unspoken handover between heroes, mixed with as many spoken ones, in a random order.
//   dotnet fsi spikes/bread-sword-457/sheet.fsx <runs folder> <first day> <out folder>
#load "between.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open Between

let folder = fsi.CommandLineArgs[3]
Directory.CreateDirectory folder |> ignore

let rows =
    handovers
    |> List.distinctBy (fun found -> found.Page.Input, found.Page.Beat, found.Item.Id)
    |> List.sortBy (fun found -> found.Saved.Run, found.Saved.Key, Id.item found.Item.Id)
    |> Array.ofList

Random(457).Shuffle rows

let write name lines = File.WriteAllLines(Path.Combine(folder, name), Array.ofSeq lines)

write "sheet.jsonl" (rows |> Seq.mapi (fun index found ->
    JsonSerializer.Serialize
        {| n = index + 1
           player = found.Page.Input
           acts = found.Page.Actions |> List.map _.Intent
           plan = found.Page.Beat
           thing = found.Item.Name
           from = found.Giver.Name
           toward = found.Taker.Name |}))

write "key.jsonl" (rows |> Seq.mapi (fun index found ->
    JsonSerializer.Serialize {| n = index + 1; run = found.Saved.Run; key = found.Saved.Key; told = found.Told; dead = found.Giver.Life.IsDead |}))
printfn "%d rows" rows.Length
