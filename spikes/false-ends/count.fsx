// How often a quest ends on a page where every act was refused, and what the words said when the hand-over question was asked. No model.
//   dotnet fsi spikes/false-ends/count.fsx <runs folder> <since, as 20261217>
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

type Turn = { Run: string; Input: string; Refused: bool; Ended: bool; Ops: string list; Xp: bool; Goods: string list; Story: string }

let turnOf run (page: JsonElement) =
    let rolls = list "Rolls" page
    let events = list "Events" page
    let times = get "Timings" page
    let has name = times |> Option.bind (get name) |> Option.exists (fun value -> value.GetDouble() > 0.0)

    { Run = run
      Input = get "Input" page |> Option.map string |> Option.defaultValue ""
      Refused = not rolls.IsEmpty && rolls |> List.forall (get "Refused" >> Option.isSome)
      Ended =
        events
        |> List.choose (get "QuestEnded")
        |> List.exists (get "status" >> Option.exists (get "Completed" >> Option.isSome))
      Ops = list "Requested" page |> List.map string
      Xp = events |> List.exists (get "XpGained" >> Option.isSome)
      Goods = [ "goodsasked"; "goodskept"; "goodshanded" ] |> List.filter has
      Story = get "Narration" page |> Option.map string |> Option.defaultValue "" }

let turns =
    Directory.GetDirectories runs
    |> Array.filter (fun run -> Path.GetFileName run >= since)
    |> Array.collect (fun run ->
        [| "pages.jsonl"; "outcomes.jsonl" |] |> Array.map (fun file -> Path.Combine(run, file)) |> Array.filter File.Exists)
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
            with _ -> [||]))
    |> Array.filter (fun turn -> turn.Input <> "")

let ended = turns |> Array.filter _.Ended
printfn "turns %d, a quest ended %d, every act refused %d" turns.Length ended.Length (turns |> Array.filter _.Refused).Length

let show title (found: Turn[]) =
    printfn "\n== %s: %d turns, %d lines" title found.Length (found |> Array.distinctBy _.Input).Length

    for input, group in found |> Array.groupBy _.Input |> Array.sortByDescending (snd >> Array.length) do
        printfn "%3d | %s | %s" group.Length group[0].Run (input.Substring(0, min 230 input.Length))

show "every act refused, and a quest ended" (ended |> Array.filter _.Refused)
show "every act refused, no quest ended, XP" (turns |> Array.filter (fun turn -> turn.Refused && turn.Xp && not turn.Ended))
for mark in [ "goodskept"; "goodshanded" ] do
    show mark (turns |> Array.filter (_.Goods >> List.contains mark))
show "asked, and not clear or HAND as written" (turns |> Array.filter (fun turn -> turn.Goods = [ "goodsasked" ]))
