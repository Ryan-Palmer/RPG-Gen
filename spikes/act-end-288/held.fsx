/// #288, #551: for each turn page that ended with an event waiting at the party's place, which rule kept it from the
/// next page. From the saved pages, each page's recorded calls and the world folded to it. No model.
/// dotnet fsi spikes/act-end-288/held.fsx <folder for held.tsv and items.md> <first act counted> <run label> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private out = fsi.CommandLineArgs[1]
let private firstAct = int fsi.CommandLineArgs[2]

type Row =
    { Story: string
      Page: int
      Held: string
      Danger: string
      Act: int
      Item: string }

let private shares (odds: string) =
    Regex.Matches(odds, @"YES (\d\.\d+)")
    |> Seq.map (fun found -> float found.Groups[1].Value)
    |> List.ofSeq

let private storyRows (label: string) =
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last

    [ for story in StoryJudge.readStories folder |> Result.defaultValue [] do
          let pages = List.ofSeq story.Pages
          let name = $"{label}/{story.Scenario}"

          let calls =
              File.ReadLines(Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl"))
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

          let told (number: int) = Evolve.pageEvents pages[number] |> List.exists _.IsBeatGiven

          for number in 1 .. pages.Length - 2 do
              let world, after = worlds[number], worlds[number + 1]
              let next = pages[number + 1]

              let act =
                  world.Arc
                  |> Option.bind (fun arc -> arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone))
                  |> Option.map _.Number
                  |> Option.defaultValue 0

              let arcNow = world.Arc

              if act >= firstAct && arcNow.IsSome && arcNow.Value.Closed.IsNone then
                  let arc = arcNow.Value

                  let waitingSmaller =
                      arc.Beats |> List.filter (fun beat -> beat.Act = act && beat.Reached.IsNone && beat.Lost.IsNone)

                  let here = StoryArc.atParty world

                  let beat =
                      here
                      |> List.tryFind (StoryArc.awaited world (List.take (number + 1) pages) >> List.isEmpty)
                      |> Option.orElse (List.tryHead here)

                  let there = odds number "eventcheck" "are the heroes at"
                  let shown = odds number "eventcheck" "planned event"
                  let away = odds (number + 1) "awaycheck" ""
                  let sure (values: float list) = not values.IsEmpty && values |> List.forall (fun yes -> yes >= 0.9)

                  let held =
                      if told (number + 1) then
                          "TOLD"
                      elif waitingSmaller.IsEmpty then
                          "no event waits in the act"
                      elif beat.IsNone then
                          let turnHere =
                              waitingSmaller
                              |> List.exists (fun beat ->
                                  beat.Turn && StoryArc.placeOf arc beat = Some world.PartyLocation)

                          if world.Serving.IsSome then "a side job is being served"
                          elif turnHere then "only the turning point is here, not yet in reach"
                          else "the party is not at a waiting event's place"
                      elif world.Combat.IsSome || pages[number].Round.IsSome then
                          "a fight"
                      elif next.Events |> List.exists _.IsPartyMoved then
                          "the party left"
                      elif told number then
                          "one event a page: the last page told one"
                      elif there.IsEmpty then
                          if world.Notebook.Danger.IsSome then "the notebook's danger" else "not asked, cause unknown"
                      elif not (sure there) then
                          "'are the heroes there' not sure"
                      elif sure shown then
                          "told already, by the question"
                      elif not (StoryArc.awaited world (List.take (number + 1) pages) beat.Value).IsEmpty then
                          "waits for a person"
                      elif next.Round.IsSome || after.Combat.IsSome then
                          "a fight"
                      elif away.IsEmpty then
                          if after.Notebook.Danger.IsSome then
                              "the notebook's danger"
                          elif world.Notebook.Pending |> List.exists _.IsComplication then
                              "a complication is due"
                          elif world.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some number) then
                              "a truth was just earned"
                          else
                              "the page had other business (answer, ask, somebody in the way, attack, rest)"
                      elif not (away |> List.forall (fun yes -> yes <= 0.2)) then
                          "'do the words take them away' not a sure no"
                      else
                          "the Resolver had it, the page did not tell it"

                  let danger =
                      match world.Notebook.Danger with
                      | Some danger -> $"{danger.Stage}"
                      | None -> ""

                  let event = beat |> Option.map (fun beat -> beat.What) |> Option.defaultValue ""

                  yield
                      { Story = name
                        Page = number + 1
                        Held = held
                        Danger = danger
                        Act = act
                        Item =
                          $"THE PAGE BEFORE:\n{pages[number].Narration}\n\nTHE PLAYERS WROTE: {next.Input}\n\nTHIS PAGE:\n{next.Narration}\n\nTHE PLANNED EVENT: {event}\n" } ]

let private rows = fsi.CommandLineArgs |> Array.skip 3 |> List.ofArray |> List.collect storyRows

/// The holds that a reader is asked about: an event was at hand and a rule kept it back.
let private readable (row: Row) =
    not (
        [ "TOLD"
          "no event waits in the act"
          "the party is not at a waiting event's place"
          "the party left" ]
        |> List.contains row.Held
    )

let private random = Random 2881

let private items =
    rows
    |> List.filter readable
    |> List.map (fun row -> random.Next(), row)
    |> List.sortBy fst
    |> List.map snd

Directory.CreateDirectory out |> ignore

File.WriteAllText(
    Path.Combine(out, "items.md"),
    items |> List.mapi (fun index row -> $"## Item {index + 1}\n\n{row.Item}") |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    items
    |> List.mapi (fun index row -> $"{index + 1}\t{row.Story}\t{row.Page}\t{row.Held}\t{row.Danger}")
)

// Every turn page with its act, for a count over one act only.
File.WriteAllLines(
    Path.Combine(out, "rows.tsv"),
    rows |> List.map (fun row -> $"{row.Story}\t{row.Page}\t{row.Act}\t{row.Held}")
)

printfn $"rows {rows.Length}, readers' items {items.Length}"

for held, group in rows |> List.countBy _.Held |> List.sortByDescending snd do
    printfn $"  {group}\t{held}"

printfn ""

for story, group in rows |> List.groupBy _.Story do
    let counts =
        group
        |> List.countBy _.Held
        |> List.sortByDescending snd
        |> List.map (fun (held, count) -> $"{held} {count}")
        |> String.concat "; "

    printfn $"{story}: {counts}"
