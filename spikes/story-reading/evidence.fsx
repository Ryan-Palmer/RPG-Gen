// Counts by code beside the readers' notes (#358), written after the notes were counted. No model.
// Usage: dotnet fsi spikes/story-reading/evidence.fsx <runs folder> <folder of sheets.fsx> <notes.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Mark = { Page: int }
type Fault = { Code: string; Pages: Mark list }

type Reading =
    { Reader: string
      Story: string
      Faults: Fault list }

type Source =
    { Code: string
      Group: string
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

let runs = fsi.CommandLineArgs[1]
let folder = fsi.CommandLineArgs[2]

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let key = File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Source list> |> orFail
let readings = Jsonl.read<Reading> fsi.CommandLineArgs[3] |> orFail

let stories =
    key
    |> List.groupBy _.Run
    |> List.collect (fun (run, sources) ->
        let saved = StoryJudge.readStories (Path.Combine(runs, run)) |> orFail

        sources
        |> List.map (fun source ->
            source, saved |> List.find (fun story -> story.Scenario = source.Scenario && story.Seed = source.Seed)))

let share (test: 'item -> bool) (items: 'item list) =
    if items.IsEmpty then
        "-"
    else
        let hits = items |> List.filter test |> List.length
        $"{hits} of {items.Length} ({100.0 * float hits / float items.Length:F0}%%)"

type Seen =
    { Group: string
      Story: string
      Page: Page
      Before: World
      After: World }

let seen =
    [ for source, story in stories do
          let worlds =
              story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed story.Pages do
              if page.Number > 0 then
                  { Group = if source.Group = "Short" then "short" else "long"
                    Story = source.Code
                    Page = page
                    Before = worlds[index]
                    After = worlds[index + 1] } ]

let failed roll =
    match roll with
    | Checked(_, _, _, _, ok) -> not ok
    | Contested(_, _, _, _, ok) -> not ok
    | _ -> false

let won roll =
    match roll with
    | Checked(_, _, _, _, ok) -> ok
    | Contested(_, _, _, _, ok) -> ok
    | _ -> false

let spoken (text: string) = Regex.IsMatch(text, "[\"\u201c][^\"\u201d]{2,}[\"\u201d]")
let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)
let narration (item: Seen) = item.Page.Narration
let turn (item: Seen) = item.Page.Round.IsNone
let heroes (world: World) = world.Party |> List.choose world.Characters.TryFind

let othersHere (world: World) =
    world.Party
    |> List.tryHead
    |> Option.bind world.Characters.TryFind
    |> Option.map (fun hero ->
        world.Characters.Values
        |> Seq.filter (fun person ->
            person.Location = hero.Location && not (List.contains person.Id world.Party) && person.Life = Alive)
        |> Seq.length)
    |> Option.defaultValue 0

let report title test items =
    let of' group = items |> List.filter (fun item -> item.Group = group) |> share test
    let long, short = of' "long", of' "short"
    printfn $"| {title} | {long} | {short} |"

printfn "| Count | Long | Short |\n|---|---|---|"
report "Pages with a spoken line in quotation marks" (narration >> spoken) seen
report "The beat has a spoken line in quotation marks" (_.Page.Beat >> spoken) (seen |> List.filter turn)

let asks (item: Seen) =
    item.Page.Input
    |> has
        @"\b(ask|asks|tell|tells|say|says|shout|shouts|talk|talks|call|calls|demand|demands|question|questions|warn|warns|greet|greets|promise|promises|offer|offers|whisper|whispers)\b"

let talk = seen |> List.filter (fun item -> turn item && asks item && othersHere item.Before > 0)
report "The same, when the player's line is talk and somebody is there" (narration >> spoken) talk

for word in
    [ "rhythmic"
      "heav(y|ier|ily)"
      "silence"
      "shadow"
      "swallow"
      "mist|fog"
      "salt|brine"
      "white|knuckle"
      "thud|thump|scrap|thrum|clink|click" ] do
    report $"Pages with `{word}`" (narration >> has word) seen

let sentences (text: string) = Regex.Split(text.Trim(), @"(?<=[.!?])\s+") |> Array.toList

let menace =
    "shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist"

report "Last sentence holds a word of dark, waiting or nearing" (narration >> sentences >> List.last >> has menace) seen

report
    "First sentence holds a word of air, weather, smell or sound"
    (narration
     >> sentences
     >> List.head
     >> has "wind|rain|mist|fog|air|damp|cold|scent|smell|salt|silence|spray|storm|gloom|dark")
    seen

let failing =
    seen
    |> List.filter (fun item ->
        turn item && item.Page.Rolls |> List.exists failed && not (item.Page.Rolls |> List.exists won))

let rolled =
    seen
    |> List.filter (fun item -> turn item && item.Page.Rolls |> List.exists (fun roll -> failed roll || won roll))

report
    "Turn pages with a check on which every check fails"
    (fun item -> not (item.Page.Rolls |> List.exists won))
    rolled

let changes (item: Seen) =
    Evolve.pageEvents item.Page
    |> List.exists (function
        | TimeAdvanced _
        | SecondsPassed _
        | ConditionAdded _
        | ConditionRemoved _
        | ConditionTimed _
        | NotebookUpdated _
        | DcSet _
        | ArcEdited _
        | BeatOpened _
        | BeatPushed _
        | PlaceJudged _
        | HubJudged _
        | MapDrawn _
        | ArcRevised _
        | LookWritten _
        | LinkChanged _
        | WayMeasured _
        | RoadTaken _
        | HooksSeeded _ -> false
        | _ -> true)

