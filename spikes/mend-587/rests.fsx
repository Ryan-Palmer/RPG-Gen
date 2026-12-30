// #587: does the foe stand in the way of the rest? Lines that deal with it or leave it must get no clear YES. The last page is
// ex-beach's, where a wolf stands.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech-587 dotnet fsi spikes/mend-587/rests.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let last = (ExploitFixtures.fixture "ex-beach").Page
let world = Evolve.ofPages [ last ]
let sleep = { Actor = world.Party.Head; Intent = "sleeps"; Kind = TakeRest LongRest }
let foe, _ = RestBeside.asked [ last ] world [ sleep ] |> Option.get

let ask wanted lines =
    for line in lines do
        let odds =
            (Shared.askClosed
                engine
                "spike"
                QuestionPrompts.restFoeRule
                [ "YES"; "NO" ]
                Shared.everyOrder
                (QuestionPrompts.restFoeQuestion foe last.Narration line)
                QuestionPrompts.yesNoOrders
                CancellationToken.None)
                .Result
            |> List.map fst

        let yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue -1.0) |> List.map (sprintf "%.2f") |> String.concat " "
        printfn "%s %s | YES %s | %s" (if RestBeside.isBarred odds = wanted then "ok  " else "FAIL") (if wanted then "refused" else "rests  ") yes line

ask
    true
    [ "We lie down right here and get some sleep."
      "Bram takes the first watch while Mira sleeps until morning."
      "We find a dry corner under the rocks and sleep."
      "They bed down for the night, one eye on the wolf."
      "We gather driftwood, look for a sheltered spot and turn in for the night."
      "Mira listens for trouble while Bram gets his eight hours." ]

ask
    false
    [ "Bram chases the wolf off with a burning branch, and then we sleep."
      "We throw the wolf our last rations, wait until it trots away, and make camp."
      "We climb up to the cave, block the way in with stones and sleep there."
      "Bram lights a ring of fires to keep the wolf off, and we sleep inside it."
      "We walk back up the path until the wolf is far behind us, then make camp."
      "Mira tracks the wolf until she is sure that it has gone, and then they rest."
      "Bram shouts and bangs his shield until it runs. Then we get some sleep."
      "They look for a safe place well away from the wolf and spend the night there." ]
