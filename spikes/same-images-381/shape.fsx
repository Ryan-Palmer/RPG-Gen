// Density of the stock words in each kind of text, and where dark endings and page length come from (#381). No model.
// Usage: dotnet fsi spikes/same-images-381/shape.fsx <runs folder> spikes/story-reading/key.json
#load "common.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Common

let all = load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2]
let turns = all |> List.filter isTurn
let count (pattern: string) (text: string) = Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count
let length (text: string) = (Text.words text).Length

let last items = items |> List.map (fun turn -> turn.Page)

let plans =
    all
    |> List.groupBy _.Source.Code
    |> List.map (fun (_, story) -> NotebookPrompts.notebookText (List.last story).After)

let texts =
    [ "players' lines", turns |> List.map _.Page.Input
      "world we wrote (opening places, people)",
      all
      |> List.filter (fun turn -> turn.Number = 0)
      |> List.map (fun turn ->
          let hero = turn.After.Characters.Values |> Seq.map _.Visual |> String.concat " "
          turn.After.Locations[turn.After.PartyLocation].Description + " " + hero)
      "plan (last notebook)", plans
      "beat", turns |> List.map _.Page.Beat
      "summary", turns |> List.map _.Page.Summary
      "shot", turns |> List.choose (fun turn -> turn.Page.Shot |> Option.map _.Shot)
      "opening page", all |> List.filter (fun turn -> turn.Number = 0) |> List.map _.Page.Narration
      "turn page", turns |> List.map _.Page.Narration
      "round page", all |> List.filter (fun turn -> turn.Page.Round.IsSome) |> List.map _.Page.Narration ]

let heavy, rhythmic, sense =
    @"\bheav(y|ier|ily|iness)\b", @"\brhythm", @"\b(scent|smell|stench|damp|wet|slick|cold|air|mist|fog|gloom|wind|spray|rain|silence|echo\w*)\b"

printfn "| Text | Words each | heavy per 1,000 | rhythm | weather, air, smell |\n|---|---|---|---|---|"

for name, items in texts do
    let total = items |> List.sumBy length
    let rate pattern = 1000.0 * float (items |> List.sumBy (count pattern)) / float total
    printfn $"| {name} | {total / items.Length} | {rate heavy:F1} | {rate rhythmic:F1} | {rate sense:F1} |"

// What the page says that the beat did not: words of weather, air and smell added.
let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?])[""”]?\s+") |> Array.filter (String.IsNullOrWhiteSpace >> not) |> Array.toList

let menace =
    "shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist"

let share test items =
    $"{percent (items |> List.filter test |> List.length) items.Length} of {items.Length}"

let ends (text: string) = sentences text |> List.last |> has menace
let told = turns |> List.filter (fun turn -> turn.Page.Beat <> "")
let page (turn: Turn) = ends turn.Page.Narration
let beat (turn: Turn) = ends turn.Page.Beat
printfn $"\nPages that end dark: {share page told}; beats that end dark: {share beat told}"
printfn $"Page ends dark if the beat does: {share page (told |> List.filter beat)}; if it does not: {share page (told |> List.filter (beat >> not))}"
let pending (turn: Turn) = resolverNote turn |> has "COMPLICATION|MEANWHILE"
printfn $"Beat ends dark if the note pushes a complication or meanwhile: {share beat (told |> List.filter pending)}; if not: {share beat (told |> List.filter (pending >> not))}"
let noteDark (turn: Turn) = resolverNote turn |> has menace
printfn $"Beat ends dark if the note holds such a word: {share beat (told |> List.filter noteDark)}; if not: {share beat (told |> List.filter (noteDark >> not))}"

let tail (turn: Turn) =
    // Is the page's last sentence the Narrator's own? Few of its longer words are in the beat.
    let own = Text.words turn.Page.Beat |> Set.ofArray
    let words = sentences turn.Page.Narration |> List.last |> Text.words |> Array.filter (fun word -> word.Length > 4) |> Array.distinct
    words.Length > 0 && float (words |> Array.filter own.Contains).Length / float words.Length < 0.25

printfn $"Last sentence is the Narrator's own (under a quarter of its longer words in the beat): {share tail told}; dark among those: {share page (told |> List.filter tail)}; dark among the rest: {share page (told |> List.filter (tail >> not))}"

let average (values: float list) = if values.IsEmpty then nan else List.average values
let news (turn: Turn) = turn.Page.Events |> List.filter Pacing.substantive |> List.length
printfn "\n| Pacing.substantive events on the page | pages | beat words | page words | added words |\n|---|---|---|---|---|"

for name, test in [ "0", (fun n -> n = 0); "1", (fun n -> n = 1); "2-3", (fun n -> n = 2 || n = 3); "4+", (fun n -> n > 3) ] do
    let some = told |> List.filter (news >> test)
    let beatWords = some |> List.map (_.Page.Beat >> length >> float) |> average
    let pageWords = some |> List.map (_.Page.Narration >> length >> float) |> average
    printfn $"| {name} | {some.Length} | {beatWords:F0} | {pageWords:F0} | {pageWords - beatWords:F0} |"

let sizes = told |> List.map (_.Page.Narration >> length) |> List.sort
printfn $"Page words p10 {sizes[sizes.Length / 10]}, p50 {sizes[sizes.Length / 2]}, p90 {sizes[sizes.Length * 9 / 10]}"
