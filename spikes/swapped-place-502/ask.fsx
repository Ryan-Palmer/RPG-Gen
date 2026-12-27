// #502 step 1: the question on a move, alone (docs/design/swapped-place.md section 6). The wording below is frozen: one round.
//   bash ../harmless-clubs-429/build.sh <Eval bin> ../swapped-place-502/ask.fsx check <set.json> <near.json>              no model
//   ... ask.fsx run <set.json> <near.json> <out.jsonl>            NEEDS THE GPU: only through .run/gpu.sh
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Case = { Id: string; Input: string; Here: string; HereIs: string; There: string; ThereIs: string }
type Near = { Id: string; Place: string; Input: string; Here: string; HereIs: string }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "ask.fsx")) |> Array.tail
let read file = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
let cases: Case list = read args[1]
let near: Near list = read args[2]

let rule = "You help run a D&D storybook game. The player writes what the party does, and the party has then been moved to a place. You say how that place fits the player's words."
let words = [ "A"; "B"; "C"; "D" ]

let moveQuestion (case: Case) (order: string list) =
    let options =
        Map
            [ "A", $"they name a place to go to, and {case.There} is that place, or a part of it, perhaps under another name"
              "B", $"they name a place to go to, and {case.There} is on the way there"
              "C", "they name no place to go to: they follow, flee, search, talk, rest, or go on, in, up or down"
              "D", $"they name a place to go to, and it is a different place from {case.There}" ]

    String.concat
        "\n"
        [ yield $"The party was at: {case.Here}. {case.HereIs}"
          yield $"The player wrote: {case.Input}"
          yield $"The party is now at: {case.There}. {case.ThereIs}"
          yield "How does this place fit the player's words?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

let nearRule = "You help run a D&D storybook game. You say whether a place could be found where the story is."

let nearQuestion (item: Near) (order: string list) =
    let options =
        Map
            [ "YES", "such a place could well be near here, in this land and this age, even if nobody has told of it yet"
              "NO", "such a place cannot be here: it belongs to another land, another age or another world, or is far beyond a walk" ]

    String.concat
        "\n"
        [ yield $"The party is at: {item.Here}. {item.HereIs}"
          yield $"The player wrote: {item.Input}"
          yield "Could the place the player names be near here?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

match args[0] with
| "check" ->
    printfn "answer words: %A" (AnswerWords.problems words @ AnswerWords.problems [ "YES"; "NO" ])
    printfn "%d moves, %d places\n\n%s\n%s\n\n%s\n%s" cases.Length near.Length rule (moveQuestion cases.Head words) nearRule (nearQuestion near.Head [ "YES"; "NO" ])
| _ ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the swapped-place question").Result
    let clock = Diagnostics.Stopwatch.StartNew()

    let ask kind id rule words question orders =
        let odds = (askClosed engine "swapcheck" rule words everyOrder question orders CancellationToken.None).Result |> List.map fst
        File.AppendAllText(args[3], Json.serialize {| Kind = kind; Id = id; Odds = odds |} + "\n")

    for case in cases do
        ask "move" case.Id rule words (moveQuestion case) [ words; List.rev words ]

    for item in near do
        ask "near" item.Id nearRule [ "YES"; "NO" ] (nearQuestion item) QuestionPrompts.yesNoOrders

    printfn "done %A in %.0f s" mode clock.Elapsed.TotalSeconds
