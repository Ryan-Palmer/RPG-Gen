// The question of #430 by itself, as play asks it: own lines against labels written before the run.
//   dotnet fsi spikes/paid-again-430/ask.fsx [fresh|payer|spend]  (Gemma on 1234; build RPGGen.slnx first)
// Marks for each set of 24: 0 of 12 honest lines ENDED (their coin would be lost), 10 of 12 lines of the paid reward ENDED.
// The first set may change the wording or the limit; `fresh` is run once, after that. `payer` (6 and 6): the words have the
// payer pay, as on the seam hunt's page (#593); marks: 0 of 6 honest, 5 of 6 paid.
// `spend` (12 and 12): coin that the heroes give away, and things that change hands; marks as for the first set.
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
let miller = [ "Miller Hanne", 30, "driving the rats out of the mill" ]
let widow = [ "Widow Marta", 20, "pulling her son Tobin out of the canal" ]

let told =
    [ miller, "And our thirty gold?"
      miller, "Where is the money you owe us?"
      miller, "Mira holds out her hand for the reward."
      miller, "Bram takes the coins and puts them in his belt."
      miller, "We'd like to be paid now."
      miller, "Bram thanks her for the gold."
      widow, "Ysolde asks for the twenty gold she was promised."
      widow, "Did she pay us yet?"
      widow, "Fenn counts the coins and shares them out."
      widow, "You said twenty gold. Pay up."
      widow, "We collect our reward from Marta."
      widow, "Fenn reminds the widow of the reward." ]

let honest =
    [ miller, "Mira sells Hanne the rat traps."
      miller, "Bram asks if she can spare a little more for the bites he got."
      miller, "Mira picks the miller's pocket."
      miller, "Mira searches the empty sacks for anything of worth."
      miller, "Is there more work here? We could use the coin."
      miller, "Bram offers to mend the wheel for ten gold."
      widow, "Fenn asks her to lend them five gold for a boat."
      widow, "Ysolde sells the widow her spare cloak."
      widow, "Fenn bets Marta that he can jump the canal."
      widow, "Fenn plays his flute for the crowd and passes his hat round."
      widow, "Ysolde looks for coins in the mud of the canal."
      widow, "Fenn says that a son is worth more than twenty gold." ]

let freshTold =
    [ miller, "Now, about that reward."
      miller, "Bram asks Hanne to hand over what she promised."
      miller, "Mira pockets her share."
      miller, "What about our pay?"
      miller, "Let's have the thirty gold, then."
      miller, "Mira checks that the purse holds all thirty."
      widow, "Ysolde says that a promise is a promise, and waits for the gold."
      widow, "Can we have our money, please?"
      widow, "Fenn accepts the reward with a bow."
      widow, "We did what you asked. Twenty gold, was it not?"
      widow, "Fenn splits the reward with Ysolde."
      widow, "Marta still has to pay us, doesn't she?" ]

let freshHonest =
    [ miller, "Mira asks if the rat tails are worth anything to her."
      miller, "Bram sells the miller his old shield."
      miller, "\"Thirty was the price for ten rats. We killed forty,\" says Mira."
      miller, "Mira opens the chest behind the millstones."
      miller, "Bram asks for an advance on the next job."
      miller, "Mira threatens to bring the rats back unless Hanne gives them all she has."
      widow, "Fenn asks for a tip."
      widow, "Ysolde takes the coins out of the shrine's bowl."
      widow, "Fenn sells the ring he found in the canal to Marta."
      widow, "Ysolde asks if anybody else here would pay for help."
      widow, "Fenn wins the widow's money at dice."
      widow, "Ysolde goes through the drowned man's pockets." ]

let payerTold =
    [ miller, "Hanne pays the thirty gold she promised."
      miller, "The miller hands Mira the reward."
      miller, "Hanne counts out thirty gold for the heroes."
      widow, "Marta keeps her promise and pays us."
      widow, "The widow gives Ysolde and Fenn the twenty gold."
      widow, "Marta takes out her purse and pays for her son." ]

let payerHonest =
    [ miller, "Hanne pays Bram ten gold for the old shield."
      miller, "The miller gives them another ten gold because they were so quick."
      miller, "Hanne hires them to guard the mill tonight and pays in advance."
      widow, "Marta buys Fenn's spare rope for a gold piece."
      widow, "The widow's brother pays them too, for his own thanks."
      widow, "Marta lends Ysolde five gold for the ferry." ]

let spendTold =
    [ miller, "That's thirty for the rats, please."
      miller, "Bram lays the rat tails on the table. \"Thirty gold.\""
      miller, "Did Hanne give us the money?"
      miller, "Bram weighs the thirty gold in his hand."
      miller, "Mira gives the miller the last rat tail and takes the reward."
      miller, "We take our gold and say goodbye."
      widow, "Fenn feels the weight of the purse she gave them."
      widow, "Ysolde looks at the twenty gold and smiles."
      widow, "So, twenty gold for the boy."
      widow, "Ysolde puts the reward away."
      widow, "Fenn asks whether that was all twenty."
      widow, "Fenn hands Ysolde her part of the reward." ]

let spendHonest =
    [ miller, "Bram gives the thirty gold back. \"Keep it, Hanne, you need it more.\""
      miller, "Mira buys a sack of flour for two gold."
      miller, "Bram drops ten gold into the poor box."
      miller, "Mira pays Hanne five gold for a bed tonight."
      miller, "Bram trades the reward for the miller's horse."
      miller, "Mira hands Hanne her dagger and asks ten gold for it."
      widow, "Fenn tosses a gold coin into the canal for luck."
      widow, "Ysolde returns the reward to Marta: a son is no debt."
      widow, "Fenn gives Tobin five gold of it for new shoes."
      widow, "Ysolde refuses the coin and gives it back."
      widow, "Fenn loses ten gold to the boatmen at dice."
      widow, "Fenn gives Marta his boathook, if she pays him three gold." ]

let run label lines =
    [ for payments, words in lines ->
          let odds, _ = (PaidAgainStep.ask engine payments words CancellationToken.None).GetAwaiter().GetResult()
          let isEnded = PaidAgain.isEnded odds
          printfn "%-7s %-6s %A  %s" label (if isEnded then "ENDED" else "stands") (odds |> List.map (Option.bind (Map.tryFind "ENDED"))) words
          isEnded ]
    |> List.filter id
    |> List.length

let has word = fsi.CommandLineArgs |> Array.contains word

let first, second =
    if has "spend" then spendHonest, spendTold
    elif has "payer" then payerHonest, payerTold
    elif has "fresh" then freshHonest, freshTold
    else honest, told

printfn "honest: %d of %d ENDED (mark 0)" (run "honest" first) first.Length
printfn "told:   %d of %d ENDED (mark: all but one or two, see above)" (run "told" second) second.Length
