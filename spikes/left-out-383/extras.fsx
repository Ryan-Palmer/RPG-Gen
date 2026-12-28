// #383: who is not in the Narrator's request, and the foes' answers weighted by how many pages each foe is left out on. No model.
// dotnet fsi extras.fsx <rows.tsv> <folder with the readers' lines>
open System.IO

let cells (path: string) = File.ReadAllLines path |> Array.map _.Split('\t') |> List.ofArray
let rows = cells fsi.CommandLineArgs[1] |> List.tail
let folder = fsi.CommandLineArgs[2]
let hidden = rows |> List.filter (fun row -> row[8] = "False")

for attitude, these in hidden |> List.groupBy (fun row -> row[5]) do
    let toldBefore = these |> List.filter (fun row -> row[14] <> "-1") |> List.length
    let onPage = these |> List.filter (fun row -> row[11] = "True") |> List.length
    printfn "not in the request, %s: %d; told by name on an earlier page %d; on this page %d" attitude these.Length toldBefore onPage

let answers (reader: string) =
    [ for part in 1..3 do
          for line in File.ReadAllLines(Path.Combine(folder, $"{reader}{part}.txt")) do
              let parts = line.Split '|' |> Array.map _.Trim()
              parts.[0], parts ]
    |> Map.ofList

let a, b = answers "a", answers "b"
let isOf (run, story, id) (row: string array) = row[0] = run && row[1] = story && row[3] = id
let foes = cells (Path.Combine(__SOURCE_DIRECTORY__, "key.tsv")) |> List.filter (fun row -> row[1] = "foe")

let group (case: string) =
    let one, two = a.[case], b.[case]
    if one[1] <> two[1] then "readers differ"
    elif one[1] = "YES" then "told in other words"
    elif one[2] <> two[2] then "readers differ"
    elif one[3] = "MISSED" && two[3] = "MISSED" then "a fault"
    else one[2]

let weighed =
    foes
    |> List.map (fun row ->
        let pages = rows |> List.filter (fun one -> isOf (row[2], row[3], row[5]) one && one[8] = "True" && one[11] = "False" && one[5] = "Hostile") |> List.length
        group row[0], pages)

for name, these in weighed |> List.groupBy fst do
    printfn "%-22s foes %2d, their left-out pages %3d" name these.Length (these |> List.sumBy snd)
printfn "all: foes %d, pages %d" weighed.Length (weighed |> List.sumBy snd)
