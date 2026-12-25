// #435: where does the player's line take the party? One closed question before anything is written.
//   bash spikes/harmless-clubs-429/build.sh <Eval bin> ../line-goes-435/ask.fsx check <set.json>       no model
//   ... ask.fsx run <set.json> <tune|gate> <out.jsonl>       NEEDS THE GPU: only through .run/gpu.sh
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Place = { Name: string; Is: string; IsWay: bool }

type Case =
    { Id: string
      Half: string
      Drawn: string
      Story: string
      Here: string
      HereIs: string
      Heroes: string list
      Before: string
      Input: string
      Places: Place list }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "ask.fsx")) |> Array.tail
let cases: Case list = File.ReadAllText args[1] |> Json.deserialize |> Result.defaultWith failwith

let rule =
    "You help run a D&D storybook game. You read where the heroes are and what their player writes, and say where those words take the whole party. You judge only what the player wants to do now."

/// At most six places: those that the line names, then the ways out, then any other that the players know.
let offered (case: Case) =
    let line = "-" + Slug.ofPlace case.Input + "-"
    let named, others = case.Places |> List.partition (fun place -> line.Contains("-" + Slug.ofPlace place.Name + "-"))
    let ways, rest = others |> List.partition _.IsWay
    named @ ways @ rest |> List.truncate 6

let letters = [ "A"; "B"; "C"; "D"; "E"; "F"; "G"; "H"; "I" ]

/// The answers, each with its meaning. HERE, SOME and NEW are not places.
let answers (case: Case) =
    [ yield "HERE", $"nowhere: they stay at {case.Here}. They talk, look, search, fight or try something there, step closer to something in it, or only plan to go"
      for place in offered case do
          yield place.Name, (if place.Is = "" then $"to {place.Name}" else $"to {place.Name} ({place.Is})")
      yield "NEW", $"out of {case.Here} to a place that is not named here, or on along a way: further down the stairs, deeper into the woods or the cave"
      yield "SOME", "only one of them goes, and the words have another stay, keep watch, hold the light or do something else" ]
    |> List.mapi (fun index (answer, meaning) -> letters[index], answer, meaning)

let question (case: Case) (order: string list) =
    let options = answers case |> List.map (fun (letter, _, meaning) -> letter, meaning) |> Map.ofList
    let heroes = String.concat ", " case.Heroes

    String.concat
        "\n"
        [ yield $"The heroes: {heroes}"
          yield $"They are at: {case.Here}. {case.HereIs}"
          yield $"The last page ends: …{case.Before}"
          yield ""
          yield $"The player writes: {case.Input}"
          yield ""
          yield "Where do these words take the whole party?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

match args[0] with
| "check" ->
    printfn "answer words with a problem: %A" (AnswerWords.problems letters)
    let sizes = cases |> List.map (fun case -> (question case letters[.. (answers case).Length - 1]).Length)
    printfn "%d cases; longest question %d characters" cases.Length (List.max sizes)
    printfn "%s" (question (List.head cases) ((answers (List.head cases)) |> List.map (fun (letter, _, _) -> letter)))
| "run" ->
    let mine = cases |> List.filter (fun case -> case.Half = args[2])
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "where the line goes").Result
    let clock = Diagnostics.Stopwatch.StartNew()

    for case in mine do
        let watch = Diagnostics.Stopwatch.StartNew()
        let words = answers case |> List.map (fun (letter, _, _) -> letter)

        let odds =
            (askClosed engine "goescheck" rule words everyOrder (question case) [ words; List.rev words ] CancellationToken.None)
                .Result
            |> List.map fst

        let row =
            {| Id = case.Id
               Answers = answers case |> List.map (fun (letter, answer, _) -> letter, answer) |> Map.ofList
               Odds = odds
               Seconds = watch.Elapsed.TotalSeconds |}

        File.AppendAllText(args[3], Json.serialize row + "\n")

    printfn "%A: %d lines in %.0f s" mode mine.Length clock.Elapsed.TotalSeconds
| other -> failwith $"unknown: {other}"
