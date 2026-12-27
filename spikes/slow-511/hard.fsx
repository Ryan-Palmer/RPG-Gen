// #511: how hard two blind readers call the looks, by the DC that the game set. No model.
//   dotnet fsi spikes/slow-511/hard.fsx <hard-key.jsonl> <answers e.jsonl> <answers f.jsonl>
#load "../refs.fsx"

open RPGGen.Engine
open RPGGen.Eval

type Key = { Id: int; Dc: int; Check: string }
type Answer = { Id: int; Hard: string; Why: string }

let read file = Jsonl.read file |> Result.defaultWith failwith
let keys: Key list = read fsi.CommandLineArgs[1]
let answers index = read fsi.CommandLineArgs[index] |> List.map (fun (answer: Answer) -> answer.Id, answer.Hard) |> Map.ofList
let first, second = answers 2, answers 3
let agree = keys |> List.filter (fun key -> first[key.Id] = second[key.Id]) |> List.length
printfn $"{keys.Length} looks; the readers agree on {agree}"

for dc, some in keys |> List.groupBy _.Dc |> List.sort do
    let both hard = some |> List.filter (fun key -> first[key.Id] = hard && second[key.Id] = hard) |> List.length
    let one hard = some |> List.filter (fun key -> first[key.Id] = hard || second[key.Id] = hard) |> List.length
    let ordinary, middle, hard = both "ordinary", both "some", both "hard"
    let atLeast = one "ordinary"
    printfn $"DC {dc}: {some.Length} looks; both say ordinary {ordinary}, something hinders {middle}, hard {hard}; at least one says ordinary {atLeast}"
