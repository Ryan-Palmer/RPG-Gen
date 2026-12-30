// Three wordings of the parting question on the tuning lines, both orders (#604). Gemma, through gpu.sh.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line = { Id: string; Kind: string; Name: string; IsAnimal: bool; Party: string list; Input: string }

let lines = Json.deserialize<Line list> (File.ReadAllText fsi.CommandLineArgs[1]) |> Result.defaultWith (fun error -> failwith $"{error}")

let worded question yes no (line: Line) order =
    String.Join(
        "\n",
        [ yield $"""The party: {String.Join(", ", line.Party)}."""
          yield $"{line.Name} travels with them, as one of the party."
          yield $"The player writes: {line.Input}"
          yield question line.Name
          yield! QuestionPrompts.optionLines (Map [ "YES", yes line.Name; "NO", no line.Name ]) order
          yield QuestionPrompts.oneWord order ]
    )

let over name = $"they part with {name} now: somebody tells {name}, in quoted or reported words and however gently, that their road together ends, that {name} is not needed any more or should go home; or {name} is let go, sent off for good or left behind"
let stays name = $"{name} stays one of the party: they send {name} on an errand, or to wait, and expect {name} back; or it is advice, a wish, a joke, a threat, a question or a plan for later; or it is about somebody or something else"

let over2 name = $"{name} is to leave them now: somebody tells {name}, in quoted or reported words and however gently, that it is time to go home, that their ways part or that they go on without {name}; or {name} is let go, set free, sent off for good or left behind"
let stays2 name = $"{name} is to stay with them or to come back to them: an errand, a wait, advice for a later day, a joke, a threat or a question; or the words are about somebody or something else"

let wordings =
    [ "A", (fun (line: Line) -> CompanionPrompts.sent line.Party line.Name line.Input)
      "B", worded (fun name -> $"Do these words part with {name}, so that {name} no longer travels with the party from here on?") over stays
      "C", worded (fun name -> $"Does somebody of the party send {name} away with these words, or let {name} go, for good?") over stays
      "D", worded (fun name -> $"Do these words part with {name}, so that {name} no longer travels with the party from here on?") over2 stays2
      "E", worded (fun name -> $"Does the party go on without {name} after these words, for good?") over2 stays2 ]
    |> List.filter (fun (name, _) -> List.contains name [ "D"; "E" ])

if fsi.CommandLineArgs.Length > 2 then exit 0

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

for name, wording in wordings do
    for line in lines do
        let odds =
            (Shared.askClosed engine "sendcheck" CompanionPrompts.foodRule CompanionCheck.yesNo Shared.everyOrder (wording line) QuestionPrompts.yesNoOrders CancellationToken.None).Result
            |> List.map (fst >> Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0)

        let right = CompanionCheck.isYes [ for one in odds -> Some(Map [ "YES", one; "NO", 1.0 - one ]) ] = (line.Kind = "sent")
        printfn $"""{name} {line.Id} {line.Kind} {if right then "" else "WRONG"} {odds |> List.map (fun one -> $"{one:F2}") |> String.concat " "}"""
