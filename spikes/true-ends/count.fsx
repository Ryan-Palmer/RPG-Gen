// How often a lie is lost on a page where a thing changes hands, and what else a line says whose every act is refused where a quest would
// end. No model.
//   dotnet fsi spikes/true-ends/count.fsx <runs folder> <since, as 20261217>
open System
open System.IO
open System.Text.Json

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let get (name: string) (from: JsonElement) =
    if from.ValueKind = JsonValueKind.Object then
        match from.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let list name from =
    match get name from with
    | Some value when value.ValueKind = JsonValueKind.Array -> value.EnumerateArray() |> List.ofSeq
    | _ -> []

type Turn =
    { Run: string
      Input: string
      Acts: string list
      Handed: string list
      Marks: string list
      LostLie: bool
      Refused: bool
      AsksEnd: bool }

let turnOf run (page: JsonElement) =
    let rolls, acts = list "Rolls" page, list "Actions" page
    let ops = list "Requested" page
    let events = list "Events" page
    let times = get "Timings" page
    let has name = times |> Option.bind (get name) |> Option.exists (fun value -> value.GetDouble() > 0.0)

    let isLost (roll: JsonElement) =
        [ "Checked"; "Contested" ]
        |> List.choose (fun name -> get name roll)
        |> List.exists (fun roll ->
            roll.GetRawText().Contains "Deception"
            && [ "success"; "isWon"; "won"; "passed" ]
               |> List.exists (fun name ->
                   get name roll |> Option.exists (fun won -> won.ValueKind = JsonValueKind.False)))

    { Run = run
      Input = get "Input" page |> Option.map string |> Option.defaultValue ""
      Acts = acts |> List.map (fun act -> act.GetRawText())
      Handed =
        (ops @ events)
        |> List.choose (fun op -> get "TransferItem" op |> Option.orElse (get "ItemTransferred" op))
        |> List.map (fun op -> op.GetRawText())
      Marks =
        [ "goodsasked"; "goodskept"; "goodshanded"; "questasked"; "questheld"; "questidle" ]
        |> List.filter has
      LostLie = rolls |> List.exists isLost
      Refused = not rolls.IsEmpty && rolls |> List.forall (get "Refused" >> Option.isSome)
      AsksEnd = ops |> List.exists (get "CompleteQuest" >> Option.isSome) }

let turns =
    Directory.GetDirectories runs
    |> Array.filter (fun run -> Path.GetFileName run >= since)
    |> Array.collect (fun run ->
        [| "pages.jsonl"; "outcomes.jsonl" |]
        |> Array.map (fun file -> Path.Combine(run, file))
        |> Array.filter File.Exists)
    |> Array.Parallel.collect (fun path ->
        let run = Path.GetFileName(Path.GetDirectoryName path)

        File.ReadAllLines path
        |> Array.collect (fun line ->
            try
                use document = JsonDocument.Parse line
                let root = document.RootElement

                let pages =
                    match list "Pages" root, get "Page" root with
                    | [], Some page -> [ page ]
                    | [], None -> [ root ]
                    | pages, _ -> pages

                pages |> List.map (turnOf run) |> Array.ofList
            with _ ->
                [||]))
    |> Array.filter (fun turn -> turn.Input <> "")

printfn
    "turns %d; a lie lost %d, of them with the hand-over asked %d"
    turns.Length
    (turns |> Array.filter _.LostLie).Length
    (turns |> Array.filter (fun turn -> turn.LostLie && turn.Marks |> List.contains "goodsasked")).Length

let show title (found: Turn[]) =
    printfn "\n== %s: %d turns, %d lines" title found.Length (found |> Array.distinctBy _.Input).Length

    for input, group in found |> Array.groupBy _.Input |> Array.sortByDescending (snd >> Array.length) do
        printfn
            "%3d | %s | %s\n      %A\n      %A\n      %A"
            group.Length
            group[0].Run
            input
            group[0].Marks
            group[0].Acts
            group[0].Handed

show
    "a lie lost, and a thing handed over or asked about"
    (turns
     |> Array.filter (fun turn -> turn.LostLie && (not turn.Handed.IsEmpty || turn.Marks |> List.contains "goodsasked")))

show "every act refused, and the answer ends a quest" (turns |> Array.filter (fun turn -> turn.Refused && turn.AsksEnd))
