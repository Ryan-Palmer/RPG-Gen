// How often a page where a hero talks to somebody has a spoken line (#379). No model. Whose line it is was read by hand
// (--quotes, talk pages only).
// dotnet fsi spikes/people-answer-379/count.fsx <runs folder> <run name part,...> [--quotes]
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail |> Array.toList
let showQuotes = List.contains "--quotes" args

let talkWords =
    Regex(
        @"\b(asks?|tells?|says?|shouts?|talks?|calls?|demands?|questions?|warns?|greets?|thanks?|promises?|offers?|whispers?|begs?|pleads?|persuades?)\b",
        RegexOptions.IgnoreCase
    )

/// The name in the clause beside a quote: the words up to the sentence's start before it, and the 8 after it.
let beside (narration: string) (quote: Speakers.Quote) =
    let before = narration.Substring(0, quote.Start)
    let from = max (before.LastIndexOfAny [| '.'; '!'; '?'; '\n' |]) 0
    let after = narration.Substring(quote.Start + quote.Length)
    let next = after.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.truncate 8
    before.Substring from + " | " + String.Join(" ", next)

type Seen =
    { Run: string
      Page: Page
      Company: Character list
      Addressed: Character list }

let turns run (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          if page.Number > 0 && page.Round.IsNone then
              let world = PlayersView.world (List.truncate index pages) worlds[index]

              if world.Combat.IsNone then
                  let company = Asked.company world

                  { Run = run
                    Page = page
                    Company = company
                    Addressed =
                      company
                      |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) page.Input) } ]

let share count total = if total = 0 then "-" else $"{count} of {total} ({100 * count / total}%%)"

printfn
    "| Run | Turn pages | Somebody here | Talk, somebody here | With a quoted line | Talk, by name | With a quoted line |"

printfn "|---|---|---|---|---|---|---|"

let all =
    [ for part in args[1].Split ',' do
          for folder in Directory.GetDirectories(args[0], $"*{part}") |> Array.sort do
              match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
              | Error error -> printfn $"{folder}: {error}"
              | Ok stories ->
                  let name = Path.GetFileName folder
                  yield name, stories |> List.collect (fun (_, _, pages) -> turns name pages) ]

let row name (seen: Seen list) =
    let here = seen |> List.filter (fun one -> not one.Company.IsEmpty)
    let talk = here |> List.filter (fun one -> talkWords.IsMatch one.Page.Input)
    let byName = talk |> List.filter (fun one -> not one.Addressed.IsEmpty)
    let quoted = talk |> List.filter (fun one -> not (Speakers.quotes one.Page.Narration).IsEmpty)
    let named = byName |> List.filter (fun one -> not (Speakers.quotes one.Page.Narration).IsEmpty)

    printfn
        $"| {name} | {seen.Length} | {here.Length} | {talk.Length} | {share quoted.Length talk.Length} | {byName.Length} | {share named.Length byName.Length} |"

for name, seen in all do
    row name seen

row "**All**" (all |> List.collect snd)

if showQuotes then
    for name, seen in all do
        for one in seen |> List.filter (fun one -> not one.Company.IsEmpty && talkWords.IsMatch one.Page.Input) do
            for quote in Speakers.quotes one.Page.Narration do
                printfn
                    $"{name} p{one.Page.Number} IN: {one.Page.Input}\n   {beside one.Page.Narration quote}\n   {Speakers.text one.Page.Narration quote}"
