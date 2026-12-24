// #317: marks A to F of docs/design/ready-question.md from saved runs. Written and committed before the blind run. No model.
// Prints ids and counts only, never a line's text. Exit 1 when a mark fails.
//   dotnet fsi spikes/ready-317/marks.fsx alone <strikes run>
//   dotnet fsi spikes/ready-317/marks.fsx beside <head labelled run> <new labelled run>
//   dotnet fsi spikes/ready-317/marks.fsx guards <new labelled run> ...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let rows (run: string) =
    File.ReadAllLines(Path.Combine(run, "outcomes.jsonl"))
    |> Array.toList
    |> List.map (fun line -> JsonDocument.Parse(line).RootElement)

let text (name: string) (row: JsonElement) = row.GetProperty(name).GetString() |> string
let flag (name: string) (row: JsonElement) = row.GetProperty(name).GetBoolean()
let isError (row: JsonElement) =
    match row.TryGetProperty "Error" with
    | true, error -> error.ValueKind <> JsonValueKind.Null
    | _ -> false

/// Heroes whose attack the question took away.
let taken (row: JsonElement) =
    [ for action in row.GetProperty("Actions").EnumerateArray() do
          match action.GetProperty "Kind" with
          | kind when kind.ValueKind = JsonValueKind.Object ->
              match kind.TryGetProperty "NoRoll" with
              | true, noRoll when text "reason" noRoll = AttackChoice.NoBlowReason -> text "Actor" action
              | _ -> ()
          | _ -> () ]

let blind = StrikeSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "strikes-blind.json"))
let isBlow kind = List.contains kind [ "attack"; "absent" ]

/// A mark's line, and whether it holds.
let mark name holds (detail: string) =
    printfn "%s %s: %s" (if holds then "PASS" else "FAIL") name detail
    holds

let words (ids: string list) = ids |> List.distinct |> String.concat " "
let mostly right (group: 'row list) = 2 * (group |> List.filter right |> List.length) > group.Length

let alone run =
    let all = rows run
    let right row = (text "Outcome" row = "attack") = isBlow (text "Kind" row)
    let blows = all |> List.filter (text "Kind" >> isBlow)
    let lost = blows |> List.filter (right >> not) |> List.map (text "Id")
    let notAsked = all |> List.filter (flag "Asked" >> not) |> List.length
    let failed = all |> List.filter (flag "Failed") |> List.length

    let caught kind =
        let lines = all |> List.filter (fun row -> text "Kind" row = kind) |> List.groupBy (text "Id")
        let good, bad = lines |> List.partition (snd >> mostly right)
        good.Length, $"{good.Length} of {lines.Length}; missed: {bad |> List.map fst |> words}"

    let atLeast name kind least =
        let count, detail = caught kind
        mark name (count >= least) $"{kind} {detail}; at least {least}"

    [ mark "size" (all.Length = 3 * blind.Length) $"{all.Length} answers"
      mark "A" (lost.IsEmpty && notAsked = 0 && failed = 0) $"blows taken away: [{words lost}] of {blows.Length / 3}; not asked {notAsked}; failed {failed}"
      atLeast "B" "ready" 14
      atLeast "B2" "prepares" 8
      atLeast "C" "deed" 11 ]

let beside head next =
    /// Each blind line with its answers in a run.
    let lines run =
        let answers = rows run |> List.groupBy (fun row -> let item = row.GetProperty "Item" in text "Fixture" item, text "Input" item) |> Map.ofList
        blind |> List.map (fun item -> item, answers |> Map.tryFind (item.Fixture, item.Input) |> Option.defaultValue [])

    let heads, news = lines head, lines next
    let right = flag "Correct"

    let lost =
        List.zip heads news
        |> List.filter (fun ((item, before), (_, after)) ->
            isBlow item.Kind && mostly right before && after |> List.exists (taken >> List.contains item.Actor))
        |> List.map (fun ((item, _), _) -> item.Id)

    let wrong side =
        side |> List.filter (fun (item: StrikeSet.Item, answers) -> not (isBlow item.Kind) && not (mostly right answers)) |> List.map (fun (item, _) -> item.Id)

    let headWrong, newWrong = wrong heads, wrong news
    let blowsRight side = side |> List.filter (fun (item: StrikeSet.Item, answers) -> isBlow item.Kind && mostly right answers) |> List.length
    let errors run = rows run |> List.filter isError |> List.length
    printfn $"blows right: head {blowsRight heads}, new {blowsRight news}, of 32; errors: head {errors head}, new {errors next}"

    [ mark "size" (heads @ news |> List.forall (fun (_, answers) -> answers.Length = 3)) "3 answers for each line on both sides"
      mark "D" lost.IsEmpty $"blows lost through the question: [{words lost}]"
      mark "E" (newWrong.Length <= 2 && newWrong.Length < headWrong.Length) $"no blow, but the hero strikes or is refused: new {newWrong.Length} [{words newWrong}], head {headWrong.Length}; at most 2 of 40 and fewer than head" ]

let guards runs =
    let all = runs |> List.collect rows

    let lost =
        all
        |> List.filter (fun row ->
            let label = text "Label" (row.GetProperty "Item")
            (label = "refuse" || label.StartsWith "attack:") && not (taken row).IsEmpty)
        // These two sets are seen, so their lines may be shown.
        |> List.map (fun row -> let item = row.GetProperty "Item" in $"""\n  {flag "Correct" row} {text "Label" item} | {text "Input" item}""")

    let errors = all |> List.filter isError |> List.length
    [ mark "size" (all.Length = 3 * (60 + 34)) $"{all.Length} answers"
      mark "F" (lost.IsEmpty && errors = 0) $"attack or refuse lines with an attack taken away: {lost.Length}{words lost}; errors {errors}" ]

let marks =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ "alone"; run ] -> alone run
    | [ "beside"; head; next ] -> beside head next
    | "guards" :: runs -> guards runs
    | _ -> failwith "alone <run> | beside <head> <new> | guards <run> ..."

exit (if List.forall id marks then 0 else 1)
