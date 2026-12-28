// #383, part 2: marks P1 and P3 from the two blind readers' lines and the key. No model.
// dotnet fsi readers.fsx <sheet folder>
open System.IO

let folder = fsi.CommandLineArgs[1]

let read (reader: int) =
    [ for part in [ "a"; "b" ] do
          for line in File.ReadAllLines(Path.Combine(folder, $"reader-{reader}{part}.txt")) do
              if line.Contains '|' then
                  let cells = line.Split '|' |> Array.map _.Trim()
                  (int cells[0], int cells[1]), (cells[2] = "H", cells[3] = "N") ]
    |> Map.ofList

let one, two = read 1, read 2

let key =
    [ for line in File.ReadAllLines(Path.Combine(folder, "key.tsv")) do
          let cells = line.Split '\t'
          int cells[0], (cells[1], cells[2]) ]
    |> Map.ofList

let pages = Set.intersect (Set.ofSeq one.Keys) (Set.ofSeq two.Keys)
printfn "pages read by both %d (reader 1 %d, reader 2 %d)" pages.Count one.Count two.Count

let both pick arm =
    pages |> Seq.filter (fun page -> fst key[fst page] = arm && pick one[page] && pick two[page]) |> List.ofSeq

printfn "the same answer on hanging: %d" (pages |> Seq.filter (fun page -> fst one[page] = fst two[page]) |> Seq.length)

for arm in [ "head"; "new" ] do
    let each (reader: Map<int * int, bool * bool>) = pages |> Seq.filter (fun page -> fst key[fst page] = arm && fst reader[page]) |> Seq.length
    printfn "%s: hanging by both %d (reader 1 %d, reader 2 %d); from nowhere by both %A" arm (both fst arm).Length (each one) (each two) (both snd arm |> List.map (fun (story, page) -> snd key[story], page))

for scenario in key.Values |> Seq.map snd |> Seq.distinct |> Seq.sort do
    let count arm = both fst arm |> List.filter (fun (story, _) -> snd key[story] = scenario) |> List.length
    printfn "%s head %d new %d" scenario (count "head") (count "new")
