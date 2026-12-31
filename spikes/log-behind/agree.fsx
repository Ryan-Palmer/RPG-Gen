// docs/design/log-behind-2.md, section 2: do two blind readers agree on which pages are behind? No model.
//   dotnet fsi spikes/log-behind/agree.fsx <folder in .run>      reads behind.tsv, read-S<n>.tsv and second-S<n>.tsv
open System
open System.IO

let folder = fsi.CommandLineArgs |> Array.last
let bare (name: string) = name.Trim().ToLowerInvariant().Replace("the ", "")

let rows (file: string) =
    File.ReadAllLines file
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun cells -> (cells[0], int cells[1]), cells[2 .. cells.Length - 3] |> Array.filter (fun cell -> cell <> "" && cell <> "-") |> Array.map bare |> Array.distinct)
    |> Map.ofArray

let log = File.ReadAllLines(Path.Combine(folder, "behind.tsv")) |> Array.map (fun line -> let cells = line.Split '\t' in (cells[0], int cells[1]), cells[3]) |> Map.ofArray

let state key heroes =
    match heroes with
    | [| one: string |] when one.StartsWith "at " -> if one.Substring 3 = bare log[key] then "agree", "" else "behind", one.Substring 3
    | [| one |] -> one.Split(' ')[0], ""
    | _ -> "parted", ""

let both =
    [ for file in Directory.GetFiles(folder, "second-S*.tsv") do
          let second, first = rows file, rows (file.Replace("second-", "read-"))
          for KeyValue(key, heroes) in second do
              key, state key first[key], state key heroes ]

printfn "pages %d" both.Length
for (one, two), count in both |> List.countBy (fun (_, one, two) -> fst one, fst two) |> List.sort do printfn "first %s, second %s: %d" one two count
printfn "both behind at the same place: %d" (both |> List.filter (fun (_, one, two) -> fst one = "behind" && one = two) |> List.length)
for (story, page), one, two in both do if (fst one = "behind" || fst two = "behind") && one <> two then printfn "%s %d log %s: %A / %A" story page log[story, page] one two
