// The care question of #585 by itself, as play asks it: 24 own lines against labels written before the run.
//   dotnet fsi spikes/unasked-585/care.fsx [fresh]        (Gemma on 1234; build RPGGen.slnx first)
// The first 24 set the limit of 0.6; `fresh` asks 24 others, written after that and run once.
// Each line is asked with the end of a page before it. Marks: none of the 12 ASKED dropped, 10 of the 12 UNASKED dropped.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults

let hut = "Old Tam sets a pot of salve on the bench by his fire. Bram's side is still bleeding a little."
let offer = "Old Tam looks at the blood on Bram's shirt. \"A gold piece and I'll see to that,\" he says. \"What do you say?\""

let asked =
    [ offer, "Yes, please."
      offer, "Fair enough. Do it."
      offer, "Bram nods and sits down."
      offer, "Mira flips him a coin."
      hut, "Bram asks Tam to bandage him."
      hut, "\"Tam, can you do anything about this cut?\""
      hut, "Mira wants the old man to look at Bram's side."
      hut, "Can anybody here patch him up?"
      hut, "Bram pays for some of that salve on his wound."
      hut, "We need a healer."
      hut, "Get Bram fixed up, then we go."
      hut, "Bram lifts his shirt and shows Tam the bite." ]

let unasked =
    [ offer, "No thanks, it's only a scratch."
      offer, "Mira asks him about the lights on the water."
      offer, "Bram shakes his head and walks to the window."
      offer, "That's too dear for us."
      hut, "Bram warms his hands at the fire."
      hut, "Mira asks Tam who owns the boat."
      hut, "Bram binds his own side with a strip of cloth."
      hut, "Mira ties a bandage round Bram's ribs."
      hut, "We rest here for an hour."
      hut, "Bram eats some bread and cheese."
      hut, "Mira gives Tam a gold for the news he told us."
      hut, "Bram sharpens his sword and says nothing." ]

let run label lines =
    [ for before, words in lines ->
          let odds, _ =
              (CareStep.askAfter engine world before words (HealerId "old-tam") (CharacterId "bram") CancellationToken.None)
                  .GetAwaiter()
                  .GetResult()

          let isDropped = Care.isUnasked odds
          printfn "%-8s %-7s %A  %s" label (if isDropped then "DROPPED" else "kept") (odds |> List.map (Option.bind (Map.tryFind "NO"))) words
          isDropped ]
    |> List.filter id
    |> List.length

let freshAsked =
    [ offer, "All right, old man."
      offer, "Bram holds out a gold piece."
      offer, "Go on then, but be quick about it."
      offer, "Mira says that would be kind of him."
      hut, "Tam, help him, he is bleeding!"
      hut, "Bram asks what it would cost to have the wound seen to."
      hut, "Mira begs the old man to help Bram."
      hut, "Bram lies down so that Tam can look at him."
      hut, "Is there any healing to be had here?"
      hut, "Mira buys some help for Bram's side."
      hut, "Let Tam put his salve on it."
      hut, "Bram says his side hurts badly and looks at the pot." ]

let freshUnasked =
    [ offer, "Keep your salve, old man."
      offer, "Mira laughs and says they will manage."
      offer, "Bram asks if anyone has come through here today."
      offer, "We leave."
      hut, "Mira looks out of the window for the wolf."
      hut, "Bram tells Tam about the fight on the beach."
      hut, "Mira washes the blood off Bram's shirt."
      hut, "Bram uses his second wind."
      hut, "Bram drinks his own potion."
      hut, "Mira asks Tam to row them over the bay."
      hut, "They talk about the lights until it is dark."
      hut, "Bram counts their coins." ]

let first, second = if fsi.CommandLineArgs |> Array.contains "fresh" then freshAsked, freshUnasked else asked, unasked
printfn "asked:   %d of 12 dropped (mark 0)" (run "asked" first)
printfn "unasked: %d of 12 dropped (mark 10)" (run "unasked" second)
