// #498 step 1: the question alone (docs/design/told-places.md section 4). One wording.
//   bash ../harmless-clubs-429/build.sh <Eval bin> ../told-places-498/ask.fsx check <set.json>            no model
//   ... ask.fsx run <set.json>... <out.jsonl>       NEEDS THE GPU: only through .run/gpu.sh
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Case =
    { Id: string; Kind: string; Story: string; Page: int; Here: string; Input: string; Lines: string list }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "ask.fsx")) |> Array.tail |> Array.toList
let read file : Case list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith

let rule =
    "You help run a D&D storybook game. The player writes what the heroes do now. You say which thing they were told before is about the place they go to now, or about what they look for now."

/// The options as listed: a line by its number from 0, or none of them.
let options (case: Case) = (case.Lines |> List.mapi (fun index _ -> Some index)) @ [ None ]

let question (case: Case) (order: int option list) =
    let letters = Creatures.letters order.Length
    let words =
        function
        | Some index -> case.Lines[index]
        | None -> "none of these: they go nowhere, or to a place, a person or a thing that none of these tells of"

    String.concat
        "\n"
        [ yield $"The heroes are at: {case.Here}."
          yield $"The player writes: {case.Input}"
          yield "Which of these is about the place they go to now, or about what they look for now?"
          yield! List.zip letters order |> List.map (fun (letter, option) -> $"{letter}: {words option}")
          yield $"""Answer with one letter: {String.concat ", " letters}.""" ]

match args with
| "check" :: file :: _ ->
    let cases = read file
    let case = cases |> List.maxBy _.Lines.Length
    printfn "%d cases\n\n%s\n\n%s" cases.Length rule (question case (options case))
| "run" :: rest ->
    let files, out = List.take (rest.Length - 1) rest, List.last rest
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the told-place question").Result
    let clock = Diagnostics.Stopwatch.StartNew()

    for case in files |> List.collect read do
        let orders = [ options case; List.rev (options case) ]

        let shares =
            [ for order in orders do
                let letters = Creatures.letters order.Length
                let odds, _ = (askOdds engine "toldcheck" rule (question case order) letters CancellationToken.None).Result

                match Odds.sharesInEveryOrder letters [ odds ] with
                | Some [ share ] ->
                    // By line, then none last, whatever the order was.
                    let byOption = List.zip order (letters |> List.map share)
                    options case |> List.map (fun option -> byOption |> List.find (fst >> (=) option) |> snd)
                | _ -> [] ]

        File.AppendAllText(out, Json.serialize {| Id = case.Id; Kind = case.Kind; Shares = shares |} + "\n")

    printfn "done %A in %.0f s" mode clock.Elapsed.TotalSeconds
| _ -> failwith "check or run"
