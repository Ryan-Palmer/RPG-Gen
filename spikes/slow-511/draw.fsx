// #511: is the Resolver's request of a look that the rule does not turn the same in both builds, letter for letter? Then the 40 looks of the test. No model.
//   dotnet fsi spikes/slow-511/draw.fsx <head requests.jsonl> <new requests.jsonl> <rows.jsonl> <set.jsonl>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval

type Taken = { Story: string; Number: int; Input: string; Request: string; Dice: string; SavedDice: string; Won: bool }
type Row = { Story: string; Number: int; Input: string; Scenario: string }
type Key = { Story: string; Number: int }

let read file = Jsonl.read file |> Result.defaultWith failwith
let head, now: Taken list * Taken list = read fsi.CommandLineArgs[1], read fsi.CommandLineArgs[2]
let rows: Row list = read fsi.CommandLineArgs[3]

let readLines =
    let keys: Key list = read (Path.Combine(__SOURCE_DIRECTORY__, "readers", "key.jsonl"))
    let keys = keys |> List.map (fun key -> key.Story, key.Number) |> Set.ofList
    rows |> List.filter (fun row -> keys.Contains(row.Story, row.Number)) |> List.map _.Input |> Set.ofList

let dice (taken: Taken) = taken.Dice.Replace(@"\n\nDICE:\n", "").Split(@"\n\n")[0]
let both = List.zip head now
let reached = both |> List.filter (fun (head, _) -> head.Request <> "")
printfn $"pages with a look {both.Length}; the turn reached the Resolver on {reached.Length}"

// The same dice as when the page was written: only then is the saved page's result today's result.
let sameDice = reached |> List.filter (fun (head, _) -> dice head = head.SavedDice.Replace("\n", @"\n"))
printfn $"with the dice of the saved page {sameDice.Length}"

let isTurned (head: Taken, now: Taken) = dice head <> dice now
let turned, others = reached |> List.partition isTurned
printfn $"the dice lines differ on {turned.Length}; on the {others.Length} others the request is the same on {others |> List.filter (fun (head, now) -> head.Request = now.Request) |> List.length}"

let lost = sameDice |> List.filter (fun (head, _) -> not head.Won)
let lostTurned = lost |> List.filter isTurned
let perception = lostTurned |> List.filter (fun (_, now) -> (dice now).Contains "Perception")
printfn $"nothing won on {lost.Length} pages; turned {lostTurned.Length}; of those with a Perception look {perception.Length}"

let rng = Random 511
let free = lostTurned |> List.map snd |> List.filter (fun taken -> not (readLines.Contains taken.Input))
let drawn = free |> List.map (fun taken -> rng.Next(), taken) |> List.sortBy fst |> List.map snd |> List.distinctBy (fun taken -> taken.Input.Trim().ToLowerInvariant())
printfn $"different lines that nobody has read {drawn.Length}"
let set = drawn |> List.truncate 40
File.WriteAllLines(fsi.CommandLineArgs[4], set |> List.map (fun taken -> let scenario = (rows |> List.find (fun row -> row.Story = taken.Story)).Scenario in Json.serialize {| Story = taken.Story; Number = taken.Number; Scenario = scenario; Checks = [ {| Look = true |} ] |}))
for taken in set do printfn $"{dice taken}"
