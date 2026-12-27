#load "lines-of.fsx"
open System.IO
open RPGGen.Engine
open ``Lines-of``
// dotnet fsi label-packet.fsx <out.md> <set.json>...   the entries in one order by hash, the kinds not told
let args = fsi.CommandLineArgs |> Array.tail
let cases = args |> Array.toList |> List.tail |> List.collect (fun file -> File.ReadAllText file |> Json.deserialize<Case list> |> Result.defaultWith failwith)
File.WriteAllText(args[0],
    cases |> List.sortBy (fun c -> sha $"label {c.Id}") |> List.map (fun c ->
        let lines = c.Lines |> List.mapi (fun i l -> $"{i + 1}. {l}") |> String.concat "\n"
        $"## {c.Id}\nThe heroes are at: {c.Here}\nThe player writes: {c.Input}\n{lines}\n") |> String.concat "\n")
printfn "%d entries" cases.Length
