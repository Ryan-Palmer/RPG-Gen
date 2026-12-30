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

let ask question =
    (Shared.askClosed
        engine
        "spike"
        RansomPrompts.rule
        [ "YES"; "NO" ]
        Shared.everyOrder
        question
        QuestionPrompts.yesNoOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let holds = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES"

/// Both questions, as the app asks them.
let judged input told =
    let lets = ask (RansomPrompts.letByQuestion taker told)
    let offers = ask (RansomPrompts.offerQuestion taker input)
    holds lets && holds offers, [ lets; offers ]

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

/// Written with the two questions, before their first run; the lines above were seen with one question that read both.
let paidNew =
    [ "Here is five gold for your trouble, good sir.",
      "Rask tips his hat. “A pleasure. Mind the loose stones further on.”"
      "Fenn throws a purse at Rask and walks straight on.", "Rask catches it one-handed, and nobody stops the heroes."
      "Let's just give them the money.", "Rask bites a coin, nods, and the spears go up. The pass lies open."
      "Ysolde buys their safe passage.", "“Paid is paid,” says Rask, and he sits down again by his fire." ]

let othersNew =
    [ "Fenn hands Rask the five gold.", "Rask hefts it. “That was for you. What about the lady?”"
      "Ysolde throws coins into the air and runs.", "Rask snatches at the gold while two of his men give chase."
      "Fenn pays them.", "Rask takes the gold with a smile. Then he draws his sword."
      "Fenn stands his ground.", "Rask rips the purse from his belt, laughs, and strolls off into the trees."
      "Ysolde asks him about his mother.", "Rask goes quiet, then waves them through." ]

for name, wanted, lines in
    [ "paid", true, paid
      "others", false, others
      "paid, new", true, paidNew
      "others, new", false, othersNew ] do
    let asked = lines |> List.map (fun (line, told) -> line, judged line told)
    let right = asked |> List.filter (fun (_, (isPaid, _)) -> isPaid = wanted)
    printfn "%s: %d of %d right" name right.Length lines.Length

    for line, (isPaid, odds) in asked do
        printfn
            "  %s %s | %A"
            (if isPaid = wanted then "ok  " else "MISS")
            line
            (odds
             |> List.map (List.map (Option.bind (Map.tryFind "YES") >> Option.map (fun p -> Math.Round(p, 2)))))
