/// #296, no model: how well `Deaths.isPlain` agrees with blind readers.
///   dotnet fsi spikes/plain-death-296/plain.fsx <folder with told-*.txt> <answers.tsv>...
/// Missed: the readers were left in doubt and the check says the page is plain, so code would add nothing. Doubled: the page
/// was plain to the readers and code adds its sentence all the same.
#load "../refs.fsx"

open System.IO
open RPGGen.Core

let folder, answerFiles = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2..]

let answers =
    answerFiles
    |> Seq.collect File.ReadLines
    |> Seq.map _.Split('\t')
    |> Seq.filter (fun cells -> cells.Length > 1)
    |> Seq.groupBy (fun cells -> cells[0].Trim())
    |> Seq.map (fun (id, rows) -> id, rows |> Seq.countBy (fun cells -> cells[1].Trim()) |> Seq.maxBy snd |> fst)
    |> Map.ofSeq

let someone = (Setup.opening RPGGen.Engine.Samples.compass |> Result.defaultWith (failwithf "%A") |> Evolve.fold Evolve.empty).Characters[CharacterId "mira"]

let entries =
    Directory.GetFiles(folder, "told-*.txt")
    |> Array.filter (fun file -> not (file.Contains "third"))
    |> Array.toList
    |> List.collect (fun file ->
        File.ReadAllText(file).Replace("\r", "").Split "===== "
        |> Array.toList
        |> List.filter (fun entry -> entry.Trim() <> "")
        |> List.map (fun entry ->
            let head = entry[.. entry.IndexOf '\n' - 1]
            let cells = head.Split " | "
            cells[0], cells[1].Trim(), entry[entry.IndexOf '\n' + 1 ..]))

let judged =
    entries
    |> List.map (fun (id, name, text) ->
        id, answers[id] = "YES", Deaths.isPlain text { someone with Name = name; Id = CharacterId(name.ToLowerInvariant()) })

let count told plain = judged |> List.filter (fun (_, isTold, isPlain) -> isTold = told && isPlain = plain)
let ids rows = rows |> List.map (fun (id, _, _) -> id) |> String.concat " "
printfn $"in doubt: {(count false false).Length} get the sentence, missed {(count false true).Length}: {ids (count false true)}"
printfn $"plain: {(count true true).Length} left as they are, doubled {(count true false).Length}: {ids (count true false)}"
