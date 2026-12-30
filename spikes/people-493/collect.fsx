/// #493: who is where, counted over saved stories. No model.
/// dotnet fsi spikes/people-493/collect.fsx <first day yyyyMMdd> <out.jsonl>
/// STAY: beside the party before and after the page, by the log. LEFT: the party moved on this page and they did not.
/// AWAY: elsewhere before and after. Each with what the page calls them, and whether Beside asks about them today.
#r "../../.run/people/bin/RPGGen.Core.dll"
#r "../../.run/people/bin/RPGGen.Engine.dll"
#r "../../.run/people/bin/RPGGen.Eval.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, first) >= 0)
    |> Seq.collect (fun folder ->
        match StoryJudge.readStories folder with
        | Ok stories -> stories |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.filter (fun (_, story) -> story.Pages.Length >= 10)
    |> Seq.toList

let says (text: string) (word: string) = text.Contains(word, StringComparison.OrdinalIgnoreCase)
let plain = set [ "the"; "of"; "and"; "man"; "woman"; "old"; "in"; "a"; "captain" ]

/// The whole name; a word of it; or nothing.
let named (text: string) (person: Character) : string =
    if says text person.Name then
        "name"
    elif
        person.Name.Split([| ' '; '-'; '\'' |])
        |> Array.exists (fun word -> word.Length > 3 && not (plain.Contains(word.ToLowerInvariant())) && says text word)
    then
        "word"
    else
        "no"

type Row =
    { Run: string
      Story: string
      Page: int
      Kind: string
      Who: string
      Id: string
      Attitude: string
      Text: string
      Beat: string
      Ordered: bool
      Asked: bool
      Party: int }

let rows: Row list =
    [ for run, story in stories do
          let pages = Array.ofList story.Pages

          for number in 1 .. pages.Length - 1 do
              let page = pages[number]
              let sofar = List.ofArray pages[0..number]
              let before = Evolve.ofPages (List.ofArray pages[0 .. number - 1])
              let after = Evolve.ofPages sofar

              if page.Round.IsNone && before.Combat.IsNone && after.Combat.IsNone then
                  let asked = Beside.asked sofar |> List.map _.Id
                  let told = Cues.outsideQuotes page.Narration
                  let beat = Cues.outsideQuotes page.Beat

                  for (person: Character) in after.Characters.Values do
                      match before.Characters.TryFind person.Id with
                      | Some(was: Character) when person.Kind = NonPlayer && person.Life <> Dead ->
                          let kind =
                              if was.Location = before.PartyLocation && person.Location = after.PartyLocation then "STAY"
                              elif was.Location = before.PartyLocation && was.Location = person.Location then "LEFT"
                              elif was.Location = person.Location then "AWAY"
                              else "MOVED"

                          let ordered =
                              page.Requested
                              |> List.exists (function
                                  | MoveCharacter(who, _) -> who = person.Id
                                  | _ -> false)

                          { Run = run
                            Story = $"{story.Scenario}:{story.Seed}"
                            Page = number
                            Kind = kind
                            Who = person.Name
                            Id = Id.character person.Id
                            Attitude = string (person.Attitude: Attitude)
                            Text = named told person
                            Beat = named beat person
                            Ordered = ordered
                            Asked = List.contains person.Id asked
                            Party = after.Party.Length }
                      | _ -> () ]

File.WriteAllLines(out, rows |> List.map (fun row -> JsonSerializer.Serialize row))
let pagesOf (rows: Row list) = rows |> List.distinctBy (fun row -> row.Run, row.Story, row.Page) |> List.length
printfn $"stories {stories.Length}; pages with people {pagesOf rows}"

for (kind, text, beat, ordered), group in
    rows
    |> List.groupBy (fun row -> row.Kind, row.Text, row.Beat, row.Ordered)
    |> List.sortByDescending (snd >> List.length) do
    printfn
        $"{kind, -6} text={text, -5} beat={beat, -5} ordered={ordered} {group.Length} cases, {pagesOf group} pages, asked today {group |> List.filter _.Asked |> List.length}"
