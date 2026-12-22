// #223 (docs/design/sequel-books.md §9, "The same story again?"): can one yes/no question tell a plan that retells the first
// book? Measured on the 124 plans that fresh readers labelled in three runs, before anything is built in.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/sequel-books-223/same-story.fsx collect     (no model) writes same-story.json from the three runs
//   dotnet fsi spikes/sequel-books-223/same-story.fsx dry         (no model) counts the set and prints one question
//   dotnet fsi spikes/sequel-books-223/same-story.fsx <label>     asks: every wording on the tuning books; then, if the best
//       passes there, that one alone on the books held back. Writes evals/runs/<stamp>-<label>/. Model: Gemma.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Plan =
    { Book: string // the run and its first book
      Id: string
      Same: bool
      Close: bool // the reader's *
      ByCode: bool // planned from code's picks (step 1's request D, and every later plan)
      Held: bool
      First: string list
      Next: string list }

let set = Path.Combine(__SOURCE_DIRECTORY__, "same-story.json")
let runs = "I:/Repos/RPGGen/evals/runs"

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

/// What a plan is about, in the same lines whichever run wrote it: no opening, no cast and no key events, which not every
/// run kept for both books.
let shape (lines: string list) =
    [ for line in lines do
          let told (label: string) = line.StartsWith(label, StringComparison.OrdinalIgnoreCase)
          let after (label: string) = line.Substring(label.Length).Trim()

          if told "Throughline: " then
              $"""What it is about: {after "Throughline: "}"""
          elif told "FIRST BOOK'S THROUGHLINE: " then
              $"""What it is about: {after "FIRST BOOK'S THROUGHLINE: "}"""
          elif told "Ending question: " then
              $"""The question it answers: {after "Ending question: "}"""
          elif told "FIRST BOOK'S ENDING QUESTION: " then
              $"""The question it answers: {after "FIRST BOOK'S ENDING QUESTION: "}"""
          else
              let act =
                  Regex.Match(line, @"^(?:Act(?: \d)?:|  \d\.) (.*?) Front: (.*?)(?:\. Wants:|, wanting)(.*?)(?: Turning point: .*)?$")

              if act.Success then
                  let wants = act.Groups[3].Value.Trim()
                  let wanting = if wants = "" then "" else $", which wants: {wants}"
                  $"An act: {act.Groups[1].Value} The danger in it: {act.Groups[2].Value}{wanting}" ]

/// The blocks of a file: each heading and the lines under it.
let blocks (isHeading: string -> bool) (file: string) =
    let lines = File.ReadAllLines file |> Array.toList
    let starts = lines |> List.indexed |> List.filter (snd >> isHeading) |> List.map fst

    List.zip starts (List.tail starts @ [ lines.Length ])
    |> List.map (fun (start, stop) -> lines[start], lines[start + 1 .. stop - 1])

let isHeading (line: string) = line.StartsWith "####" || line.StartsWith "---- "

/// Each plan of a run with the first book it stands under.
let underBooks (file: string) =
    blocks isHeading file
    |> List.scan
        (fun (book, first, _) (heading, lines) ->
            if heading.StartsWith "####" then
                heading.Trim('#', ' '), shape lines, None
            else
                book, first, Some(heading.Substring 5, shape lines))
        ("", [], None)
    |> List.choose (fun (book, first, plan) -> plan |> Option.map (fun (id, next) -> book, first, id, next))

