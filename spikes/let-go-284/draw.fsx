/// #284, mark A1: the blind reader's sheet of ops that take a hero's thing. 120 of the rows the rule drops, by a fixed seed; every dropped row
/// since 22 December; and 40 rows it keeps, so that the sheet does not tell which are dropped. The dropped rows that are not on it go to rest.md.
///   dotnet fsi spikes/let-go-284/draw.fsx <out folder>
#load "rule.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Pages
open Rule

let out = fsi.CommandLineArgs[1]
let rows = takings |> List.indexed
let dropped, kept = rows |> List.partition (fun (_, (_, _, _, named)) -> not named)
let random = Random 284
let shuffled some = some |> List.map (fun row -> random.Next(), row) |> List.sortBy fst |> List.map snd
let drawn = shuffled dropped |> List.truncate 120
let isRecent (_, (turn: Turn, _, _, _)) = String.CompareOrdinal(turn.Run, "20261222") >= 0
let extra = dropped |> List.filter (fun row -> isRecent row && not (List.exists (fun other -> fst other = fst row) drawn))
let decoys = shuffled kept |> List.truncate 40
let sheet = shuffled ((drawn |> List.map (fun row -> "drawn", row)) @ (extra |> List.map (fun row -> "recent", row)) @ (decoys |> List.map (fun row -> "kept", row)))
let used = sheet |> List.map (snd >> fst) |> Set.ofList

let nameOf (world: World) id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let die (world: World) = function
    | Checked(who, _, _, _, success) -> Some $"""{nameOf world who}: the check {if success then "succeeds" else "fails"}"""
    | Contested(who, _, other, _, wins) -> Some $"""{nameOf world who} {if wins then "wins" else "loses"} against {nameOf world other}"""
    | Attacked(who, target, weapon, _, _, hit, _, _) -> Some $"""{nameOf world who} attacks {nameOf world target} with {weapon}: {if hit then "hits" else "misses"}"""
    | Refused(who, reason) -> Some $"{nameOf world who}: cannot ({reason})"
    | _ -> None

let entry head (turn: Turn) (item: Item) =
    let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
    let holder = match item.Holder with HeldBy who -> nameOf turn.Before who | _ -> "?"
    [ $"## {head}"
      $"THING: {holder}'s {item.Name}"
      $"PLAYER: {turn.Page.Input.Trim()}"
      for act in turn.Page.Actions do $"ACT: {nameOf turn.Before act.Actor}: {act.Intent}"
      let dice = turn.Page.Rolls |> List.choose (die after)
      if not dice.IsEmpty then $"""DICE: {String.Join("; ", dice)}"""
      $"PLAN: {turn.Page.Beat.Trim()}"
      $"PAGE: {turn.Page.Narration.Trim()}"
      "" ]

Directory.CreateDirectory(Path.Combine(out, "reader")) |> ignore
File.WriteAllLines(Path.Combine(out, "reader", "sheet.md"), sheet |> List.mapi (fun index (_, (_, (turn, item, _, _))) -> entry (string (index + 1)) turn item) |> List.concat)
File.WriteAllLines(Path.Combine(out, "key.jsonl"), sheet |> List.mapi (fun index (group, (_, (turn, item, op, _))) -> Json.serialize {| n = index + 1; group = group; run = turn.Run; scenario = turn.Scenario; seed = turn.Seed; page = turn.Page.Number; item = Id.item item.Id; op = sprintf "%A" op |}))
File.WriteAllLines(Path.Combine(out, "rest.md"), dropped |> List.filter (fun (index, _) -> not (used.Contains index)) |> List.collect (fun (index, (turn, item, op, _)) -> entry $"{index} {turn.Run} {turn.Scenario} {op}" turn item))
printfn "dropped %d, drawn %d, recent %d (%d not drawn), kept rows %d" dropped.Length drawn.Length (dropped |> List.filter isRecent).Length extra.Length decoys.Length
