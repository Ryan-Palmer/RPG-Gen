// #469's marks (docs/design/act-journey.md §5): M1 and M2 by count, and the readers' packets for M3 to M5 with the arms
// hidden. dotnet fsi spikes/act-journey/packets.fsx <folder with blind-head.jsonl, blind-new.jsonl> <out folder>
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let private args = fsi.CommandLineArgs |> Array.skip 1
let private source = args[0]
let private out = args[1]
Directory.CreateDirectory out |> ignore

let private said (name: string) (item: JsonElement) =
    match item.GetProperty name with
    | value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private read (path: string) =
    [ for line in File.ReadAllLines path -> JsonDocument.Parse(line).RootElement ]

let private head = read (Path.Combine(source, "blind-head.jsonl"))
let private current = read (Path.Combine(source, "blind-new.jsonl"))

let private names =
    read (Path.Combine(source, "blind-new.jsonl.cast"))
    |> List.map (fun item ->
        said "Id" item,
        dict [ for entry in item.GetProperty("Cast").EnumerateArray() -> said "Key" entry, said "Name" entry ])
    |> dict

let private acts (story: JsonElement) =
    [ for act in story.GetProperty("Acts").EnumerateArray() ->
          let goal = said "Goal" act
          let key = Regex.Match(goal, "\"(k\\d+)\"")
          act.GetProperty("Act").GetInt32(), said "What" act, (if key.Success then Some key.Groups[1].Value else None), goal.Contains "Far = true" ]

let private kept (stories: JsonElement list) =
    stories |> List.filter (fun story -> story.GetProperty("Kept").GetBoolean())

let private placed = current |> List.collect (acts >> List.filter (fun (_, _, key, _) -> key.IsSome))

printfn "M1 kept: head %d, new %d of %d" (kept head).Length (kept current).Length current.Length

printfn
    "M2 good places: %d of 60; act 1 %d of 20"
    placed.Length
    (placed |> List.filter (fun (act, _, _, _) -> act = 1) |> List.length)

for story in current do
    printfn "%s notes: %s" (said "Id" story) (story.GetProperty("Notes").ToString())

// The seed is fixed before the outputs are read.
let private rng = Random 469
let private shuffled (items: 'a list) = items |> List.sortBy (fun _ -> rng.Next())
let private write (name: string) (lines: string list) = File.WriteAllLines(Path.Combine(out, name), lines)

write
    "m3.md"
    [ for story in current do
          for act, what, key, _ in acts story do
              if act = 1 then
                  let place = key |> Option.map (fun key -> names[said "Id" story][key]) |> Option.defaultValue "(none)"
                  let id = said "Id" story
                  yield $"## {id}"
                  let start = said "Start" story
                  yield $"The story begins at: {start}"
                  yield $"The act's event: {what}"
                  yield $"The place it is to happen: {place}"
                  yield "" ]

let private plans =
    [ for arm, stories in [ "head", head; "new", current ] do
          for story in kept stories -> arm, said "Id" story, said "Plan" story ]
    |> shuffled

write "m4.md" [ for index, (_, _, plan) in List.indexed plans -> $"## plan {index + 1}\n\n{plan}\n" ]
write "m4-key.tsv" [ for index, (arm, id, _) in List.indexed plans -> $"{index + 1}\t{arm}\t{id}" ]

let private pairs =
    [ for story in current do
          match head |> List.tryFind (fun other -> said "Id" other = said "Id" story) with
          | Some other ->
              let both = [ "new", said "Opening" story; "head", said "Opening" other ]
              yield said "Id" story, (if rng.Next 2 = 0 then both else List.rev both)
          | None -> () ]

write
    "m5.md"
    [ for id, pair in pairs do
          yield $"## {id}\n\n### A\n\n{snd pair[0]}\n\n### B\n\n{snd pair[1]}\n" ]

write "m5-key.tsv" [ for id, pair in pairs -> $"{id}\t{fst pair[0]}\t{fst pair[1]}" ]
