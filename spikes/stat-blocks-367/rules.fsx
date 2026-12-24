// #406: a saved creatures run scored again under other ways to read its odds (offline; run 1 was read with the lists of c8bc2b0d). dotnet fsi rules.fsx <outcomes.jsonl>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Engine
open RPGGen.Eval
let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (fun line -> match Json.deserialize<CreatureSet.Outcome> line with Ok row -> row | Error e -> failwith e) |> Array.toList
let parts (row: CreatureSet.Outcome) =
    let kind = row.Odds |> List.filter (fst >> (=) "kindcheck") |> List.map snd
    let second = row.Odds |> List.filter (fst >> (=) "creaturecheck") |> List.map snd
    let kindPer = List.zip ([ kinds; List.rev kinds ] |> List.truncate kind.Length) kind
    if kind.Length < 2 then None else
    match kindOf kindPer with
    | None -> None
    | Some found -> Some(found, (shares kindPer).Value, List.zip [ within found; List.rev (within found) ] second)
let mean per = (shares per).Value
let topOf found = found |> List.maxBy snd |> fst
let rule everyOrder (noneGuard: float) (unknownGuard: float) (row: CreatureSet.Outcome) =
    match parts row with
    | None -> None
    | Some(_, kindShares, per) ->
        let unknown = kindShares |> List.find (fst >> (=) Kind.Unknown) |> snd
        let average = mean per
        let none = average |> List.find (fst >> Option.isNone) |> snd
        let leader, share = average |> List.maxBy snd
        let agreed = per |> List.forall (fun order -> topOf (mean [ order ]) = leader)
        if unknown >= unknownGuard || none >= noneGuard || share <= 0.5 || (everyOrder && not agreed) then None
        else leader |> Option.map _.Word
for name, every, none, unknown in
    [ "as run", false, 2.0, 2.0
      "leader in every order", true, 2.0, 2.0
      "none >= 0.4", false, 0.4, 2.0
      "none >= 0.3", false, 0.3, 2.0
      "none >= 0.2", false, 0.2, 2.0
      "unknown >= 0.2", false, 2.0, 0.2
      "none 0.3, unknown 0.2", false, 0.3, 0.2 ] do
    let scored = rows |> List.map (fun row -> { row with Said = rule every none unknown row })
    let changed = List.zip rows scored |> List.filter (fun (a, b) -> a.Said <> b.Said) |> List.map (fun (a, b) -> a.Item.Id) |> List.countBy id
    printfn "%s: %s" name (CreatureSet.marks scored |> List.map (fun mark -> $"{mark.Name.Substring(0, 2)} {mark.Found.Hits}/{mark.Found.Of}") |> String.concat "  ")
    printfn "     changed: %s" (changed |> List.map (fun (item, count) -> $"{item}x{count}") |> String.concat " ")
printfn "cross-listed: creature <- kind, right answers / all answers (repeats)"
rows |> List.choose (fun row -> parts row |> Option.bind (fun (kind, _, _) -> row.Said |> Option.map (fun said -> (said, kind), List.contains said row.Item.Want)))
|> List.filter (fun ((said, _), _) -> (all |> List.find (fun creature -> creature.Word = said)).Kinds.Length > 1)
|> List.groupBy fst |> List.sort |> List.iter (fun ((said, kind), group) -> printfn "  %s <- %A: %d/%d" said kind (group |> List.filter snd |> List.length) group.Length)
