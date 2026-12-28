/// #288, docs/design/act-holds.md: the two readers' marks against the key.
/// dotnet fsi spikes/act-end-288/score.fsx <key.tsv> <reader 1.tsv> <reader 2.tsv>
open System.IO

let private key = fsi.CommandLineArgs[1]

let private read (file: string) =
    File.ReadAllLines file
    |> Array.map (fun line -> line.Split '\t')
    |> Array.filter (fun cells -> cells.Length >= 6 && System.Int32.TryParse(cells[0]) |> fst)
    |> Array.map (fun cells -> int cells[0], cells)
    |> Map.ofArray

let private first = read fsi.CommandLineArgs[2]
let private second = read fsi.CommandLineArgs[3]

let private items =
    [ for line in File.ReadAllLines key do
          let cells = line.Split '\t'
          let arm, path = cells[1], cells[2]

          // The head arm has only today's path, whatever a page of it looks like.
          let group =
              if arm = "head" then "head, today"
              elif path = "eventdue" then "new, found due"
              else $"new rule ({path})"

          yield int cells[0], group ]

let private yes (cells: string array) (column: int) = cells[column].Trim().ToUpper() = "Y"

let private marks = [ 1, "TOLD"; 2, "LEAVING"; 3, "FIGHT"; 4, "DROPPED"; 5, "LOSTLINE" ]

let private report (label: string) (numbers: int list) =
    printfn $"{label}: {numbers.Length} pages"

    for column, name in marks do
        let both = numbers |> List.filter (fun n -> yes first[n] column && yes second[n] column)

        let either = numbers |> List.filter (fun n -> yes first[n] column || yes second[n] column)

        let listed = if name = "TOLD" then numbers |> List.except both else both

        printfn $"  {name}: both {both.Length}, either {either.Length}; {listed}"

printfn $"read: {first.Count} and {second.Count} of {items.Length}"

let private newRule = items |> List.filter (fun (_, group) -> group.StartsWith "new rule")

report "new rule, all" (List.map fst newRule)

for group, found in items |> List.groupBy snd do
    report group (List.map fst found)
