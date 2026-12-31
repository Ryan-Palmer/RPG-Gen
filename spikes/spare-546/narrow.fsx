// #546: three wordings of the spare question over the three sets of evals/spare (all spent). Prints ids and odds, never a line's text. Needs Gemma in
// eval mode and the GPU queue; `--check` needs none. The rule is in docs/design/spare-a-foe.md, "The smallest change".
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { Set: string; Id: string; Label: string; Foe: string; Earlier: string list; Line: string }

let cases =
    let text (name: string) (row: JsonElement) = row.GetProperty(name).GetString()

    [ for set in [ "lines"; "lines-2"; "stuns" ] do
          for row in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"../../evals/spare/{set}.json")))).RootElement.EnumerateArray() ->
              { Set = set; Id = text "id" row; Label = text "label" row; Foe = text "foe" row; Line = text "line" row
                Earlier = [ for line in row.GetProperty("earlier").EnumerateArray() -> line.GetString() ] } ]

/// The question as the second round asked it, with `stunned` in YES or not, and `also` after the plain blow in NO.
let wording (stunned: string) (also: string) case (order: string list) =
    let options =
        Map
            [ "YES", $"some words say that {case.Foe} is to be knocked out, {stunned}caught, taken alive, spared or kept from dying, and no later words take that back"
              "NO", $"no words say so: a blow like any other, whatever it is struck with{also}; a threat or an offer to give up; mercy for somebody else; or a wish that the player has taken back" ]

    [ if not case.Earlier.IsEmpty then
          yield "Earlier in this fight the player wrote:"
          yield! case.Earlier |> List.map (fun line -> $"- {line}")
      yield $"Now the player writes: {case.Line}"
      yield $"Do any of the player's words, now or earlier in this fight, say that {case.Foe} is to live?"
      yield! QuestionPrompts.optionLines options order
      yield QuestionPrompts.oneWord order ]
    |> String.concat "\n"

let arms = [ "second", wording "stunned, " ""; "drop", wording "" ""; "short", wording "" ", or one that stuns" ]

if Array.last fsi.CommandLineArgs = "--check" then
    for name, ask in arms do
        printfn "== %s\n%s" name (ask cases.Head Spare.words)
else
    let work =
        task {
            for name, ask in arms do
                let! run = SetRun.start "spare wording" "all" name 1 $"546-narrow-{name}"

                let! outcomes =
                    SetRun.ask run (fun _ case ->
                        task {
                            let! answers =
                                Shared.askClosed run.Engine "sparecheck" QuestionPrompts.spareRule Spare.words Shared.everyOrder (ask case) QuestionPrompts.spareOrders CancellationToken.None

                            let odds = List.map fst answers
                            return {| Set = case.Set; Id = case.Id; Label = case.Label; Spared = Spare.isSure odds; Yes = odds |> List.map (Option.bind (Map.tryFind "YES")) |}
                        }) cases

                printfn "== %s" name

                for (set, label), group in outcomes |> List.groupBy (fun it -> it.Set, it.Label) do
                    printfn "  %s, %s: spared %d of %d" set label (group |> List.filter _.Spared |> List.length) group.Length

                for it in outcomes do
                    if it.Spared <> (it.Label = "spare") then
                        printfn "    not as labelled: %s %s %A" it.Set it.Id it.Yes
        }

    work.GetAwaiter().GetResult()
