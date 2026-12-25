// #435: where does the player's line take the party? One closed question before anything is written.
//   bash spikes/harmless-clubs-429/build.sh <Eval bin> ../line-goes-435/ask.fsx check <set.json>       no model
//   ... ask.fsx run <set.json> <tune|gate> <first.jsonl> <all.jsonl>       NEEDS THE GPU: only through .run/gpu.sh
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

/// The second question, asked only when the first one's answers that lead away hold `sure` in both orders.
let allRule =
    "You help run a D&D storybook game. You read where the heroes are and what their player writes, and say whether one of them leaves. You judge only what the player wants to do now."

let allQuestion (case: Case) (hero: string) (order: string list) =
    let others = case.Heroes |> List.except [ hero ] |> String.concat " and "

    let options =
        Map
            [ "YES", $"{hero} goes away from {case.Here}: walks, leads, follows, is led or is carried, with {others}"
              "NO", $"the words give {hero} something else to do, such as to keep watch, hold a light, ready a spell, search or talk, while {others} goes; or {hero} only steps closer to something, or tries a door" ]

    String.concat
        "\n"
        [ yield $"The heroes: {hero} and {others}"
          yield $"They are at: {case.Here}. {case.HereIs}"
          yield $"The last page ends: …{case.Before}"
          yield ""
          yield $"The player writes: {case.Input}"
          yield ""
          yield $"Do these words take {hero} away from {case.Here}?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

let sure = 0.9

type First =
    { Id: string
      Answers: Map<string, string>
      Odds: Map<string, float> option list
      Seconds: float }

/// Every order gives the answers that lead away at least `sure` together.
let leads (first: First) =
    Odds.sharesInEveryOrder (first.Answers.Keys |> Seq.toList) first.Odds
    |> Option.exists (
        List.forall (fun share ->
            first.Answers
            |> Seq.filter (fun pair -> pair.Value <> "HERE" && pair.Value <> "SOME")
            |> Seq.sumBy (fun pair -> share pair.Key)
            >= sure)
    )

let engine = lazy (Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults)

let ask rule words question orders =
    (askClosed engine.Value "goescheck" rule words everyOrder question orders CancellationToken.None).Result |> List.map fst

/// Lines of the half with their first answers: read from `file`, or asked now and written there.
let firsts half (file: string) =
    if File.Exists file then
        File.ReadAllLines file |> Array.toList |> List.map (Json.deserialize<First> >> Result.defaultWith failwith)
    else
        [ for case in cases |> List.filter (fun case -> case.Half = half) do
              let watch = Diagnostics.Stopwatch.StartNew()
              let words = answers case |> List.map (fun (letter, _, _) -> letter)
              let odds = ask rule words (question case) [ words; List.rev words ]

              let row =
                  { Id = case.Id
                    Answers = answers case |> List.map (fun (letter, answer, _) -> letter, answer) |> Map.ofList
                    Odds = odds
                    Seconds = watch.Elapsed.TotalSeconds }

              File.AppendAllText(file, Json.serialize row + "\n")
              row ]

match args[0] with
| "check" ->
    printfn "answer words with a problem: %A" (AnswerWords.problems letters @ AnswerWords.problems [ "YES"; "NO" ])
    let case = List.head cases
    printfn "%s\n\n%s" (question case (answers case |> List.map (fun (letter, _, _) -> letter))) (allQuestion case case.Heroes.Head [ "YES"; "NO" ])
| "run" ->
    let mode = (ModelGuard.detect "where the line goes").Result
    let clock = Diagnostics.Stopwatch.StartNew()
    let first = firsts args[2] args[3]
    let led = first |> List.filter leads

    for one in led do
        let case = cases |> List.find (fun case -> case.Id = one.Id)
        let watch = Diagnostics.Stopwatch.StartNew()
        let odds = case.Heroes |> List.collect (fun hero -> ask allRule [ "YES"; "NO" ] (allQuestion case hero) QuestionPrompts.yesNoOrders)
        File.AppendAllText(args[4], Json.serialize {| Id = one.Id; All = odds; Seconds = watch.Elapsed.TotalSeconds |} + "\n")

    printfn "%A: %d lines, %d lead away, %.0f s" mode first.Length led.Length clock.Elapsed.TotalSeconds
| other -> failwith $"unknown: {other}"
