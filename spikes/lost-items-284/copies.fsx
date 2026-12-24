/// #284, offline: what the ops did with heroes' own items, on every saved turn page. Copies: an accepted CreateItem on the ground
/// under the exact name of a thing a hero holds. Given a second argument, writes each copy out for reading.
///   dotnet fsi spikes/lost-items-284/copies.fsx <since, e.g. 20261217> [out file]
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open RPGGen.Core
open Pages

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let turns = load (fun name -> String.CompareOrdinal(name, args[0]) >= 0)
let live (item: Item) = not (item.Tags.Contains "destroyed")
let same (one: string) (other: string) = one.Trim().ToLowerInvariant() = other.Trim().ToLowerInvariant()

let held (turn: Turn) =
    turn.Before.Party |> List.collect (fun who -> World.itemsHeldBy who turn.Before |> List.filter live |> List.map (fun item -> who, item))


let copies (turn: Turn) =
    turn.Accepted
    |> List.collect (function
        | CreateItem spec ->
            let (Destination target) = spec.Destination
            let place = target = "here" || turn.Before.Locations.ContainsKey(LocationId target)
            if place then held turn |> List.filter (fun (_, item) -> same item.Name spec.Name) |> List.truncate 1 |> List.map (fun (who, item) -> who, item, spec) else []
        | _ -> [])

let owned (turn: Turn) id = held turn |> List.exists (fun (_, item) -> item.Id = id)

let count test = turns |> List.filter (fun turn -> turn.Accepted |> List.exists (test turn)) |> List.length
printfn "%d turn pages in %d runs" turns.Length (turns |> List.distinctBy _.Run).Length
printfn "pages: a hero's item left in a place %d; destroyed %d" (count (fun turn -> function
    | TransferItem(id, Destination target) -> owned turn id && (target = "here" || turn.Before.Locations.ContainsKey(LocationId target))
    | _ -> false)) (count (fun turn -> function
    | DestroyItem(id, _) -> owned turn id
    | _ -> false))

let found = turns |> List.collect (fun turn -> copies turn |> List.map (fun copy -> turn, copy))
printfn "copies of a hero's own item on the ground: %d" found.Length

match args |> List.tryItem 1 with
| None -> ()
| Some path ->
    File.WriteAllLines(path, found |> List.mapi (fun index (turn, (who, item, spec)) ->
        $"## {index + 1} {turn.Run} {turn.Scenario} s{turn.Seed} p{turn.Page.Number} round {turn.Page.Round.IsSome}\nHOLDS {Id.character who}: {item.Name} x{item.Quantity}\nCREATES {spec.Name} x{spec.Quantity}: {spec.Description}\nPLAYER {turn.Page.Input}\nBEAT {turn.Page.Beat}\nSUMMARY {turn.Page.Summary}\n"))
