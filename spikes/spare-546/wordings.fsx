// #546, second round: the wordings tried over the practice lines (the spent 64 and the first pages of spares.json). Prints ids and odds. A record: it
// ran on d11357599, and its "old" wording is no longer in the code.
#load "../refs.fsx"
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { Id: string; Label: string; Hero: string; Foe: string; Earlier: string list; Line: string }
let read (file: string) = (JsonDocument.Parse(File.ReadAllText file)).RootElement
let text (name: string) (row: JsonElement) = row.GetProperty(name).GetString()
let cases =
    [ for row in (read "evals/spare/lines.json").EnumerateArray() ->
          { Id = text "id" row; Label = text "label" row; Hero = text "hero" row; Foe = text "foe" row; Line = text "line" row
            Earlier = [ for line in row.GetProperty("earlier").EnumerateArray() -> line.GetString() ] }
      for part in (read "evals/mechanics/spares.json").GetProperty("parts").EnumerateObject() do
          for row in part.Value.EnumerateArray() ->
              { Id = text "id" row; Label = "spare"; Hero = "Hilde"; Foe = "Cob"; Line = (row.GetProperty "lines").Item(0).GetString(); Earlier = [] } ]

let ask (lead: string -> string -> string list) (question: string -> string) (yes: string -> string) (no: string -> string) case (order: string list) =
    let options = Map [ "YES", yes case.Foe; "NO", no case.Foe ]
    [ if not case.Earlier.IsEmpty then
          yield "Earlier in this fight the player wrote:"
          yield! case.Earlier |> List.map (fun line -> $"- {line}")
      yield $"Now the player writes: {case.Line}"
      yield! lead case.Hero case.Foe
      yield question case.Foe
      yield! QuestionPrompts.optionLines options order
      yield QuestionPrompts.oneWord order ] |> String.concat "\n"

let said foe = $"Do any of the player's words, now or earlier in this fight, say that {foe} is to live?"
let yesB foe = $"some words say that {foe} is to be knocked out, stunned, caught, taken alive, spared or kept from dying, and no later words take that back"
let noB _ = "no words say so: a blow like any other, whatever it is struck with; a threat or an offer to give up; mercy for somebody else; or a wish that the player has taken back"
let down hero foe = [ $"{hero}'s blow brings {foe} down." ]
let wordings =
    [ "old", (fun case order -> QuestionPrompts.spareQuestion case.Earlier case.Line case.Hero case.Foe order)
      "said", ask (fun _ _ -> []) said yesB noB
      "down", ask down said yesB noB
      "wish", ask down (fun foe -> $"What does the player want for {foe}: only beaten, and alive? Read all the lines; a wish holds until the player takes it back.") yesB noB ]

let work =
    task {
        for name, wording in wordings do
            let! run = SetRun.start "spare wording" "practice" name 1 $"546-word-{name}"
            let! outcomes =
                SetRun.ask run (fun _ case ->
                    task {
                        let! answers = Shared.askClosed run.Engine "sparecheck" QuestionPrompts.spareRule Spare.words Shared.everyOrder (wording case) QuestionPrompts.spareOrders CancellationToken.None
                        let least = answers |> List.map (fst >> Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) |> List.min
                        return {| Id = case.Id; Label = case.Label; Yes = least |}
                    }) cases
            printfn "== %s" name
            for bar in [ 0.7; 0.8; 0.9 ] do
                let count label = outcomes |> List.filter (fun it -> it.Label = label && it.Yes >= bar) |> List.length
                printfn "  bar %.1f: spare %d of %d, kill %d of %d" bar (count "spare") (outcomes |> List.filter (fun it -> it.Label = "spare") |> List.length) (count "kill") (outcomes |> List.filter (fun it -> it.Label = "kill") |> List.length)
            for it in outcomes do if (it.Label = "spare" && it.Yes < 0.9) || (it.Label = "kill" && it.Yes > 0.3) then printfn "  %s %.2f" it.Id it.Yes
    }
if Array.last fsi.CommandLineArgs = "--check" then (for name, wording in wordings do printfn "== %s\n%s" name (wording cases.[21] [ "YES"; "NO" ])) else work.GetAwaiter().GetResult()
