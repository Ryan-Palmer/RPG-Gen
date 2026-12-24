/// Stage seconds, shares and net counters over saved story runs (#34). Offline; numbers only.
/// dotnet fsi spikes/speed-34/pages.fsx time|counts <run folder>...
open System
open System.IO
open System.Text.Json

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail

type Timed = { Repaired: bool; Round: bool; RepairKept: bool; Times: Map<string, float>; Actions: int }

let pages =
    [ for run in arguments.Tail do
          for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              use document = JsonDocument.Parse line
              let page = document.RootElement.GetProperty "Page"
              let tryGet (name: string) = match page.TryGetProperty name with | true, value when value.ValueKind <> JsonValueKind.Null -> Some value | _ -> None
              if page.GetProperty("Number").GetInt32() > 0 then
                  { Repaired = page.GetProperty("Repaired").GetBoolean()
                    Round = (tryGet "Round").IsSome
                    // The first answer's ops, where the page's own differ: the repair was kept.
                    RepairKept = (match tryGet "FirstOps", tryGet "Requested" with | Some first, Some requested -> first.GetRawText() <> requested.GetRawText() | _ -> false)
                    Actions = page.GetProperty("Actions").GetArrayLength()
                    Times = page.GetProperty("Timings").EnumerateObject() |> Seq.map (fun timing -> timing.Name, timing.Value.GetDouble()) |> Map.ofSeq } ]

let time name (page: Timed) = page.Times.TryFind name |> Option.defaultValue 0.0
let percentile (share: float) (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted -> sorted[max 0 (int (Math.Ceiling(share * float sorted.Length)) - 1)]

let front = [ "interpret"; "attacker"; "blowcheck"; "targets"; "objects"; "ownercheck"; "rollcheck"; "restcheck"; "magiccheck"; "rulingcheck"; "askedcheck"; "personcheck"; "joincheck"; "joinclass"; "resolve"; "hostilecheck"; "questcheck"; "slipcheck"; "gearcheck"; "salecheck"; "movecheck"; "legalcheck"; "repair"; "companioncheck" ]
/// To the first words: `total` runs to after the cast question, so that comes off too.
let toWords page = time "total" page - time "cast" page - time "narrate" page + time "narrate_first" page
let toText page = time "total" page - time "cast" page

if arguments.Head = "time" then
    printfn "%d turn pages (%d repaired, %d of those kept a changed repair; %d round pages)" pages.Length (pages |> List.filter _.Repaired |> List.length) (pages |> List.filter _.RepairKept |> List.length) (pages |> List.filter _.Round |> List.length)
    let words, text = pages |> List.averageBy toWords, pages |> List.averageBy toText
    printfn "\n| Stage | Pages with it | p50 s | p95 s | Mean s over all pages | Share to first words | Share to end of text |\n|---|---:|---:|---:|---:|---:|---:|"
    let row name (seconds: Timed -> float) inWords =
        let there = pages |> List.map seconds |> List.filter (fun value -> value > 0.0)
        let average = pages |> List.averageBy seconds
        if not there.IsEmpty then
            printfn "| %s | %d%% | %.2f | %.2f | %.2f | %s | %.0f%% |" name (100 * there.Length / pages.Length) (percentile 0.5 there) (percentile 0.95 there) average (if inWords then sprintf "%.0f%%" (100.0 * average / words) else "-") (100.0 * average / text)
    for name in front do row name (time name) true
    row "all side questions" (fun page -> front |> List.except [ "interpret"; "resolve"; "repair" ] |> List.sumBy (fun name -> time name page)) true
    row "narrator's first word" (time "narrate_first") true
    row "narrator, the rest" (fun page -> time "narrate" page - time "narrate_first" page) false
    let line name (seconds: Timed -> float) =
        let values = pages |> List.map seconds |> List.filter (fun value -> value > 0.0)
        printfn "%s: %d pages, p50 %.2f, p95 %.2f, mean over all %.2f" name values.Length (percentile 0.5 values) (percentile 0.95 values) (pages |> List.averageBy seconds)
    printfn ""
    line "to first words" toWords
    line "to end of text" toText
    line "cast question (after the text)" (time "cast")
    line "chronicle (behind)" (time "chronicle")
    line "plot step (behind)" (time "plot")
    for flag, name in [ true, "repaired"; false, "not repaired" ] do
        let group = pages |> List.filter (fun page -> page.Repaired = flag) |> List.map toWords
        printfn "to first words, %s: p50 %.2f, p95 %.2f" name (percentile 0.5 group) (percentile 0.95 group)
else
    // asked, changed
    let nets =
        [ "attack", "attackasked", "attackchanged"; "blow", "blowasked", "blowplayed"; "target", "targetasked", "dckept"; "target (dc changed)", "targetasked", "dcchanged"
          "objects", "", "objectrefused"; "owner", "ownerasked", "ownerother"; "person", "personasked", "personno"; "join", "joinasked", "joinyes"
          "roll", "rollasked", "rollsettled"; "rest", "restasked", "restadded"; "magic", "magicasked", "magicrefused"; "ruling", "rulingasked", "rulingused"
          "hostile", "hostileasked", "hostiledemoted"; "quest", "questasked", "questheld"; "slip", "slipasked", "slipchanged"; "sale", "saleasked", "saleturned"; "gear", "gearasked", "geardropped"
          "move", "", "movemade"; "legality", "legalasked", "legalrefused"; "companion", "companionasked", "companionstayed"; "tiebreak", "tiebreakasked", "tiebreakoverturned"; "cast", "castasked", "" ]
    printfn "%d turn pages\n\n| Question | Recorded on | Asked | Pages asked | Changed |\n|---|---:|---:|---:|---:|" pages.Length
    for name, asked, changed in nets do
        let sum key = if key = "" then nan else pages |> List.sumBy (time key)
        let recorded = pages |> List.filter (fun page -> page.Times.ContainsKey(if asked = "" then changed else asked)) |> List.length
        printfn "| %s | %d | %.0f | %d | %.0f |" name recorded (sum asked) (pages |> List.filter (fun page -> time asked page > 0.0) |> List.length) (sum changed)
    for key in [ "objects"; "movecheck"; "askedcheck"; "companioncheck" ] do
        printfn "pages with %s seconds: %d" key (pages |> List.filter (fun page -> time key page > 0.0) |> List.length)
