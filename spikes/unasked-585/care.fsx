// The care question of #585 by itself, as play asks it: 24 own lines against labels written before the run.
//   dotnet fsi spikes/unasked-585/care.fsx [fresh|whole]        (Gemma on 1234; build RPGGen.slnx first)
// The first 24 set the limit of 0.6; `fresh` asks 24 others, written after that and run once.
// `whole`: 24 more, each after a whole page whose offer, where there is one, stands early on it (written before their one run).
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
              (CareStep.askAfter engine world false before words (HealerId "old-tam") (CharacterId "bram") CancellationToken.None)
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

let evening =
    "Mira goes to the small window and rubs a clear patch in the dirt of the glass. Outside the tide has turned, and the boat knocks against its post. Far out on the black water two lights move side by side, slowly, as if somebody were walking there. She counts to twenty and they are gone.\n\nThe old man sees her look. He pulls his chair closer to the fire and puts on another piece of driftwood, which spits and burns green. \"They come most nights now,\" he says. \"My father saw them once, in a bad year. Nobody fished for a month after.\" He turns a wooden spoon over in his hands. On the shelf behind him stand a row of clay jars, a coil of rope and a brass bell with no tongue.\n\nThe wind drops. For a while there is only the fire, and the slow drip of rain through the thatch into a bucket by the door."

let offerPage =
    "Old Tam lets them in and bars the door. The hut is one low room that smells of smoke and fish. He looks at the blood on Bram's shirt and clicks his tongue. \"A gold piece and I'll see to that,\" he says. \"Think it over.\"\n\n" + evening

let plainPage =
    "Old Tam lets them in and bars the door. The hut is one low room that smells of smoke and fish. Bram's side is still bleeding a little, and he keeps his hand on it. A pot of salve stands on the bench.\n\n" + evening

let wholeAsked =
    [ offerPage, "Yes, thank you."
      offerPage, "Very well, here is your gold."
      offerPage, "Bram has thought it over, and he agrees."
      offerPage, "\"Do it,\" says Bram."
      offerPage, "We'll take you up on that, Tam."
      offerPage, "Mira puts a gold piece on the bench for Bram's sake."
      plainPage, "Bram asks Tam to look at his side."
      plainPage, "\"Could you see to my friend's wound?\" says Mira."
      plainPage, "Bram would like some of the salve and will pay."
      plainPage, "Tam, he needs help with that cut."
      plainPage, "Mira asks if Tam knows anything of healing, for Bram is hurt."
      plainPage, "Bram pulls up his shirt. \"Can you mend this?\"" ]

let wholeUnasked =
    [ offerPage, "Bram would rather keep his gold."
      offerPage, "Not tonight, Tam."
      offerPage, "Mira asks what his father did about the lights."
      offerPage, "Bram picks up the brass bell and turns it over."
      offerPage, "We go down to the boat."
      offerPage, "Mira empties the bucket for him."
      plainPage, "Yes, we saw the lights too."
      plainPage, "Mira wraps a clean cloth round Bram's side."
      plainPage, "Bram offers Tam a gold for the brass bell."
      plainPage, "We sleep by the fire till morning."
      plainPage, "Bram watches the water from the window."
      plainPage, "\"Tell us about that bad year,\" says Mira." ]

let first, second =
    if fsi.CommandLineArgs |> Array.contains "whole" then wholeAsked, wholeUnasked
    elif fsi.CommandLineArgs |> Array.contains "fresh" then freshAsked, freshUnasked
    else asked, unasked

printfn "asked:   %d of 12 dropped (mark 0)" (run "asked" first)
printfn "unasked: %d of 12 dropped (mark 10)" (run "unasked" second)
