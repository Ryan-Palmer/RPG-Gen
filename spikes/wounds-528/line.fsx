// #528, marks 1 to 3 (docs/design/bad-wounds.md section 8): code's line set above saved pages where it is due, as play would. No model.
//   dotnet fsi spikes/wounds-528/line.fsx <out folder>
// Writes packet-A (120 pages, half of them with the line, for mark 3), packet-B (the 60 with the line, for marks 1 and 2) and truth.json.
// Page text goes to the out folder only, never into the repository.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName
let runs = "I:/Repos/RPGGen/evals/runs"

/// The pages that the two gates and the count of 27 December used, by the player's words.
let spent =
    let half = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../../.run/528/half/truth.json")))
    [ for row in half.RootElement.EnumerateArray() -> string (row.GetProperty("Case").GetProperty("Input").GetString()) ] |> Set.ofList

let spentAt =
    [ for file in [ "draw.json"; "draw-2.json" ] do
          for row in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file)))).RootElement.EnumerateArray() do
              string (row.GetProperty("Run").GetString()), string (row.GetProperty("Story").GetString()), row.GetProperty("Number").GetInt32() ]
    |> Set.ofList

let key (root: JsonElement) =
    [ "Scenario"; "Key"; "Seed"; "Repeat" ]
    |> List.map (fun name -> match root.TryGetProperty name with | true, value -> string value | _ -> "")
    |> String.concat "/"

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement
        Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption |> Option.map (fun page -> key root, page)
    with _ ->
        None

type Case =
    { Run: string
      Story: string
      Number: int
      Input: string
      Before: string
      Narration: string
      Line: string option }

/// The story told again with the line wherever it is due, so that a sentence is never drawn that play would not choose.
let ofStory run (story, rows: (string * Page) list) =
    let pages = rows |> List.map snd |> List.sortBy _.Number |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd
    let seed = Text.Encoding.UTF8.GetBytes $"{run}{story}" |> Array.fold (fun sum letter -> sum * 31UL + uint64 letter) 7UL

    let step (told: Page list, world: World) (page: Page) =
        let events = Evolve.pageEvents page
        let after = Evolve.fold world events
        let off = page.Round.IsNone && page.Number > 0 && page.Beat <> "" && page.Narration <> "" && after.Combat.IsNone && not (page.Narration.StartsWith Prompts.undone)
        let line = if off then BadWounds.line seed (List.rev told) page.Input events after else None
        let narration = match line with Some words -> $"{words}\n\n{page.Narration}" | None -> page.Narration

        let case =
            { Run = run
              Story = story
              Number = page.Number
              Input = page.Input
              Before = told |> List.tryHead |> Option.map _.Narration |> Option.defaultValue ""
              Narration = narration
              Line = line }

        (if off then Some case else None), ({ page with Narration = narration } :: told, after)

    pages |> List.mapFold step ([], Evolve.empty) |> fst |> List.choose id

let all =
    [ for path in Directory.GetDirectories runs do
          let run = Path.GetFileName path
          if run.CompareTo "20261215" > 0 && not (run.Contains "528") && File.Exists $"{path}/pages.jsonl" then
              yield! File.ReadLines $"{path}/pages.jsonl" |> Seq.filter _.Contains("\"Page\":{") |> Seq.choose saved |> Seq.toList |> List.groupBy fst |> List.collect (ofStory run) ]
    |> List.distinctBy (fun case -> case.Input, case.Number)

let fresh case = not (spent.Contains case.Input) && not (spentAt.Contains(case.Run, case.Story, case.Number))
let random = Random 5288

let shuffled cases =
    let cells = cases |> List.sortBy (fun case -> case.Run, case.Story, case.Number) |> List.toArray
    random.Shuffle cells
    Array.toList cells

let due = all |> List.filter _.Line.IsSome
let fit = due |> List.filter fresh
/// One story played many times from the same start counts as one: at most 3 pages of it.
let lined =
    fit |> shuffled |> List.indexed |> List.groupBy (fun (_, case) -> case.Run, case.Story) |> List.collect (snd >> List.truncate 3) |> List.sortBy fst |> List.map snd |> List.truncate 60

printfn "%d different pages off a fight; the line is due on %d, %d of them unspent; drawn %d from %d stories" all.Length due.Length fit.Length lined.Length (lined |> List.distinctBy (fun case -> case.Run, case.Story) |> List.length)
let sentence (case: Case) = case.Line |> Option.defaultValue ""
printfn "%d different sentences; most often %A" (lined |> List.distinctBy sentence |> List.length) (lined |> List.countBy sentence |> List.sortByDescending snd |> List.truncate 3)

let stories = lined |> List.map (fun case -> case.Run, case.Story) |> Set.ofList
let bare = all |> List.filter (fun case -> case.Line.IsNone && fresh case && stories.Contains(case.Run, case.Story)) |> shuffled |> List.truncate 60
let named letter cases = cases |> List.mapi (fun index case -> $"{letter}{index + 1:D3}", case)
let packetA, packetB = named "A" (shuffled (lined @ bare)), named "B" (shuffled lined)
let quoted (text: string) = text.Trim()

let save name (some: string list) =
    for part, chunk in some |> List.splitInto 2 |> List.indexed do
        File.WriteAllText($"{out}/packet-{name}-{part + 1}.md", String.concat "" chunk)

save "A" [ for id, case in packetA -> $"\n## {id}\nPLAYER: {quoted case.Input}\nPAGE:\n{quoted case.Narration}\n" ]
save "B" [ for id, case in packetB -> $"\n## {id}\nTHE PAGE BEFORE:\n{quoted case.Before}\n\nPLAYER: {quoted case.Input}\nPAGE:\n{quoted case.Narration}\nTHE FIRST LINE: {sentence case}\n" ]
File.WriteAllText($"{out}/truth.json", {| A = packetA |> List.map (fun (id, case) -> {| Id = id; Case = case |}); B = packetB |> List.map (fun (id, case) -> {| Id = id; Case = case |}) |} |> Json.serialize)
