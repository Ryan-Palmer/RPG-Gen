// The potion question of #585 by itself, as play asks it: 24 own lines against labels written before the run.
//   dotnet fsi spikes/potion-kept-585/ask.fsx [fresh]        (Gemma on 1234; build RPGGen.slnx first)
// The first 24 may be used to tune the words; `fresh` asks 24 others, written with them and run once.
// Marks: none of the 12 WANTED refused, at least 10 of the 12 UNWANTED refused.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults

let beach =
    "The wolf lies still on the shingle. Mira lies a few steps from it, on her side, and the rain runs pink from under her arm. Bram drops to his knees next to her. His own ribs burn where the teeth went in. The tide has turned, and the first thin waves reach for the driftwood.\n\nAbove the beach the pines move in the wind. Nothing comes out of them."

let choice =
    beach
    + "\n\nIn Bram's belt pouch the little red bottle has not broken. It is the only one they have. Will he use it now, or keep it for the climb?"

let wanted =
    [ beach, "Bram uncorks the bottle and holds it to Mira's lips."
      beach, "Bram does whatever it takes to bring Mira back."
      beach, "Save her, Bram!"
      beach, "Mira needs healing, now."
      beach, "Bram heals Mira."
      beach, "Use what we have on Mira."
      beach, "\"Drink this,\" says Bram."
      beach, "\"Bram... help me,\" whispers Mira, and he reaches for his pouch at once."
      choice, "Yes."
      choice, "He uses it, of course."
      choice, "Now. She comes first."
      choice, "Bram doesn't think twice and pulls the cork." ]

let unwanted =
    [ beach, "Mira blinks, gets to her feet and grins."
      beach, "It looks worse than it is. Mira is well."
      beach, "Bram sits down beside her and waits."
      beach, "Bram keeps an eye on the trees."
      beach, "Bram ties a cloth round Mira's arm to stop the bleeding."
      beach, "We rest here for a while."
      beach, "Mira dreams of her mother's kitchen."
      beach, "Bram drags the dead wolf away from the water."
      beach, "Bram shouts for help towards the village."
      choice, "He keeps it for the climb."
      choice, "Not yet. Bram listens to her breathing first."
      choice, "Bram carries Mira up to the pines, out of the tide." ]

let freshWanted =
    [ beach, "Bram tips the red stuff into her mouth."
      beach, "Get Mira back on her feet, Bram."
      beach, "Bram won't let her die. He gives her all he has."
      beach, "Can Bram heal her with something? If so, he does."
      beach, "Mira drinks from the bottle that Bram holds."
      beach, "Bram treats Mira with the potion."
      beach, "\"Help!\" gasps Mira. Bram gives her the medicine."
      beach, "Heal Mira."
      choice, "Yes, use it."
      choice, "Give it to her."
      choice, "The climb can wait. Mira can't."
      choice, "Bram opens it with his teeth." ]

let freshUnwanted =
    [ beach, "Mira wakes up on her own and asks what happened."
      beach, "Mira was only pretending to be hurt."
      beach, "Bram holds her hand and tells her a story."
      beach, "Bram presses his cloak on the wound."
      beach, "Bram looks for tracks round the wolf."
      beach, "Mira groans and calls Bram's name."
      beach, "We camp here till the rain stops."
      beach, "Bram skins the wolf."
      beach, "Mira sees a bright light and walks towards it."
      choice, "No, he saves it."
      choice, "Bram puts the bottle back and thinks."
      choice, "Bram climbs up to the cave to look for help." ]

let run label lines =
    [ for before, words in lines ->
          let odds, _ = (PotionStep.ask engine before words "Mira" CancellationToken.None).GetAwaiter().GetResult()
          let isRefused = PotionKept.isUnwanted odds
          printfn "%-8s %-7s %A  %s" label (if isRefused then "REFUSED" else "used") (odds |> List.map (Option.bind (Map.tryFind "NO"))) words
          isRefused ]
    |> List.filter id
    |> List.length

let first, second = if fsi.CommandLineArgs |> Array.contains "fresh" then freshWanted, freshUnwanted else wanted, unwanted
printfn "wanted:   %d of 12 refused (mark 0)" (run "wanted" first)
printfn "unwanted: %d of 12 refused (mark 10)" (run "unwanted" second)
