// #428, no model: over the saved runs from 20 December, what became of each attack the Interpreter named a target for.
// dotnet fsi spikes/foe-or-thing-428/count.fsx <runs folder> [--all]   (--all also prints the attacks code refused)
open System
open System.IO
open System.Text.Json

let runs, all =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | runs :: rest -> runs, List.contains "--all" rest
    | [] -> failwith "count.fsx <runs folder> [--all]"

let prop (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    else
        None

let path names element = names |> List.fold (fun found name -> Option.bind (prop name) found) (Some element)
let text names element = path names element |> Option.map string |> Option.defaultValue ""
let items names element = path names element |> Option.map (fun list -> list.EnumerateArray() |> Seq.toList) |> Option.defaultValue []

type Fate = Kept | Thing | Refused | Other
type Case = { Run: string; Where: string; Input: string; Actor: string; Intent: string; Target: string; Fate: Fate; Final: string }

let casesOf run (line: string) =
    use document = JsonDocument.Parse line
    let row = document.RootElement
    let page = prop "Page" row |> Option.defaultValue row

    let input, where =
        match prop "Item" row with
        | Some item -> text [ "Input" ] item, $"""{text [ "Fixture" ] item} {text [ "Label" ] item} r{text [ "Repeat" ] row}"""
        | None -> text [ "Input" ] page, $"""{text [ "Scenario" ] row} seed {text [ "Seed" ] row} page {text [ "Number" ] page}"""

    let finals = items [ "Actions" ] page

    items [ "Interpreted"; "Answer" ] page
    |> List.filter (fun action -> (path [ "Kind"; "Attack" ] action).IsSome)
    |> List.map (fun action ->
        let actor, intent = text [ "Actor" ] action, text [ "Intent" ] action

        let final =
            finals |> List.tryFind (fun other -> text [ "Actor" ] other = actor && text [ "Intent" ] other = intent)

        let fate =
            match final with
            | Some other when (path [ "Kind"; "Attack" ] other).IsSome -> Kept
            // Any kind: the roll check wraps the reason when it drops the roll ("ordinary, no roll needed (p 0.99; striking a thing)").
            | Some other when (text [ "Kind" ] other).Contains "striking a thing" -> Thing
            | Some other when (path [ "Kind"; "Impossible" ] other).IsSome -> Refused
            | _ -> Other

        { Run = run; Where = where; Input = input; Actor = actor; Intent = intent
          Target = text [ "Kind"; "Attack"; "target" ] action
          Fate = fate; Final = final |> Option.map (text [ "Kind" ]) |> Option.defaultValue "(gone or reworded)" })

let files =
    (Directory.GetDirectories runs |> Array.filter (fun run -> not (run.Contains "sheet-2-")))
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, "20261220") >= 0)
    |> Array.sort
    |> Array.collect (fun folder ->
        Directory.GetFiles(folder, "*.jsonl"))

let cases =
    files
    |> Array.toList
    |> List.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "\"Interpreted\"")
        |> Seq.collect (casesOf (Path.GetFileName(Path.GetDirectoryName file)))
        |> Seq.toList)

printfn $"{files.Length} files, {cases |> List.map _.Run |> List.distinct |> List.length} runs with an attack in the saved raw answer, {cases.Length} attacks"
cases |> List.countBy _.Fate |> List.iter (printfn "  %A")

let show (title: string) chosen =
    printfn $"\n== {title}: {List.length chosen}"

    chosen
    |> List.groupBy (fun case -> case.Target, case.Input, case.Intent)
    |> List.iter (fun ((target, input, intent), group) ->
        printfn $"\n[{group.Length}x] target {target}, {group.Head.Actor}: {intent}\n  words: {input}"
        group |> List.countBy (fun case -> $"{case.Run} ({case.Where})") |> List.iter (fun (run, count) -> printfn $"  {count} {run}"))

show "turned into a blow at a thing" (cases |> List.filter (fun case -> case.Fate = Thing))

if all then
    show "refused" (cases |> List.filter (fun case -> case.Fate = Refused))

// The step's own marks in each row's timings (#259): asked is a NOBODY from the attack question, played a blow turned
// into a check. A blow played whose check a later step changed is not in the list above, so it is printed here.
type Marked = { Source: string; Asked: int; Played: int; Found: Case list; Row: string }

let marked =
    files
    |> Array.toList
    |> List.collect (fun file ->
        let run = Path.GetFileName(Path.GetDirectoryName file)

        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "\"blowasked\"")
        |> Seq.map (fun line ->
            use document = JsonDocument.Parse line
            let page = prop "Page" document.RootElement |> Option.defaultValue document.RootElement

            let mark name =
                path [ "Timings"; name ] page |> Option.map (fun value -> int (value.GetDouble())) |> Option.defaultValue 0

            { Source = run; Asked = mark "blowasked"; Played = mark "blowplayed"
              Found = casesOf run line
              Row = $"""{text [ "Input" ] page} -> {text [ "Actions" ] page}""" })
        |> Seq.toList)

printfn $"\n== rows with timings: {marked.Length}, blow asked {marked |> List.sumBy _.Asked}, played {marked |> List.sumBy _.Played}"

for row in marked |> List.filter (fun row -> row.Asked > 0) do
    let fates = row.Found |> List.map (fun case -> $"{case.Fate} {case.Target} <- {case.Actor}: {case.Intent}") |> String.concat " | "
    let hidden = if row.Played > (row.Found |> List.filter (fun case -> case.Fate = Thing) |> List.length) then "  HIDDEN " + row.Row else ""
    printfn $"{row.Source} asked {row.Asked} played {row.Played}: {fates}{hidden}"

let since = marked |> List.collect _.Found
printfn $"attacks in those rows: {since.Length}; {since |> List.countBy _.Fate}"

// Every final action that carries the step's reason must be a case above, or the count is short.
let unmatched =
    files
    |> Array.toList
    |> List.collect (fun file ->
        let run = Path.GetFileName(Path.GetDirectoryName file)

        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "striking a thing")
        |> Seq.filter (fun line ->
            use document = JsonDocument.Parse line
            let page = prop "Page" document.RootElement |> Option.defaultValue document.RootElement

            let carried =
                items [ "Actions" ] page
                |> List.filter (fun action -> (text [ "Kind" ] action).Contains "striking a thing")
                |> List.length

            carried <> (casesOf run line |> List.filter (fun case -> case.Fate = Thing) |> List.length))
        |> Seq.map (fun _ -> run)
        |> Seq.toList)

printfn $"rows where the final actions and the cases disagree: {unmatched.Length} {unmatched}"

let hostile = set [ "goblin-lookout"; "bandit"; "shadowy-scavenger"; "rusted-scavengers" ]
let onFoe = cases |> List.filter (fun case -> case.Fate = Thing && hostile.Contains case.Target)
// Hostile, alive and in the same place, read by hand from each world. `animated-scraps` was hostile but in another room.
printfn $"on a hostile who is here: {onFoe.Length}"

for (target, input), group in onFoe |> List.groupBy (fun case -> case.Target, case.Input) do
    printfn $"  {group.Length} {target}: {input}"

printfn "other targets:"
cases |> List.filter (fun case -> case.Fate = Thing && not (hostile.Contains case.Target)) |> List.countBy _.Target |> List.iter (printfn "  %A")