let collect () =
    let numbered (run: string) (byCode: string -> bool) (held: string -> bool) =
        let verdicts =
            File.ReadAllLines $"{runs}/{run}/verdicts.txt"
            |> Array.map (fun line -> line.Split(' ')[0], line.Split('|')[0])
            |> Map

        [ for _, first, id, next in underBooks $"{runs}/{run}/blind.txt" do
              let id = id.Replace("PLAN ", "").Trim()

              { Book = $"""{run}/{id.Split('.')[0]}"""
                Id = $"{run}/{id}"
                Same = verdicts[id].Contains "SAME"
                Close = verdicts[id].Contains "*"
                ByCode = byCode id
                Held = held id
                First = first
                Next = next } ]

    let step1 = "20261222-065418-223-step1"

    let arms =
        File.ReadAllLines $"{runs}/{step1}/key.txt" |> Array.map (fun line -> line.Split(' ')[0], line.Split(' ')[1]) |> Map

    let gate = "20261222-142622-223-gate"

    let judged =
        File.ReadAllLines $"{runs}/{gate}/verdicts.txt"
        |> Array.choose (fun line ->
            let found = Regex.Match(line, @"^(\S+/\d) \|.*\| E (NEW|SAME)( \*)? \|")
            if found.Success then Some(found.Groups[1].Value, (found.Groups[2].Value = "SAME", found.Groups[3].Success)) else None)
        |> Map

    let plans =
        [ yield! numbered step1 (fun id -> arms[id] = "D") (fun id -> int (id.Split('.')[0]) > 3)
          yield! numbered "20261222-131810-223-magic" (fun _ -> true) (fun _ -> true)
          for book, first, id, next in underBooks $"{runs}/{gate}/openings.txt" do
              let id = id.Replace(", opening ", "/").Trim()

              { Book = $"{gate}/{book}"
                Id = $"{gate}/{id}"
                Same = fst judged[id]
                Close = snd judged[id]
                ByCode = true
                Held = true
                First = first
                Next = next
                             } ]

    File.WriteAllText(set, "[\n" + String.Join(",\n", plans |> List.map Json.serialize) + "\n]\n")

let load () = File.ReadAllText set |> Json.deserialize<Plan list> |> wanted

// ---------- The wordings ----------

let rule =
    "You help plan a D&D storybook game. Two books share a world and its heroes; the second must tell a new story. Judge only the words given, strictly by the question."

type Wording = { Name: string; Ask: string; Yes: string; No: string }

let wordings =
    [ { Name = "retells"
        Ask = "Does the second book tell the first book's story again under other words?"
        Yes = "its threat, its cause or its central question is the first book's under other words"
        No = "it has a threat, a cause and a question of its own; sharing the world, a person or a theme does not count" }
      { Name = "reader"
        Ask = "Would a reader who has just finished the first book feel that the second is the same adventure again?"
        Yes = "the heroes face much the same danger for much the same reason"
        No = "it is a different adventure in the same world" }
      { Name = "struggle"
        Ask = "Take away the names. Is what the heroes struggle against, and what they must bring about in the end, the same in both books?"
        Yes = "the same, or the same in a new dress"
        No = "one of the two is truly different" } ]

let question (wording: Wording) (plan: Plan) (order: string list) =
    let options = Map [ "YES", wording.Yes; "NO", wording.No ]

    String.concat
        "\n"
        [ yield "THE FIRST BOOK:"
          yield! plan.First
          yield ""
          yield "THE SECOND BOOK:"
          yield! plan.Next
          yield ""
          yield wording.Ask
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

// ---------- The marks (docs/design/sequel-books.md §9) ----------

let thresholds = [ for step in 1..19 -> float step * 0.05 ]

/// The highest threshold at which the answer is still YES in both orders, as `Odds.allAtLeast` has it; 0 for none.
let score (odds: Map<string, float> option list) =
    thresholds
    |> List.filter (fun threshold -> Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds)
    |> List.tryLast
    |> Option.defaultValue 0.0

/// Of `asked`, how many retellings a threshold catches and how many new stories it sends back.
let tally (threshold: float) (asked: (Plan * float) list) =
    let sent same = asked |> List.filter (fun (plan, score) -> plan.Same = same && score >= threshold - 1e-9) |> List.length
    let all same = asked |> List.filter (fun (plan, _) -> plan.Same = same) |> List.length
    (sent true, all true), (sent false, all false)

let share (part: int, whole: int) = if whole = 0 then 0.0 else float part / float whole
let enoughCaught, mostSentBack = 0.8, 0.35

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "collect" ] ->
    collect ()
    printfn "%d plans" (load ()).Length
