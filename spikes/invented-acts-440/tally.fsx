// #440: marks 0 to 3 from the readers' answers. No model.
//   dotnet fsi spikes/invented-acts-440/tally.fsx <key.jsonl> <reader-a.jsonl> <reader-b.jsonl> [<reader-c.jsonl>]
// Where a and b differ on a row, or on whether an act is missing, c decides; without c the row counts as asked, and as not missing.
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1
let read path = File.ReadLines path |> Seq.filter (fun line -> line.Trim() <> "") |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement) |> List.ofSeq
let strings (element: JsonElement) = [ for value in element.EnumerateArray() -> value.GetString() ]
let answers path = read path |> List.map (fun row -> row.GetProperty("item").GetInt32(), (strings (row.GetProperty "rows"), not (strings (row.GetProperty "missing")).IsEmpty)) |> Map.ofList
let first, second = answers args[1], answers args[2]
let third = if args.Length > 3 then answers args[3] else Map.empty

type Plan =
    { Arm: string
      Id: int
      Group: string
      Repeat: int
      Input: string
      Rows: (string * string * string) list // the hero, the kind, the verdict
      Missing: bool }

let plans =
    [ for key in read args[0] do
          let item = key.GetProperty("Item").GetInt32()
          let (a, missingA), (b, missingB) = first[item], second[item]
          let c = third.TryFind item

          let verdict index =
              if List.item index a = List.item index b then List.item index a
              else c |> Option.map (fst >> List.item index) |> Option.defaultValue "asked"

          { Arm = key.GetProperty("Arm").GetString()
            Id = key.GetProperty("Id").GetInt32()
            Group = key.GetProperty("Group").GetString()
            Repeat = key.GetProperty("Repeat").GetInt32()
            Input = key.GetProperty("Input").GetString()
            Rows = [ for index, row in key.GetProperty("Plan").EnumerateArray() |> Seq.indexed -> row[0].GetString(), row[1].GetString(), verdict index ]
            Missing = (if missingA = missingB then missingA else c |> Option.map snd |> Option.defaultValue false) } ]

let split = [ for KeyValue(item, (rows, missing)) in first do if second[item] <> (rows, missing) then item ]
printfn "readers differ on %d of %d plans: %A" split.Length plans.Length split
let holds verdict plan = plan.Rows |> List.exists (fun (_, _, given) -> given = verdict)
let asked plan = plan.Rows |> List.filter (fun (_, _, given) -> given = "asked") |> List.map (fun (who, _, _) -> who) |> Set.ofList

for arm, plans in plans |> List.groupBy _.Arm |> List.sortBy fst do
    for group, plans in (("all", plans) :: (plans |> List.groupBy _.Group |> List.sortBy fst)) do
        let count test = plans |> List.filter test |> List.length
        let rolls = plans |> List.sumBy (fun plan -> plan.Rows |> List.filter (fun (_, kind, _) -> kind = "Check" || kind = "Contest") |> List.length)
        let average = float (plans |> List.sumBy _.Rows.Length) / float plans.Length
        printfn $"""{arm} {group}: plans {plans.Length}, invented {count (holds "invented")}, missing {count _.Missing}, against {count (holds "against")}, empty {count _.Rows.IsEmpty}, checks {rolls}, actions a plan {average:F2}"""

// Mark 2, the "each" lines: a hero whom head gave the act on every repeat and an arm leaves out on some plan.
let each = plans |> List.filter (fun plan -> plan.Group = "each")

let kept =
    each
    |> List.filter (fun plan -> plan.Arm = "head")
    |> List.groupBy _.Id
    |> List.map (fun (id, repeats) -> id, repeats |> List.map asked |> Set.intersectMany)
    |> Map.ofList

for plan in each |> List.filter (fun plan -> plan.Arm <> "head") do
    let lost = Set.difference kept[plan.Id] (asked plan)
    if not lost.IsEmpty then printfn "MARK 2: %s repeat %d, line %d leaves out %A: %s" plan.Arm plan.Repeat plan.Id (Set.toList lost) plan.Input
