// #380 step 1: the readers' cards from the plans of every arm, mixed; then the marks. No model.
// dotnet fsi plans-score.fsx cards <folder> <plans.jsonl>...   writes cards.jsonl and key.tsv
// dotnet fsi plans-score.fsx marks <folder> <plans.jsonl>...   reads reader-a.jsonl and reader-b.jsonl too
open System
open System.IO
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1
let private folder = args[1]
let private at (file: string) = Path.Combine(folder, file)

let private lines (file: string) =
    [ for line in File.ReadLines file do
          if line.Trim() <> "" then
              JsonDocument.Parse(line).RootElement ]

let private text (name: string) (from: JsonElement) = from.GetProperty(name).GetString() |> string
let private texts (from: JsonElement) = [ for held in from.EnumerateArray() -> string (held.GetString()) ]

let private written = args |> Array.skip 2 |> List.ofArray |> List.collect lines
let private arms = written |> List.map (text "Arm") |> List.distinct

/// Only the starts that every arm has: a run cut short by the clock leaves some out.
let private plans =
    let shared =
        written
        |> List.groupBy (text "Id")
        |> List.filter (fun (_, held) -> held.Length = arms.Length)
        |> List.map fst
        |> Set.ofList

    written |> List.filter (fun plan -> shared.Contains(text "Id" plan))

let private made = plans |> List.filter (fun plan -> text "First" plan <> "")
let private beats (plan: JsonElement) = List.ofSeq (plan.GetProperty("Beats").EnumerateArray())
let private isTurn (beat: JsonElement) = beat.GetProperty("Turn").GetBoolean()

/// The beat that the first secret was made from.
let private firstBeat (plan: JsonElement) =
    beats plan
    |> List.find (fun beat -> text "Truth" beat = text "First" plan || text "Lead" beat = text "First" plan)

let private cards () =
    let rng = Random 380
    let mixed = made |> List.sortBy (fun _ -> rng.Next())
    let named = mixed |> List.mapi (fun index plan -> $"c{index + 1:D3}", plan)

    File.WriteAllLines(at "key.tsv", named |> List.map (fun (id, plan) -> $"""{id}	{text "Arm" plan}	{text "Id" plan}"""))

    File.WriteAllLines(
        at "cards.jsonl",
        [ for id, plan in named ->
              let first = firstBeat plan

              JsonSerializer.Serialize
                  {| id = id
                     situation = text "Situation" plan
                     secret = text "First" plan
                     beat = text "What" first
                     clues = texts (first.GetProperty "Clues")
                     others =
                      beats plan
                      |> List.filter (fun beat ->
                          (text "Key" beat).StartsWith 'a' && text "Key" beat <> text "Key" first)
                      |> List.map (text "What") |} ]
    )

    printfn "%d cards of %d plans" named.Length plans.Length

let private median (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted -> sorted[sorted.Length / 2]

let private marks () =
    let key =
        [ for line in File.ReadLines(at "key.tsv") ->
              let parts = line.Split '\t'
              parts[0], parts[1] ]

    let reader (file: string) = lines (at file) |> List.map (fun answer -> text "id" answer, answer) |> Map.ofList
    let both = [ reader "reader-a.jsonl"; reader "reader-b.jsonl" ]

    for arm in arms do
        let own = plans |> List.filter (fun plan -> text "Arm" plan = arm)
        let ids = key |> List.filter (fun (_, held) -> held = arm) |> List.map fst
        /// Cards on which both readers say so, and on which one does.
        let agreed (test: JsonElement -> bool) =
            let yes = ids |> List.map (fun id -> both |> List.filter (fun answers -> test answers[id]) |> List.length)
            let count (atLeast: int) = yes |> List.filter (fun votes -> votes >= atLeast) |> List.length
            $"{count 2} by both, {count 1} by one or both"

        /// The mean of the readers' sums.
        let sum (name: string) =
            both
            |> List.averageBy (fun answers ->
                ids |> List.sumBy (fun id -> answers[id].GetProperty(name).GetDouble()))

        let turns = own |> List.collect (beats >> List.filter isTurn)
        let placed = turns |> List.filter (fun beat -> text "Goal" beat <> "")
        printfn "== %s: %d plans" arm own.Length
        printfn "T1 says who or what: %s" (agreed (fun answer -> text "label" answer <> "SIGN"))
        printfn "T2 says why too: %s" (agreed (fun answer -> text "label" answer = "CAUSE"))
        printfn "T3 whole plans: %d" (own |> List.filter (fun plan -> text "Error" plan = "") |> List.length)
        printfn "T4 bad scenes: %.1f" (sum "bad")
        printfn "T6 seconds: p50 %.1f" (own |> List.map _.GetProperty("Seconds").GetDouble() |> median)
        printfn "T7 clues that tell it all: %.1f; T8 secret and scene fit: %s" (sum "told") (agreed _.GetProperty("fits").GetBoolean())
        printfn "T9 turning points with a good place: %d of %d" placed.Length turns.Length
        let named = placed |> List.filter (fun beat -> (text "What" beat).Contains(text "Goal" beat))
        printfn "   and its event names the place: %d" named.Length
        printfn "B1 what the opening shows: %s" (agreed _.GetProperty("shown").GetBoolean())
        printfn "clues only a noise: %.1f" (sum "noise")

        // In a build with truths: another beat had the same one (StoryArc.ownTruths).
        printfn "beats with no truth: %d" (own |> List.collect beats |> List.filter (fun beat -> text "Truth" beat = "") |> List.length)

        // T5 is counted by hand from these.
        for id in ids do
            printfn "  %s %s" id (both |> List.map (fun answers -> $"""{answers[id].GetProperty "doer"} / {answers[id].GetProperty "reason"}""") |> String.concat " | ")

match args[0] with
| "cards" -> cards ()
| _ -> marks ()
