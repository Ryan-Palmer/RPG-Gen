// #499: the two readers' answers together. No model. dotnet fsi tally.fsx
open System.IO
type Read = { At: string; Try: bool; Fair: bool; Back: bool }
let file name = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, name)) |> Array.filter (fun l -> l <> "") |> Array.map (_.TrimEnd('\r').Split('\t')) |> List.ofArray
let reader names =
    names |> List.collect file
    |> List.map (fun r -> r[0], { At = r[1].Trim(); Try = r[2].StartsWith 'G'; Fair = r[3].StartsWith 'Y'; Back = r[4].StartsWith 'Y' }) |> Map.ofList
let one, two = reader [ "read-1a.tsv"; "read-2a.tsv" ], reader [ "read-1b.tsv"; "read-2b.tsv" ]
let keys = file "key.tsv"
for kind in [ "older"; "recent"; "all" ] do
    let looks = keys |> List.filter (fun r -> kind = "all" || r[1] = kind) |> List.map (fun r -> one[r[0]], two[r[0]], r[3])
    let count test = looks |> List.filter test |> List.length
    let known read = read.At <> "NONE"
    let both test (a, b, _) = test a && test b
    let either test (a, b, _) = test a || test b
    printfn $"{kind}: {looks.Length} looks"
    printfn $"  at a known thing: both {count (both known)}, either {count (either known)}; fair too, by both {count (both (fun r -> known r && r.Fair))}; a try, by either {count (fun l -> both known l && either _.Try l)}"
    printfn $"  taken back: both {count (both _.Back)}, either {count (either _.Back)}; at a known thing and fair {count (fun l -> either _.Back l && both (fun r -> known r && r.Fair) l)}"
    printfn $"""  code's target a thing: {count (fun (_, _, thing) -> thing <> "-")}, at a known thing {count (fun (a, b, thing) -> thing <> "-" && known a && known b)}"""
