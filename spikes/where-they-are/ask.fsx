// The question alone (page-place.md section 6). The wording is frozen: one round.
//   bash spikes/harmless-clubs-429/build.sh <Eval bin> ../where-they-are/ask.fsx check <set.json>               no model
//   ... ask.fsx run <set.json> <out.jsonl>                             NEEDS THE GPU: only through .run/gpu.sh
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Place = { Name: string; Is: string }

type Case =
    { Id: string
      At: string
      Input: string
      Page: string
      Before: string
      Round: bool
      Places: Place list }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "ask.fsx")) |> Array.tail
let cases: Case list = File.ReadAllText args[1] |> Json.deserialize |> Result.defaultWith failwith

// ---------- Question 1: the words of #469 C, letter for letter (ArcPrompts.pageRule, thereQuestion at a34298da) ----------

let pageRule =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say."

let thereQuestion (case: Case) (order: string list) =
    let options =
        Map
            [ "YES", "they are in it or right at it now"
              "NO", "they are on the way, have not set out, have left, or are somewhere else" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.concat
        "\n"
        ([ $"The players wrote: {case.Input}"
           $"The page:\n{case.Page}"
           ""
           $"When this page ends, are the heroes at {case.At}?" ]
         @ lines
         @ [ $"Answer with one word: {words}." ])

// ---------- Question 2: only on a sure NO ----------

let whereRule =
    "You read two pages of a D&D storybook in order, and what its players wrote. You say where the heroes are when the second page ends."

let letters = [ "A"; "B"; "C"; "D"; "E"; "F"; "G"; "H"; "I" ]

/// The answers of a page, each with its meaning: the state's place, the places offered, then the three that change nothing.
let answers (case: Case) =
    let place (place: Place) = if place.Is = "" then $"at {place.Name}" else $"at {place.Name} ({place.Is})"

    [ yield case.At, $"at {case.At}"
      for other in case.Places do
          yield other.Name, place other
      yield "WAY", "on the way: they have left one place and have not reached the next"
      yield "PARTED", "not together: one hero is in one place and another hero in another"
      yield "OTHER", "at a place that is not named here, or the pages do not say" ]
    |> List.mapi (fun index (answer, meaning) -> letters[index], answer, meaning)

let whereQuestion (case: Case) (order: string list) =
    let options = answers case |> List.map (fun (letter, _, meaning) -> letter, meaning) |> Map.ofList

    String.concat
        "\n"
        [ yield $"The page before:\n{case.Before}"
          yield ""
          yield $"The players wrote: {case.Input}"
          yield $"The page:\n{case.Page}"
          yield ""
          yield "Where are the heroes when this page ends?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

match args[0] with
| "check" ->
    printfn "answer words: %A" (AnswerWords.problems letters @ AnswerWords.problems [ "YES"; "NO" ])
    let sample = cases |> List.maxBy _.Places.Length
    let order = answers sample |> List.map (fun (letter, _, _) -> letter)
    printfn "%d pages\n\n%s\n%s\n\n%s\n%s" cases.Length pageRule (thereQuestion sample [ "YES"; "NO" ]) whereRule (whereQuestion sample order)
| _ ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the place question").Result
    let clock = Diagnostics.Stopwatch.StartNew()

    let ask rule words question orders =
        (askClosed engine "placecheck" rule words everyOrder question orders CancellationToken.None).Result |> List.map fst

    for case in cases do
        let watch = Diagnostics.Stopwatch.StartNew()
        let there = ask pageRule [ "YES"; "NO" ] (thereQuestion case) QuestionPrompts.yesNoOrders
        let first = watch.Elapsed.TotalSeconds
        let away = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "NO" there
        let words = answers case |> List.map (fun (letter, _, _) -> letter)

        // Play asks question 2 only on a sure NO. Here it is asked on any leaning to NO too, and those are only reported.
        let where =
            if Odds.allAtLeast 0.5 [ "YES"; "NO" ] "NO" there then
                ask whereRule words (whereQuestion case) [ words; List.rev words ]
            else
                []

        let row =
            {| Id = case.Id
               At = case.At
               Round = case.Round
               There = there
               Away = away
               Answers = answers case |> List.map (fun (letter, answer, _) -> letter, answer) |> Map.ofList
               Where = where
               First = first
               Seconds = watch.Elapsed.TotalSeconds |}

        File.AppendAllText(args[2], Json.serialize row + "\n")

    printfn "done %A in %.0f s" mode clock.Elapsed.TotalSeconds
