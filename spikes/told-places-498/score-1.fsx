// #498 step 1: the picks against two readers' labels. dotnet fsi score-1.fsx <answers.jsonl> <labels-1.tsv> <labels-2.tsv> [limit]
#r "../../.run/told498/bin/RPGGen.Core.dll"
#r "../../.run/told498/bin/RPGGen.Engine.dll"
open System
open System.IO
open RPGGen.Engine
type Answer = { Id: string; Kind: string; Shares: float list list }
let args = fsi.CommandLineArgs |> Array.tail
let answers = File.ReadLines args[0] |> Seq.map (Json.deserialize<Answer> >> Result.defaultWith failwith) |> Seq.toList
let labels (file: string) =
    File.ReadAllLines file |> Array.filter (fun l -> l.Contains '\t')
    |> Array.map (fun line ->
        let row = line.Trim().Split '\t'
        row[0], (if row[1].Trim() = "NONE" then Set.empty else row[1].Split ',' |> Array.map (fun n -> int (n.Trim()) - 1) |> Set.ofArray)) |> Map.ofArray
let one, two = labels args[1], labels args[2]
/// The pick: the line with the most odds over both orders, if "none" has at most 1 - `limit` in each; else none.
/// Two lines that say the same share the odds, so no single line needs a share of its own.
let pick limit (answer: Answer) =
    match answer.Shares with
    | [ a; b ] when not a.IsEmpty && not b.IsEmpty && 1.0 - List.last a >= limit && 1.0 - List.last b >= limit ->
        List.map2 (+) a b |> List.truncate (a.Length - 1) |> List.indexed |> List.maxBy snd |> fst |> Some
    | _ -> None
let known = answers |> List.filter (fun a -> one.ContainsKey a.Id && two.ContainsKey a.Id) |> List.sortBy _.Id
let spots = known |> List.filter (fun a -> not (Set.intersect one[a.Id] two[a.Id]).IsEmpty)
let plain = known |> List.filter (fun a -> one[a.Id].IsEmpty && two[a.Id].IsEmpty)
let split = known.Length - spots.Length - plain.Length
let cut = if args.Length > 4 then int args[4] else Int32.MaxValue
// The unseen marks: the first of each kind by key.
let spots' = spots |> List.filter (fun a -> cut = Int32.MaxValue || a.Kind = "spot") |> List.truncate cut
let plain' = plain |> List.filter (fun a -> cut = Int32.MaxValue || a.Kind = "ordinary") |> List.truncate cut
printfn "%d entries: %d with a line, %d with none, %d where the readers differ; scored %d and %d" known.Length spots.Length plain.Length split spots'.Length plain'.Length
let limits = if args.Length > 3 then [ float args[3] ] else [ 0.3; 0.5; 0.6; 0.7; 0.8; 0.9; 0.95; 0.98 ]
for limit in limits do
    let right = spots' |> List.filter (fun a -> match pick limit a with Some n -> (Set.union one[a.Id] two[a.Id]).Contains n | None -> false)
    let wrong = spots' |> List.filter (fun a -> match pick limit a with Some n -> not ((Set.union one[a.Id] two[a.Id]).Contains n) | None -> false)
    let false' = plain' |> List.filter (fun a -> (pick limit a).IsSome)
    printfn "limit %.1f: right %d, another line %d, none %d | a line where there is none: %d %A" limit right.Length wrong.Length (spots'.Length - right.Length - wrong.Length) false'.Length (false' |> List.map _.Id)
