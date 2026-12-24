// Three base rates the note needs (#381; asked for by its review). No model.
// Usage: dotnet fsi spikes/same-images-381/base.fsx <runs folder> spikes/story-reading/key.json
#load "common.fsx"

open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Common

let count (pattern: string) (text: string) = Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count

// 1. The worlds as we wrote them, each once: no person or place the model made.
let ours =
    [ Samples.compass; Samples.drownedBell; Samples.greyhollow ]
    |> List.map (fun spec ->
        [ spec.Bible.Genre; spec.Bible.Tone; spec.Bible.Magic; spec.Bible.Limits; spec.StartDescription; spec.StartVisual; spec.Weather ]
        @ (spec.Party |> List.collect (fun hero -> [ hero.Concept; hero.Visual; hero.Description ]))
        |> String.concat "\n")
    |> String.concat "\n"

let ourHeavy, ourRhythm = count @"\bheav" ours, count @"\brhythm" ours
printfn $"Our own worlds: {(Text.words ours).Length} words, heavy {ourHeavy}, rhythm {ourRhythm}"

// 2. Dark words in the last sentence and in all the others.
let menace = @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))"
let sentences (text: string) = Regex.Split(text.Trim(), @"(?<=[.!?][""”]?)\s+") |> Array.toList
let turns = load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2] |> List.filter (fun turn -> isTurn turn && turn.Page.Beat <> "")

for name, text in [ "page", (fun (turn: Turn) -> turn.Page.Narration); "beat", (fun turn -> turn.Page.Beat) ] do
    let each = turns |> List.map (text >> sentences)
    let last = each |> List.map List.last
    let rest = each |> List.collect (fun all -> List.truncate (all.Length - 1) all)
    let share texts = percent (texts |> List.filter (has menace) |> List.length) texts.Length
    printfn $"Dark sentences, {name}: last {share last}, others {share rest}"

// 3. Rate in 1,000 words by page number, in the six stories of about 60 pages.
let soak = turns |> List.filter (fun turn -> turn.Source.Group = "Soak" && turn.Source.Code <> "khbhh")
printfn "\n| Soak stories but khbhh | pages 1-8 | 9-24 | 25+ |\n|---|---|---|---|"

for name, pattern in [ "heavy", @"\bheav"; "rhythm", @"\brhythm"; "thud, scrape", @"\b(thud|thump|scrap|thrum|clink|click)" ] do
    let band low high =
        let some = soak |> List.filter (fun turn -> turn.Number >= low && turn.Number <= high) |> List.map _.Page.Narration
        let rate = 1000.0 * float (some |> List.sumBy (count pattern)) / float (some |> List.sumBy (Text.words >> Array.length))
        $"{percent (some |> List.filter (has pattern) |> List.length) some.Length}, {rate:F1}"

    printfn $"| {name}: share of pages, uses in 1,000 words | {band 1 8} | {band 9 24} | {band 25 99} |"

// 4. The worn note: pages where the word stood on a page just before, with and without it in the note.
printfn "\n| Word on one of the last 8 pages | on the page if the note holds it | if not |\n|---|---|---|"

for name, pattern in [ "heavy", @"\bheav"; "rhythm", @"\brhythm"; "silence", @"\bsilen"; "shadow", @"\bshadow"; "thud, scrape", @"\b(thud|thump|scrap|thrum|clink|click)" ] do
    let recent (turn: Turn) = turn.Previous |> List.rev |> List.truncate 8 |> List.exists (fun page -> has pattern page.Narration)
    let noted (turn: Turn) = (narratorParts turn).Worn |> List.exists (has pattern)
    let used = turns |> List.filter recent
    let share some = $"{percent (some |> List.filter (fun (turn: Turn) -> has pattern turn.Page.Narration) |> List.length) (List.length some)} of {List.length some}"
    printfn $"| {name} | {share (used |> List.filter noted)} | {share (used |> List.filter (noted >> not))} |"
