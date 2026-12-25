// Shared by the #381 scripts: the 65 stories of #358, their turn pages, and the text each step was given.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Source =
    { Code: string
      Group: string
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

type Turn =
    { Source: Source
      Number: int
      Page: Page
      Previous: Page list
      Before: World
      After: World }

let turnsOf (source: Source) (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          { Source = source
            Number = page.Number
            Page = page
            Previous = List.truncate index pages
            Before = worlds[index]
            After = worlds[index + 1] } ]

/// Every page of the stories in the key, openings and round pages too.
let load (runs: string) (keyFile: string) =
    File.ReadAllText keyFile
    |> Json.deserialize<Source list>
    |> orFail
    |> List.groupBy _.Run
    |> List.collect (fun (run, sources) ->
        let saved = StoryJudge.readStories (Path.Combine(runs, run)) |> orFail

        sources
        |> List.collect (fun source ->
            let story =
                saved |> List.find (fun story -> story.Scenario = source.Scenario && story.Seed = source.Seed)

            turnsOf source story.Pages))

let isTurn (turn: Turn) = turn.Number > 0 && turn.Page.Round.IsNone

// ---------- what each step was given, rebuilt with today's code ----------

let narratorParts (turn: Turn) =
    let page = turn.Page
    let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
    let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
    // The page's own events only: the plot step ran after the Narrator.
    let after = Evolve.fold turn.Before page.Events
    let seen = PlayersView.seenOn turn.Previous page.Events writing after

    {| Slice = Slice.narratorsState false seen turn.Previous
       State = Slice.narratorsState false seen []
       Summaries = Slice.storySoFar turn.Previous |> String.concat "\n"
       // The words play sends, and its note on who could not act (#385).
       Said = Commands.pageSaid turn.Before page
       Unable = Prompts.unableNote turn.Before after (page.Actions |> List.map _.Actor)
       Beat = page.Beat
       Facts = Slice.playersFacts seen turn.Before after (page.Events |> List.filter (fun event -> not event.IsRoundBegan))
       Worn = Prompts.wornPhrases (turn.Previous |> List.map _.Narration) |}

let resolverNote (turn: Turn) = NotebookPrompts.notebookNote turn.Before turn.Previous false

let resolverSlice (turn: Turn) = Slice.resolversState false turn.Before turn.Previous

let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)
let percent hits total = if total = 0 then "-" else $"{100.0 * float hits / float total:F0}%%"
