/// #296, no model: the pages of deaths.fsx with the sentence code now adds, for blind readers again.
///   dotnet fsi spikes/plain-death-296/after.fsx <folder of deaths.fsx> <out folder>
/// Writes after.txt (every page as it now reads) and ends.txt (only pages with a sentence added). The story's seed is not in
/// a saved run, so each page takes the next telling.
#load "../refs.fsx"

open System.IO
open RPGGen.Core

let folder, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let someone = (Setup.opening RPGGen.Engine.Samples.compass |> Result.defaultWith (failwithf "%A") |> Evolve.fold Evolve.empty).Characters[CharacterId "mira"]

let pages =
    Directory.GetFiles(folder, "told-*.txt")
    |> Array.toList
    |> List.collect (fun file -> File.ReadAllText(file).Replace("\r", "").Split "===== " |> Array.toList)
    |> List.filter (fun entry -> entry.Trim() <> "")
    |> List.mapi (fun index entry ->
        let head, text = entry[.. entry.IndexOf '\n' - 1], entry[entry.IndexOf '\n' + 1 ..].Trim()
        let name = head.Split(" | ")[1]
        let added = Deaths.lastWord (uint64 index) [] [ { someone with Name = name; Id = CharacterId(name.ToLowerInvariant()) } ] text
        head, text, added)

Directory.CreateDirectory out |> ignore
let whole (head, text, added) = [ $"===== {head}"; text + (added |> Option.map (fun sentence -> "\n\n" + sentence) |> Option.defaultValue ""); "" ]
File.WriteAllLines(Path.Combine(out, "after.txt"), pages |> List.collect whole)
File.WriteAllLines(Path.Combine(out, "ends.txt"), pages |> List.filter (fun (_, _, added) -> added.IsSome) |> List.collect whole)
printfn $"{pages.Length} pages, {pages |> List.filter (fun (_, _, added) -> added.IsSome) |> List.length} with a sentence added"
