// #519: what the readers say against what the state has, by group. No model.
//   dotnet fsi spikes/new-place-519/score.fsx <key.jsonl> <A.jsonl> <B.jsonl>
#load "../refs.fsx"

open RPGGen.Eval
open RPGGen.Engine

type Row = { Run: string; Story: string; Page: int; Thing: string; Said: string; Stored: string; StoredAt: string }
type Key = { Item: int; Group: string; Row: Row }
type Note = { Item: int; Where: string; Why: string }

let read path = Jsonl.read path |> Result.defaultWith failwith
let key: Key list = read fsi.CommandLineArgs[1]
let notes: Map<int, Note> list = [ for file in fsi.CommandLineArgs[2..] -> read file |> List.map (fun (note: Note) -> note.Item, note) |> Map.ofList ]

let both (item: Key) =
    match notes |> List.map (fun reader -> reader[item.Item].Where) with
    | [ one; two ] when one = two -> one
    | _ -> "they differ"

let agreed = key |> List.filter (fun item -> both item <> "they differ")
printfn $"agree on {agreed.Length} of {key.Length}"

for group, items in key |> List.groupBy _.Group |> List.sortBy fst do
    let counts = items |> List.countBy both |> List.sortByDescending snd |> List.map (fun (where, count) -> $"{where} {count}") |> String.concat ", "
    printfn $"{group} ({items.Length}): {counts}"

printfn "\nNot simply with them:"
for item in key |> List.sortBy _.Group do
    if both item <> "new" then
        let said = notes |> List.map (fun reader -> $"{reader[item.Item].Where} ({reader[item.Item].Why})") |> String.concat " | "
        let at = (item.Row.StoredAt.Split ':')[0]
        printfn $"{item.Item} [{item.Group[0]}] {item.Row.Run} {item.Row.Story} p{item.Row.Page} {item.Row.Thing}: {said} || state: {at}"
