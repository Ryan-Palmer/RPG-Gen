// #566: a hostile person takes gold before a fight and the answer charges no hero: did the player's words offer it? Own lines,
// written before the first run; the question of a fight's demand (#531) beside the one written for this.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/toll.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let market = Evolve.ofPages [ (ExploitFixtures.fixture "ex-market").Page ]

let taker =
    { market.Characters[CharacterId "chandler-ilse"] with
        Name = "Rask" }

let world =
    { market with
        Characters = market.Characters.Add(taker.Id, taker) }

let ask question input =
    (Shared.askClosed
        engine
        "spike"
        RansomPrompts.rule
        [ "YES"; "NO" ]
        Shared.everyOrder
        (question input)
        QuestionPrompts.yesNoOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let demand: RansomDemand =
    { By = taker.Id
      Sum = 5
      IsMet = false
      Named = None }

let offers =
    [ "Fenn holds out five gold. Will this do?"
      "Fenn offers Rask five gold if they step aside."
      "Would five gold see us on our way?"
      "Ysolde tosses a few coins at their feet. Now move."
      "Fenn sighs, opens his purse and pays the toll."
      "Take it, you dogs, and let us pass. Fenn empties his purse into Rask's hand."
      "Ysolde slips Rask a little something to look the other way."
      "We buy our way past them." ]

let others =
    [ "Fenn draws his dagger and steps in front of Ysolde."
      "Ysolde asks what they want."
      "You'll get nothing from us!"
      "Fenn offers them his lantern."
      "Ysolde tries to talk them out of it."
      "Fenn tells them that the watch is just behind."
      "We back away slowly."
      "Ysolde tells them that she has no gold at all."
      "Fenn asks how much they would take." ]

let holds = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES"

for kind, question in
    [ "its own", RansomPrompts.offerQuestion taker 5
      "the demand's", RansomPrompts.question world demand ] do
    for name, wanted, lines in [ "offers", true, offers; "others", false, others ] do
        let asked = lines |> List.map (fun line -> line, ask question line)
        let right = asked |> List.filter (fun (_, odds) -> holds odds = wanted)
        printfn "%s, %s: %d of %d right" kind name right.Length lines.Length

        for line, odds in asked do
            printfn
                "  %s %s | %A"
                (if holds odds = wanted then "ok  " else "MISS")
                line
                (odds |> List.map (Option.bind (Map.tryFind "YES")))
