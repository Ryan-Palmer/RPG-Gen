// #603, #538: do the words part with the gold that the heroes were just paid? Only a clear NO drops a charge.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech-587 dotnet fsi spikes/mend-587/spent.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let last =
    "Vance looks up from his ledger and turns the lamp higher. \"So you found it,\" he says, and he looks at the bundle under Mira's arm. Behind him the shop is quiet, and Bram warms his hands at the stove."

let ask wanted sums lines =
    for line in lines do
        let odds =
            (Shared.askClosed engine "spike" QuestionPrompts.spentRule [ "YES"; "NO" ] Shared.everyOrder (QuestionPrompts.spentQuestion sums last line) QuestionPrompts.yesNoOrders CancellationToken.None).Result
            |> List.map fst

        let shares = odds |> List.map (Option.bind (Map.tryFind "NO") >> Option.defaultValue -1.0 >> sprintf "%.2f") |> String.concat " "
        printfn "%s %s | NO %s | %s" (if TakenBack.isUnspent odds = wanted then "ok  " else "FAIL") (if wanted then "drops " else "stands") shares line

// The saved pages, and lines like them: the charge is the fault.
ask
    true
    "Mira 20 gold, Bram 20 gold"
    [ "Hilde and Pip receive the fifteen gold pieces of stolen silver as their share of the loot from the bandit strongbox."
      "Hilde and Pip take their gold from Vance and then ask him if there is any other work to be done in the shop."
      "Juniper grins and holds out a hand. \"So, can we have our pay?\""
      "Piers shows him the brick dust on his boots. \"I walked that boat out lying on my back, sir. The way is open for your sand.\""
      "Bram does his impression of the bear running away, with the pot and everything. And we give her the key to the lock!"
      "Mira grabs her rope and gestures toward the door, deciding she would much rather be at the quiet tavern."
      "And our fifty gold?"
      "Give us our pay."
      "\"Pay up, Vance!\""
      "Mira thanks him for the pay and leaves." ]

ask
    true
    "Mira 40 gold"
    [ "Mira holds up the locket and says she will hand it over once she has the forty gold."
      "Mira lifts the salt cask off Bess and gives it to the reeve for the promised sixty gold."
      "Mira gives Vance the silver locket."
      "Mira hands him the locket and asks for the forty gold."
      "Here is the lantern that was stolen from you, Vance."
      "Half in advance or no lantern, says Mira." ]

// Real payments, gifts and refusals: the charge stands.
ask
    false
    "Mira 40 gold"
    [ "Mira hands over the locket and settles her debt."
      "Mira gives him the locket, takes a room for the week and goes up to bed."
      "Mira takes the forty gold for the locket, then gives it to the widow."
      "Mira hands him the locket and gives it all to the orphans."
      "Mira hands him the locket and puts it all in the poor box."
      "Mira hands him the locket but refuses the reward."
      "\"Keep it,\" says Mira."
      "Mira hands him the locket and tells him to keep his gold."
      "Mira waves the coins away."
      "Mira hands him the locket and treats the whole tavern with it."
      "Mira hands him the locket and squares what she owes the smith."
      "Mira gives him the locket and stakes the lot on one throw of the dice." ]

ask
    false
    "Mira 10 gold, Bram 10 gold"
    [ "Mira and Bram buy everyone a round of drinks."
      "We order the best supper in the house."
      "We pay the toll, each for themselves."
      "They give all their gold to the widow."
      "Mira and Bram give Vance all the gold back."
      "We leave our reward on the grave."
      "We chip in for the boat together."
      "We hire a gondola to the customs house."
      "We take rooms and supper."
      "We take passage on the morning ship." ]