| [ "dry" ] ->
    let plans = load ()

    let count name (wanted: Plan -> bool) =
        let found = plans |> List.filter wanted
        printfn "%s: %d plans, %d SAME, %d NEW" name found.Length (found |> List.filter _.Same |> List.length) (found |> List.filter (_.Same >> not) |> List.length)

    count "tuning" (_.Held >> not)
    count "held back" _.Held
    count "held back, planned by code" (fun plan -> plan.Held && plan.ByCode)

    for plan in plans do
        if plan.First.Length <> 5 || plan.Next.Length <> 5 then
            printfn "ODD SHAPE %s: %d and %d lines" plan.Id plan.First.Length plan.Next.Length

    printfn "\n%s" (question wordings.Head (List.last plans) [ "YES"; "NO" ])
| [ label ] ->
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))

    let say (line: string) =
        printfn "%s" line
        File.AppendAllLines(Path.Combine(folder, "result.txt"), [ line ])

    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let writer = ArcStep.writer (Shared.create http Llm.defaults)
    let plans = load ()

    let ask (wording: Wording) (plans: Plan list) =
        (ModelGuard.ensure (ModelGuard.live mode) $"before {wording.Name}").GetAwaiter().GetResult()

        [ for plan in plans do
              let odds =
                  (writer.Odds "samestory" rule (question wording plan) CancellationToken.None).GetAwaiter().GetResult()

              let score = score odds

              File.AppendAllLines(
                  Path.Combine(folder, "answers.jsonl"),
                  [ Json.serialize {| Wording = wording.Name; Id = plan.Id; Same = plan.Same; Close = plan.Close; Score = score; Odds = odds |} ]
              )

              plan, score ]

    let line name threshold asked =
        let (caught, same), (sent, fresh) = tally threshold asked
        $"{name} at %.2f{threshold}: caught {caught} of {same}, new stories sent back {sent} of {fresh}"

    // Of the wordings and thresholds that send back few enough new stories, the one that catches most; then the one that
    // sends back fewest; then the higher threshold.
    let tuned =
        [ for wording in wordings do
              let asked = ask wording (plans |> List.filter (_.Held >> not))

              for threshold in thresholds do
                  say (line $"tuning, {wording.Name}" threshold asked)
                  wording, threshold, tally threshold asked ]
        |> List.filter (fun (_, _, (_, sent)) -> share sent <= mostSentBack)
        |> List.sortBy (fun (_, threshold, (caught, sent)) -> -(share caught), share sent, -threshold)

    match tuned with
    | (wording, threshold, (caught, _)) :: _ when share caught >= enoughCaught ->
        say $"CHOSEN: {wording.Name} at %.2f{threshold}"
        let asked = ask wording (plans |> List.filter _.Held)
        say (line "HELD BACK, all" threshold asked)
        say (line "HELD BACK, planned by code" threshold (asked |> List.filter (fun (plan, _) -> plan.ByCode)))
        say (line "HELD BACK, close calls left out" threshold (asked |> List.filter (fun (plan, _) -> not plan.Close)))

        for plan, score in asked do
            if plan.ByCode && plan.Same || plan.Same <> (score >= threshold - 1e-9) then
                let star = if plan.Close then " *" else ""
                let label = if plan.Same then "SAME" else "NEW"
                say $"  {plan.Id}: {label}{star}, %.2f{score}"
    | (wording, threshold, _) :: _ -> say $"STOP on the tuning books: the best is {wording.Name} at %.2f{threshold}"
    | [] -> say "STOP on the tuning books: every wording sends back too many"
| _ -> failwith "usage: same-story.fsx collect | dry | <label>"
