// Same-name character re-creations in saved story runs (docs/PROGRESS.md, 8 Dec): offline, no model calls.
// Plain .NET over evals/runs/*/pages.jsonl; the offline instrument for the proposed `Recreations` story metric
// (docs/evals.md), and the only one for runs whose pages no longer read as the current `Page` type.
//
// For every NonPlayer CharacterCreated after page 0 whose name matches a character created earlier in the same
// story (same scenario and seed in one run folder), it says which kind of repeat it is:
//   same-page  every match was created on this page too (a crowd: likely legitimate)
//   slip       some match existed before this page and, in the state before this page (what the Resolver saw),
//              is not Dead (Down counts as alive) and is at the party's location or where the new one is created
//   ambiguous  the matches existed before this page but are dead or elsewhere
// Names match on the "loose" rule (the same set of words ignoring case, numbers, "the"/"a"/"an" and order:
// "The Chapel Keeper 2" = "Chapel Keeper"); a repeat is marked LOOSE when no match is "exact" (the same words in
// order, ignoring case and numbers: "Thug 2" = "thug"). Near-names ("Shadowed Skulker", "Shadow Skulker") are
// not matched, so the counts are a lower bound.
// Run: dotnet fsi spikes/phase1/recreations.fsx [runs folder] [folder prefix for the per-run rate]
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let runsFolder = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "I:/Repos/RPGGen/evals/runs"
let recentPrefix = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261208-2"

