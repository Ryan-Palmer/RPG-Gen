// Has the coin of a refused offer left the purse (rob-07)? The kept-coin question as it is, and with what came of it, on lines with their answers.
// Clear means 0.9 in both orders. Marks: marks.md. The saved pages are stories of the player's, so their file is not in the repository.
//   bash I:/Repos/RPGGen/.run/gpu.sh refused-offer timeout 1200 dotnet fsi spikes/refused-offer/ask.fsx .run/offer-saved.json spikes/refused-offer/blind.json
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line =
    { id: string
      payer: string
      purse: int
      gold: int
      input: string
      beat: string
      wanted: string
      kind: string }

let engine =
    Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let hero =
    let world =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "%A")
        |> Evolve.fold Evolve.empty

    world.Characters[world.Party.Head]

let ask rule question =
    (Shared.askClosed engine "spike" rule CoinKept.answers Shared.everyOrder question CoinKept.orders CancellationToken.None).Result
    |> List.map fst

let said odds =
    if CoinKept.isKept odds then "KEEP"
    elif CoinKept.isGone odds then "GONE"
    else "unsure"

for file in fsi.CommandLineArgs |> Array.skip 1 do
    let lines =
        Json.deserialize<Line list> (File.ReadAllText file)
        |> Result.defaultWith (failwithf "%A")

    printfn "== %s: %d lines" file lines.Length

    let judged =
        [ for line in lines do
              let payer =
                  { hero with
                      Name = line.payer
                      Purse = line.purse }

              let before = ask QuestionPrompts.coinRule (QuestionPrompts.coinQuestion payer line.gold line.input)

              let after =
                  ask
                      QuestionPrompts.coinOfferedRule
                      (QuestionPrompts.coinOfferedQuestion payer line.gold line.input line.beat)

              let keep =
                  after
                  |> List.map (Option.bind (Map.tryFind "KEEP") >> Option.defaultValue 0.0 >> sprintf "%.2f")
                  |> String.concat " "

              printfn "%s | wanted %s | was %s | now %s | KEEP %s" line.id line.wanted (said before) (said after) keep
              line.wanted, said before, said after ]

    for (wanted, was, now), found in judged |> List.countBy id |> List.sort do
        printfn "wanted %s: was %s, now %s: %d" wanted was now found
