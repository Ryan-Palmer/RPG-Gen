// Parked (#266): runs only on `claude/links-in-play-745cfe`, which keeps the rule it replays; here it always finds 0.
// #266 stage 1, offline: which saved turn pages the "a name heard is not a person seen" rule changes. No model.
// A person the arc places after page n (`Arced`) is hidden until that page or a later one names them; before the rule a name
// on any page showed them. For each turn page, as the Narrator's request sees it (the pages before, the page's own words): the
// people hidden now that were not before, with where they are and the page's words that named them earlier.
// `--control` first writes each placed person's name into the page before they were placed, so every one of them should
// change: it proves the replay can see a change.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/links-in-play/heard-replay.fsx [--control] <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let control = List.contains "--control" arguments
let runs = arguments |> List.filter ((<>) "--control")

/// The people the arc placed after a page: the page's number and the name.
let placed (pages: Page list) =
    [ for page in pages do
          for event in page.Arced |> Option.defaultValue [] do
              match event with
              | CharacterCreated person -> page.Number, person.Name
              | _ -> () ]

/// The story with each placed person's name spoken on the page before the one they were placed after.
let spoken (pages: Page list) =
    pages
    |> List.map (fun page ->
        let names = placed pages |> List.filter (fun (number, _) -> number = page.Number + 1) |> List.map snd

        if names.IsEmpty then
            page
        else
            { page with
                Narration = page.Narration + " They spoke of " + String.concat " and " names + "." })

let shown (page: Page) =
    page.Narration :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList)
    @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

let sentences (text: string) =
    System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+") |> Array.toList

for run in runs do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let stories =
            if control then
                stories |> List.map (fun (scenario, seed, pages) -> scenario, seed, spoken pages)
            else
                stories

        let people = stories |> List.collect (fun (_, _, pages) -> placed pages)
        let rows =
            [ for scenario, seed, pages in stories |> List.filter (fun (_, _, pages) -> not (placed pages).IsEmpty) do
                  // The world after each page, so a long story is folded once.
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let after = Evolve.fold worlds[index] page.Events
                          let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
                          let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
                          let texts = writing :: (before |> List.collect shown)

                          for entity in PlayersView.unrevealed before writing after do
                              match entity with
                              | Character id ->
                                  let person = after.Characters[id]

                                  // Hidden by the rule alone: some page's words named them, as the old rule asked.
                                  if texts |> List.exists (PlayersView.named person.Name) then
                                      let here = person.Location = after.PartyLocation
                                      yield $"{scenario}/{seed}", page.Number, person.Name, here, before
                              | _ -> () ]

        let turns = stories |> List.sumBy (fun (_, _, pages) -> pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length)
        let changed = rows |> List.map (fun (story, page, _, _, _) -> story, page) |> List.distinct |> List.length
        let withHere = rows |> List.filter (fun (_, _, _, here, _) -> here) |> List.map (fun (story, page, _, _, _) -> story, page) |> List.distinct |> List.length
        printfn $"{System.IO.Path.GetFileName run}: turn pages {turns}, people placed after a page {people.Length}, changed {changed}, with the person here {withHere}"

        for (story, name), hits in rows |> List.groupBy (fun (story, _, name, _, _) -> story, name) do
            let numbers = hits |> List.map (fun (_, number, _, here, _) -> string number + (if here then "" else " (elsewhere)")) |> String.concat ", "
            printfn $"  {story} {name}: pages {numbers}"
            let _, _, _, _, before = List.head hits

            for page in before do
                for text in shown page do
                    for sentence in sentences text |> List.filter (PlayersView.named name) |> List.truncate 2 do
                        printfn $"      p{page.Number}: {sentence.Trim()}"