let nameWords (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z']+") |> Seq.map _.Value |> Seq.toList

/// "Thug 2" -> "thug".
let exactKey (name: string) = nameWords name |> String.concat " "

let fillers = set [ "the"; "a"; "an" ]

/// "The Chapel Keeper" -> "chapel keeper"; word order ignored.
let looseKey (name: string) =
    nameWords name |> List.filter (fillers.Contains >> not) |> List.sort |> String.concat " "

type Known =
    { Id: string
      Name: string
      Page: int
      Location: string
      Life: string }

type Kind =
    | SamePage
    | Slip
    | Ambiguous

type Repeat =
    { Run: string
      Story: string
      Page: int
      Name: string
      Id: string
      Kind: Kind
      Loose: bool // matched only on the looser rule
      PartyOnly: bool // a slip under the narrower rule too (the earlier one is at the party's location)
      Earlier: Known list // as they stood before this page (same-page matches as created)
      Input: string
      EarlierInputs: (int * string) list
      PartyLocation: string }

type Story =
    { Key: string
      Characters: Map<string, Known>
      PartyLocation: string
      // The state before the current page: what the Resolver saw.
      Before: Map<string, Known>
      PartyBefore: string
      Inputs: Map<int, string>
      Found: Repeat list }

let text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | _ -> ""

let update (story: Story) (id: string) (change: Known -> Known) =
    match story.Characters.TryFind id with
    | Some character -> { story with Characters = story.Characters.Add(id, change character) }
    | None -> story

/// A repeat when a NonPlayer created after page 0 shares a name with someone created before it.
let repeatOf (run: string) (pageNumber: int) (story: Story) (created: Known) =
    let others = story.Characters |> Map.values |> Seq.filter (fun known -> known.Id <> created.Id) |> Seq.toList
    // An exact match is also a loose one, so the loose set is every match; "loose" marks repeats with no exact one.
    let matches = others |> List.filter (fun known -> looseKey known.Name = looseKey created.Name)
    let isLoose = matches |> List.forall (fun known -> exactKey known.Name <> exactKey created.Name)

    if matches.IsEmpty then
        None
    else
        // Earlier-page matches as they stood before this page.
        let before = matches |> List.choose (fun known -> story.Before.TryFind known.Id)
        let alive (known: Known) = known.Life <> "Dead"
        let atParty (known: Known) = alive known && known.Location = story.PartyBefore
        let present (known: Known) = atParty known || (alive known && known.Location = created.Location)

        let kind =
            if before |> List.exists present then Slip
            elif before.IsEmpty then SamePage
            else Ambiguous

        Some
            { Run = run
              Story = story.Key
              Page = pageNumber
              Name = created.Name
              Id = created.Id
              Kind = kind
              Loose = isLoose
              PartyOnly = before |> List.exists atParty
              Earlier = before @ (matches |> List.filter (fun known -> not (story.Before.ContainsKey known.Id)))
              Input = story.Inputs.TryFind pageNumber |> Option.defaultValue ""
              EarlierInputs =
                matches
                |> List.map _.Page
                |> List.distinct
                |> List.map (fun page -> page, story.Inputs.TryFind page |> Option.defaultValue "")
              PartyLocation = story.PartyBefore }

/// One event applied to a story's state, recording a repeat when a NonPlayer is created under a known name.
let step (run: string) (pageNumber: int) (story: Story) (event: JsonElement) =
    let property = event.EnumerateObject() |> Seq.head
    let body = property.Value

    match property.Name with
    | "StoryBegan" -> { story with PartyLocation = text body "start" }
    | "PartyMoved" ->
        let toward = text body "toward"
        let members = body.GetProperty("members").EnumerateArray() |> Seq.map (fun id -> id.GetString() |> string) |> Seq.toList
        let moved = members |> List.fold (fun story id -> update story id (fun known -> { known with Location = toward })) story
        { moved with PartyLocation = toward }
    | "CharacterMoved" -> update story (text body "who") (fun known -> { known with Location = text body "toward" })
    | "LifeChanged" -> update story (text body "who") (fun known -> { known with Life = text body "life" })
    | "CharacterCreated" ->
        let created =
            { Id = text body "Id"
              Name = text body "Name"
              Page = pageNumber
              Location = text body "Location"
              Life = text body "Life" }

        let found =
            if text body "Kind" = "NonPlayer" && pageNumber > 0 then
                repeatOf run pageNumber story created |> Option.toList
            else
                []

        { story with
            Characters = story.Characters.Add(created.Id, created)
            Found = story.Found @ found }
    | _ -> story

type Page =
    { Key: string
      Number: int
      Input: string
      Events: JsonElement list }

let readPages (path: string) =
    File.ReadLines path
    |> Seq.map (fun line ->
        let record = JsonDocument.Parse(line).RootElement
        let page = record.GetProperty "Page"

        { Key = $"""{record.GetProperty("Scenario").GetString()}-s{record.GetProperty("Seed").GetInt32()}"""
          Number = page.GetProperty("Number").GetInt32()
          Input = text page "Input"
          Events = page.GetProperty("Events").EnumerateArray() |> Seq.toList })
    |> Seq.toList

/// Every repeat in one run folder, and its story and page counts.
let scanRun (folder: string) =
    let run = Path.GetFileName folder
    let pages = readPages (Path.Combine(folder, "pages.jsonl"))
    let stories = pages |> List.groupBy _.Key

    let repeats =
        stories
        |> List.collect (fun (key, storyPages) ->
            let start =
                { Key = key
                  Characters = Map.empty
                  PartyLocation = ""
                  Before = Map.empty
                  PartyBefore = ""
                  Inputs = storyPages |> List.map (fun page -> page.Number, page.Input) |> Map.ofList
                  Found = [] }

            let final =
                storyPages
                |> List.fold
                    (fun story page ->
                        let atStart = { story with Before = story.Characters; PartyBefore = story.PartyLocation }
                        page.Events |> List.fold (step run page.Number) atStart)
                    start

            final.Found)

    run, stories.Length, pages |> List.filter (fun page -> page.Number > 0) |> List.length, repeats

let runs =
    Directory.GetDirectories runsFolder
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.sort
    |> Array.map scanRun
    |> Array.toList

let ofKind kind (repeats: Repeat list) = repeats |> List.filter (fun repeat -> repeat.Kind = kind)
let count kind (repeats: Repeat list) = ofKind kind repeats |> List.length
let pagesOf (repeats: Repeat list) = repeats |> List.distinctBy (fun repeat -> repeat.Run, repeat.Story, repeat.Page) |> List.length
let storiesOf (repeats: Repeat list) = repeats |> List.distinctBy (fun repeat -> repeat.Run, repeat.Story) |> List.length

printfn "Creations by kind; then the proposed metric: slip pages / pages played, stories with a slip."
printfn "%-34s %5s %5s | %4s %4s %4s %5s | %9s %7s %9s" "run" "story" "pages" "same" "slip" "amb" "loose" "slip-page" "stories" "party-only"

let row (label: string) (stories: int) (pages: int) (repeats: Repeat list) =
    let slips = ofKind Slip repeats

    printfn
        "%-34s %5d %5d | %4d %4d %4d %5d | %4d %3.1f%% %3d/%-3d %9d"
        label
        stories
        pages
        (count SamePage repeats)
        slips.Length
        (count Ambiguous repeats)
        (repeats |> List.filter _.Loose |> List.length)
        (pagesOf slips)
        (100.0 * float (pagesOf slips) / float pages)
        (storiesOf slips)
        stories
        (slips |> List.filter _.PartyOnly |> pagesOf)

for run, stories, pages, repeats in runs do
    row run stories pages repeats

let all = runs |> List.collect (fun (_, _, _, repeats) -> repeats)
row "TOTAL" (runs |> List.sumBy (fun (_, stories, _, _) -> stories)) (runs |> List.sumBy (fun (_, _, pages, _) -> pages)) all
printfn "(party-only: slip pages under the narrower rule, earlier one at the party's location only)"

printfn "\nRuns starting %s:" recentPrefix

for run, stories, pages, repeats in runs |> List.filter (fun (run, _, _, _) -> run.StartsWith recentPrefix) do
    let slips = ofKind Slip repeats
    printfn "  %-34s slip creations %2d, slip pages %2d / %d, stories with a slip %d / %d" run slips.Length (pagesOf slips) pages (storiesOf slips) stories

let slips = ofKind Slip all
let scenarioOf (story: string) = Regex.Replace(story, "-s\d+$", "")
let storyCount = runs |> List.sumBy (fun (_, stories, _, _) -> stories)

printfn "\nSlip pages and stories with a slip, by scenario (all runs; each scenario is played %d times):" (storyCount / 8)

slips
|> List.groupBy (fun repeat -> scenarioOf repeat.Story)
|> List.map (fun (scenario, repeats) -> scenario, pagesOf repeats, storiesOf repeats)
|> List.sortByDescending (fun (_, pages, _) -> pages)
|> List.iter (fun (scenario, pages, stories) -> printfn "  %-24s pages %3d  stories %3d" scenario pages stories)

printfn "\nSlip pages by input (all runs, top 15):"

slips
|> List.distinctBy (fun repeat -> repeat.Run, repeat.Story, repeat.Page)
|> List.countBy (fun repeat -> scenarioOf repeat.Story, repeat.Page, repeat.Input)
|> List.sortByDescending snd
|> List.truncate 15
|> List.iter (fun ((scenario, page, input), count) -> printfn "  %3d  %s p%d: %s" count scenario page input)

printfn "\nSlip pages by name (all runs, top 15):"

slips
|> List.distinctBy (fun repeat -> repeat.Run, repeat.Story, repeat.Page, looseKey repeat.Name)
|> List.countBy (fun repeat -> looseKey repeat.Name)
|> List.sortByDescending snd
|> List.truncate 15
|> List.iter (fun (name, count) -> printfn "  %-28s %d" name count)

// Does the slip page's input use a word of the name (it should have referred to the earlier one, not made one)?
let named (repeat: Repeat) =
    let input = repeat.Input.ToLowerInvariant()
    nameWords repeat.Name |> List.filter (fillers.Contains >> not) |> List.exists (fun word -> word.Length >= 4 && input.Contains word)

printfn "\nSlip creations whose page input uses a word of the name: %d / %d" (slips |> List.filter named |> List.length) slips.Length

let clip (length: int) (line: string) = if line.Length <= length then line else line.Substring(0, length) + "..."

let show (repeat: Repeat) =
    let earlier =
        repeat.Earlier
        |> List.map (fun known -> $"{known.Id} p{known.Page} {known.Life} at {known.Location}")
        |> String.concat "; "

    printfn "  [%s] %s p%d: \"%s\" (%s)%s" repeat.Run repeat.Story repeat.Page repeat.Name repeat.Id (if repeat.Loose then " LOOSE" else "")
    printfn "      earlier: %s; party at %s" earlier repeat.PartyLocation
    printfn "      input p%d: %s" repeat.Page (clip 150 repeat.Input)

    for page, input in repeat.EarlierInputs |> List.filter (fun (page, _) -> page <> repeat.Page) do
        printfn "      input p%d: %s" page (clip 150 input)

// Twenty examples of each kind, one per page, spread over runs (newest first).
for kind, title in [ Slip, "SLIP"; Ambiguous, "AMBIGUOUS"; SamePage, "SAME PAGE" ] do
    let found = ofKind kind all |> List.rev
    printfn "\n=== %s: %d creations on %d pages (showing up to 20 pages) ===" title found.Length (pagesOf found)

    found
    |> List.distinctBy (fun repeat -> repeat.Run, repeat.Story, repeat.Page)
    |> List.groupBy _.Run
    |> List.collect (fun (_, repeats) -> repeats |> List.truncate 3)
    |> List.truncate 20
    |> List.iter show
