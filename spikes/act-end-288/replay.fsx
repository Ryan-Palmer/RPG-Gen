/// #288: the proposed rule over saved stories: from the second page after the party came to a waiting event's place,
/// a doubt no longer holds it (only a sure answer and code's own holds do). Recorded odds only; no model.
/// dotnet fsi spikes/act-end-288/replay.fsx <min pages> <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private minPages = int fsi.CommandLineArgs[1]

let private shares (odds: string) =
    Regex.Matches(odds, @"YES (\d\.\d+)")
    |> Seq.map (fun found -> float found.Groups[1].Value)
    |> List.ofSeq

type Row =
    { Story: string
      Page: int
      Chance: int
      Stay: int
      Today: string
      Freed: bool }

type Arrival = { Told: bool; Stayed: int; Gain: bool }

let private read (folder: string) (story: StoryJudge.Story) =
    let pages = List.ofSeq story.Pages
    let name = $"{Path.GetFileName(folder).Substring 16}/{story.Scenario}"

    let calls =
        let file = Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl")

        if not (File.Exists file) then
            []
        else
            File.ReadLines file
            |> Seq.map (fun line ->
                let call = JsonDocument.Parse(line).RootElement

                let text (key: string) =
                    match call.TryGetProperty key with
                    | true, value -> value.ToString()
                    | _ -> ""

                int (text "Number"), text "Stage", text "Question", text "Odds")
            |> List.ofSeq

    let odds (number: int) (stage: string) (part: string) =
        calls
        |> List.collect (fun (at, called, question, found) ->
            if at = number && called = stage && question.Contains part then shares found else [])

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let pages = Array.ofList pages
    let given (number: int) = Evolve.pageEvents pages[number] |> List.exists _.IsBeatGiven

    let arrived (number: int) =
        Seq.init (number + 1) (fun back -> number - back)
        |> Seq.find (fun page -> page = 0 || worlds[page - 1].PartyLocation <> worlds[number].PartyLocation)

    [ for number in 1 .. pages.Length - 2 do
          let world, after = worlds[number], worlds[number + 1]
          let next = pages[number + 1]

          match world.Arc with
          | Some arc when arc.Closed.IsNone && calls <> [] ->
              let here = StoryArc.atParty world

              let beat =
                  here
                  |> List.tryFind (StoryArc.awaited world (List.ofArray pages[0..number]) >> List.isEmpty)
                  |> Option.orElse (List.tryHead here)

              match beat with
              | None -> ()
              | Some beat ->
                  let there = odds number "eventcheck" "are the heroes at"
                  let shown = odds number "eventcheck" "planned event"
                  let away = odds (number + 1) "awaycheck" ""

                  let all (test: float -> bool) (values: float list) = not values.IsEmpty && List.forall test values

                  let code =
                      if world.Serving.IsSome then
                          Some "a side job"
                      elif world.Combat.IsSome || pages[number].Round.IsSome || next.Round.IsSome then
                          Some "a fight"
                      elif after.Combat.IsSome then
                          Some "a fight"
                      elif after.PartyLocation <> world.PartyLocation then
                          Some "the party left"
                      elif given number then
                          Some "one event a page"
                      elif Dangers.holds (List.ofArray pages[0..number]) world then
                          Some "a danger in play"
                      elif not (StoryArc.awaited world (List.ofArray pages[0..number]) beat).IsEmpty then
                          Some "a person elsewhere"
                      elif
                          next.Actions
                          |> List.exists (fun action ->
                              match action.Kind with
                              | TakeRest _
                              | Attack _
                              | Flee _ -> true
                              | _ -> false)
                      then
                          Some "rest, attack or flight"
                      elif world.Notebook.Pending |> List.exists _.IsComplication then
                          Some "a complication due"
                      elif world.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some number) then
                          Some "a truth just earned"
                      else
                          None

                  let today =
                      if given (number + 1) then
                          "TOLD"
                      else
                          match code with
                          | Some held -> held
                          | None when all (fun yes -> yes <= 0.1) there -> "sure they are not there"
                          | None when all (fun yes -> yes >= 0.9) shown -> "told already, by the question"
                          | None when all (fun yes -> yes >= 0.8) away -> "sure they leave"
                          | None when not there.IsEmpty && not (all (fun yes -> yes >= 0.9) there) ->
                              "doubt: are they there"
                          | None when not away.IsEmpty && not (all (fun yes -> yes <= 0.2) away) ->
                              "doubt: do they leave"
                          | None when not away.IsEmpty -> "offered, left out"
                          | None when there.IsEmpty -> "not asked"
                          | None -> "other business of the page"

                  let start = arrived number
                  let chance = number + 1 - start

                  yield
                      { Story = name
                        Page = number + 1
                        Chance = chance
                        Stay = start
                        Today = today
                        Freed = chance >= 2 && (today.StartsWith "doubt" || today = "offered, left out") }
          | _ -> () ]

let private rows =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              if story.Pages.Length >= minPages then
                  yield! read folder story ]

let private stays = rows |> List.groupBy (fun row -> row.Story, row.Stay)

let private untold =
    stays |> List.filter (fun (_, pages) -> pages |> List.forall (fun row -> row.Today <> "TOLD"))

let private helped = untold |> List.filter (fun (_, pages) -> pages |> List.exists _.Freed)

let private toldPages = rows |> List.filter (fun row -> row.Today = "TOLD")
printfn $"pages at a waiting event's place {rows.Length}, of them told {toldPages.Length}"

printfn
    $"stays {stays.Length}; told during the stay or not by these pages {stays.Length - untold.Length}; no event told {untold.Length}; of those the rule tells one in {helped.Length}"

let private helpedStories = helped |> List.map (fun ((story, _), _) -> story) |> List.distinct
let private allStories = stays |> List.map (fun ((story, _), _) -> story) |> List.distinct
printfn $"stories with a stay helped {helpedStories.Length} of {allStories.Length}"

printfn "pages by what holds today (first chance | later chances)"

for held, group in
    rows
    |> List.filter (fun row -> row.Today <> "TOLD")
    |> List.groupBy _.Today
    |> List.sortByDescending (snd >> List.length) do
    let first = group |> List.filter (fun row -> row.Chance <= 1) |> List.length
    printfn $"  {held}: {first} | {group.Length - first}"

File.WriteAllLines(
    "../scratchpad/replay.tsv",
    rows |> List.map (fun row -> $"{row.Story}\t{row.Page}\t{row.Chance}\t{row.Today}\t{row.Freed}")
)