report "Those failed pages on which nothing lasting changes (no op but time and conditions)" (changes >> not) failing
report "All turn pages on which nothing lasting changes" (changes >> not) (seen |> List.filter turn)

let anyDown (item: Seen) = heroes item.Before |> List.exists (fun hero -> hero.Life <> Alive)
let allDown (item: Seen) = heroes item.Before |> List.forall (fun hero -> hero.Life <> Alive)
report "Pages that begin with a hero down or dead" anyDown seen
report "Pages that begin with every hero down or dead" allDown seen

let place (world: World) = heroes world |> List.tryHead |> Option.map _.Location

report
    "Turn pages on which the party changes place"
    (fun item -> place item.Before <> place item.After)
    (seen |> List.filter turn)

// Chance for the page marks: B's marks moved to random pages of the same story (added after the count).
let random = Random 358

let pagesOf reader code story =
    readings
    |> List.filter (fun reading -> reading.Reader = reader && reading.Story = story)
    |> List.collect _.Faults
    |> List.filter (fun fault -> fault.Code = code)
    |> List.collect _.Pages
    |> List.map _.Page
    |> List.distinct

let met (marks: int list) (others: int list) =
    marks
    |> List.filter (fun page -> others |> List.exists (fun other -> abs (other - page) <= 1))
    |> List.length

printfn "\n| Code | A's marks met by B, short stories | By chance |\n|---|---|---|"

for code in
    [ "same-image"
      "goes-nowhere"
      "contradiction"
      "dead-end"
      "forgotten"
      "against-dice"
      "never-fed"
      "no-talk"
      "same-ending"
      "overwritten" ] do
    let pairs =
        [ for source in key do
              if source.Group = "Short" then
                  pagesOf "A" code source.Code, pagesOf "B" code source.Code, source.Pages ]

    let total = pairs |> List.sumBy (fun (marks, _, _) -> marks.Length) |> float
    let real = pairs |> List.sumBy (fun (marks, others, _) -> met marks others) |> float

    let chance =
        List.init 500 (fun _ ->
            pairs
            |> List.sumBy (fun (marks, others, pages) ->
                met marks ([ 0 .. pages - 1 ] |> List.randomSampleWith random (min pages others.Length)))
            |> float)
        |> List.average

    printfn $"| `{code}` | {100.0 * real / total:F0}%% of {total:F0} | {100.0 * chance / total:F0}%% |"

// Where the stock words come in: the share of turn pages whose own text of each step holds the word.
let shareOf (word: string) (text: Seen -> string) =
    let turns = seen |> List.filter turn
    let hits = turns |> List.filter (text >> has word) |> List.length
    $"{100.0 * float hits / float turns.Length:F0}%%"

let plan (item: Seen) = Json.serialize item.Before.Notebook
let told (item: Seen) = item.Before.Characters.Values |> Seq.map _.Description |> String.concat "\n"
printfn "\n| Word | Player's line | Plan before the page | Beat | Summary | Page |\n|---|---|---|---|---|---|"

for word in
    [ "rhythmic"
      "heav(y|ier|ily)"
      "silence"
      "thud|thump|scrap|thrum|clink|click"
      "closer|nearer|approach|louder"
      "salt|brine" ] do
    let of' = shareOf word
    let input, planned, beat = of' _.Page.Input, of' plan, of' _.Page.Beat
    let summary, page = of' _.Page.Summary, of' narration
    printfn $"| `{word}` | {input} | {planned} | {beat} | {summary} | {page} |"

// Checks of what the cause readers said, over all 65 stories (added with the causes).
printfn "\n| Check | Long | Short |\n|---|---|---|"

let refusedWith (pattern: string) (item: Seen) =
    item.Page.Rolls
    |> List.exists (function
        | Refused(_, why) -> has pattern why
        | _ -> false)

let turns = seen |> List.filter turn
report "Turn pages where a hero who cannot act was given an act" (refusedWith "cannot act right now|is dead") turns
report "Turn pages with a refused act" (refusedWith ".") turns
report "Turn pages where a blow or try finds nobody there" (refusedWith "nobody here|is not here") turns

let onlyRefused (item: Seen) = item.Page.Rolls |> List.forall (fun roll -> roll.IsRefused)
report "Of pages with a refused act: nothing else happened" onlyRefused (turns |> List.filter (refusedWith "."))

let failedKinds =
    [ for item in turns do
          for roll in item.Page.Rolls do
              match roll with
              | Checked(_, SkillCheck skill, _, _, false) -> $"{skill}"
              | Checked(_, _, _, _, false) -> "other"
              | _ -> () ]

let kinds =
    failedKinds
    |> List.countBy id
    |> List.sortByDescending snd
    |> List.map (fun (kind, count) -> $"{kind} {count}")
    |> String.concat ", "

printfn $"\nFailed checks on turn pages ({failedKinds.Length}): {kinds}."

let words (text: string) = (Pacing.words text).Length |> float

let withBeat =
    turns |> List.filter (fun item -> item.Page.Beat <> "") |> List.sortBy (_.Page.Beat >> words)

let quarters =
    withBeat
    |> List.splitInto 4
    |> List.map (fun quarter ->
        let beat = quarter |> List.averageBy (_.Page.Beat >> words)
        let page = quarter |> List.averageBy (narration >> words)
        $"{beat:F0} -> {page:F0}")
    |> String.concat "; "

printfn $"\nWords in the beat -> words on the page, by quarter of beat length: {quarters}."

let downRuns =
    [ for _, pages in seen |> List.groupBy _.Story do
          pages |> List.filter allDown |> List.length ]

printfn
    $"\nStories with 2 or more pages that begin with the whole party down: {downRuns |> List.filter (fun count -> count >= 2) |> List.length} of {downRuns.Length}."
