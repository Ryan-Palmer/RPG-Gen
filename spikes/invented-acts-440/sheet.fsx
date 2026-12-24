// #440: one shuffled sheet set from the plans of several arms, for readers who do not know the arms. No model.
//   dotnet fsi spikes/invented-acts-440/sheet.fsx <out folder> <seed> <arm>=<plans.jsonl> [<arm>=<plans.jsonl> ...]
open System
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1
let out, rng = args[0], Random(int args[1])
Directory.CreateDirectory out |> ignore

let rows =
    [ for arm in args[2..] do
          let name, path = arm.Split('=')[0], arm.Split('=')[1]

          for line in File.ReadLines path do
              let root = JsonDocument.Parse(line).RootElement

              let plan =
                  [ for action in root.GetProperty("Plan").EnumerateArray() do
                        let kind = action.GetProperty "Kind"
                        let label = if kind.ValueKind = JsonValueKind.String then kind.GetString() else (Seq.head (kind.EnumerateObject())).Name
                        [ action.GetProperty("Actor").GetString(); label; action.GetProperty("Intent").GetString() ] ]

              name, root.GetProperty("Id").GetInt32(), root.GetProperty("Group").GetString(), root.GetProperty("Repeat").GetInt32(), root.GetProperty("Input").GetString(), plan ]
    |> List.sortBy (fun _ -> rng.Next())
    |> List.indexed

for part, items in rows |> List.chunkBySize 75 |> List.indexed do
    File.WriteAllLines(
        Path.Combine(out, $"plans-{part + 1}.md"),
        [ for number, (_, _, _, _, input, plan) in items do
              $"## {number + 1}\nLINE: {input}"
              if plan.IsEmpty then "(no row)"
              yield! plan |> List.mapi (fun index row -> $"{index + 1}. {row[0]} [{row[1]}]: {row[2]}")
              "" ]
    )

File.WriteAllLines(
    Path.Combine(out, "key.jsonl"),
    [ for number, (arm, id, group, repeat, input, plan) in rows ->
          JsonSerializer.Serialize {| Item = number + 1; Arm = arm; Id = id; Group = group; Repeat = repeat; Input = input; Plan = plan |} ]
)

printfn "%d plans" rows.Length
