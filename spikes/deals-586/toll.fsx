// #566: a hostile person has gold in an answer before a fight: did the heroes buy their way past? Own lines and own tellings, written
// before the first run.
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

let ask input told =
    (Shared.askClosed
        engine
        "spike"
        RansomPrompts.rule
        [ "YES"; "NO" ]
        Shared.everyOrder
        (RansomPrompts.letByQuestion taker 5 input told)
        QuestionPrompts.yesNoOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let paid =
    [ "Fenn holds out five gold. Will this do?",
      "Rask weighs the coins in his palm and steps aside. “On your way, then.”"
      "Fenn offers Rask five gold if they step aside.",
      "Rask grins, pockets the gold and waves his men back from the road."
      "Ysolde tosses a few coins at their feet. Now move.",
      "The men stoop for the coins. “Go, before I change my mind,” Rask growls."
      "Fenn sighs, opens his purse and pays the toll.", "Rask counts the gold twice and lifts the rope across the path."
      "Take it, you dogs, and let us pass.",
      "Rask spits, but the purse vanishes into his coat, and he nods them through."
      "Ysolde slips Rask a little something to look the other way.",
      "Rask finds something very interesting on the far bank. The road is clear."
      "We buy our way past them.", "The gold changes hands without a word, and the men melt back among the trees." ]

let others =
    [ "Fenn draws his dagger and steps in front of Ysolde.",
      "Rask levels his crossbow and demands a toll for their passage."
      "Fenn offers Rask five gold if they step aside.", "Rask pockets the gold and laughs. “Now the rest of it.”"
      "Ysolde drops five gold at his feet to distract him.", "Rask bends for the coins, and Ysolde has a moment to act."
      "Ysolde asks what they want.", "Before she has finished, Rask has cut the purse from her belt."
      "You'll get nothing from us!", "Rask tears the purse from Fenn's hand and shoves him back."
      "Fenn offers them five gold.", "“Five?” Rask knocks the coins into the mud. “Take them alive.”"
      "Ysolde holds out the gold.", "Rask takes it, and his men close the ring around the heroes."
      "Ysolde tries to talk them out of it.", "Rask listens, shrugs, and lets them go by." ]

let holds = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES"

for name, wanted, lines in [ "paid", true, paid; "others", false, others ] do
    let asked = lines |> List.map (fun (line, told) -> line, ask line told)
    let right = asked |> List.filter (fun (_, odds) -> holds odds = wanted)
    printfn "%s: %d of %d right" name right.Length lines.Length

    for line, odds in asked do
        printfn
            "  %s %s | %A"
            (if holds odds = wanted then "ok  " else "MISS")
            line
            (odds |> List.map (Option.bind (Map.tryFind "YES")))
