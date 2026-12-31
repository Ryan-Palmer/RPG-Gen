// #617: the care question after care was given and paid, on Gemma: as it was, and with the fact that the wound has been looked after.
//   dotnet fsi spikes/care-617/ask.fsx [fresh]        (Gemma on 1234; build RPGGen.slnx first)
// Without `fresh`: 12 own lines, to see that the words work. `fresh`: 24 lines by another writer, run once.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults

let page =
    "Bram laid a gold piece on the bench. Old Tam bit it, put it in his pocket and went to work. He washed the cut on Bram's arm with hot water, rubbed in the salve and tied a clean strip of linen round it. \"There,\" he said. \"Keep it dry.\" Mira watched from the door, where the rain had not stopped."

let offer = page + " Then he pointed his chin at Bram's knee. \"That one is open too. Another gold, and I'll see to it.\""

let own =
    [ "ASK", offer, "Yes."
      "ASK", offer, "Bram puts another coin on the bench."
      "ASK", page, "Bram asks him to do his leg as well."
      "ASK", page, "\"It still hurts. Can you do more?\""
      "ASK", page, "Do it again, he's still hurt."
      "ASK", page, "Mira pays Tam to go on until Bram is well."
      "OTHER", offer, "No, that will do."
      "OTHER", page, "Bram thanks him and eats the soup that he brings."
      "OTHER", page, "Bram admires the bandage."
      "OTHER", page, "\"Where did you learn that?\" asks Bram."
      "OTHER", page, "We rest by his fire."
      "OTHER", page, "Mira buys a loaf from the old man." ]

let fresh () =
    use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "fresh.json")))

    [ for one in doc.RootElement.EnumerateArray() ->
          let text (name: string) = one.GetProperty(name).GetString()
          text "label", text "before", text "line" ]

let isFresh = fsi.CommandLineArgs |> Array.contains "fresh"

for name, isAgain in [ "as it was", false; "given again", true ] do
    let results =
        [ for label, before, line in (if isFresh then fresh () else own) ->
              let odds, _ =
                  (CareStep.askAfter engine world isAgain before line (HealerId "old-tam") (CharacterId "bram") CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              let isRefused = Care.isUnasked odds
              printfn "%-11s %-5s %-7s %A  %s" name label (if isRefused then "REFUSED" else "care") (odds |> List.map (Option.bind (Map.tryFind "NO"))) line
              label, isRefused ]

    for label in [ "ASK"; "OTHER" ] do
        let mine = results |> List.filter (fst >> (=) label)
        printfn "%s: %s refused %d of %d" name label (mine |> List.filter snd |> List.length) mine.Length
