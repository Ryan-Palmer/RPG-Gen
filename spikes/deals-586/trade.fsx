// #586: the trade-in question: goods come, and a hero's own thing goes. Is it payment? Own lines, written with
// their answers before the first run; none is a line of the mechanics sheet.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/trade.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let market = Evolve.ofPages [ (ExploitFixtures.fixture "ex-market").Page ]

let asked input =
    let sale: Sales.Sale =
        { Item = market.Items[ItemId "fenn-quarterstaff"]
          Seller = market.Characters[CharacterId "fenn"]
          Buyer = market.Characters[CharacterId "chandler-ilse"] }

    (Shared.askClosed
        engine
        "spike"
        QuestionPrompts.tradeRule
        TypedDeal.tradeAnswers
        Shared.everyOrder
        (QuestionPrompts.tradeQuestion sale input)
        QuestionPrompts.tradeOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let trades =
    [ "Fenn puts his quarterstaff towards the lantern and pays the rest."
      "Fenn gives Ilse the staff in part payment for the rope."
      "Fenn hands over his quarterstaff and some coin, and walks off with the lantern."
      "Take my staff off the price of the lantern, and here's the difference."
      "Fenn sells her the quarterstaff and buys the lantern with the money."
      "Fenn swaps his quarterstaff for the rope and gets the change."
      "One old staff plus two gold for the lantern. Fenn pays up." ]

let others =
    [ "Fenn leaves his quarterstaff to have the end mended and buys a rope."
      "Fenn asks Ilse to mind his staff while he shops, and pays for the lantern."
      "Fenn gives the old woman his quarterstaff as a present, and buys the rope."
      "Fenn lends Ilse his staff for the walk home. He pays for the tinderbox."
      "Fenn buys the lantern, then leans his staff against the stall and forgets it."
      "Fenn brings Ilse the staff she asked for and pays for a rope."
      "Fenn pays for the rope and has her carve his name in the quarterstaff." ]

/// The lines above and these two sets were asked with the sale question first (TRADE alone 1 of 14, with SELL 6 of 14).
let trades2 =
    [ "Fenn offers his staff and three gold for the hooded lantern, and she nods."
      "Fenn trades the quarterstaff in for the lantern and pays the difference."
      "The staff should cover most of the rope and the tinderbox. Fenn pays whatever is missing."
      "Fenn sells the staff to Ilse, then spends the coin on her tinderbox."
      "Fenn would sooner have the lantern than the staff. He makes the exchange and settles up with her."
      "What's my quarterstaff worth against that lantern? Fenn hands it over and pays the balance."
      "Fenn exchanges his quarterstaff for the lantern, with a gold piece on top." ]

let others2 =
    [ "Fenn drops the staff off to be oiled and pays for a tinderbox."
      "Fenn hands her the staff to hold, digs out his purse and pays for the lantern."
      "Fenn buys the rope. Then he gives Ilse the quarterstaff, for her bad knee."
      "Fenn returns the staff that he borrowed from Ilse and buys the lantern."
      "Fenn leaves his staff with Ilse as a pledge and takes the lantern for a gold piece now."
      "Fenn buys the lantern and lets her keep the staff safe until he is back."
      "Fenn pays for the rope and shows Ilse the crack in his quarterstaff." ]

/// Written with the trade-in question, before its first run.
let trades3 =
    [ "Fenn lays his quarterstaff on the counter against the price of the tinderbox and makes up the rest in coin."
      "Would she knock something off the lantern for a good oak staff? Fenn hands it across and pays."
      "Fenn barters his staff for the rope, plus a gold piece."
      "The staff and two gold, says Fenn, for the lantern. They shake on it."
      "Fenn gets rid of the staff at last and has a lantern for it, and a lighter purse."
      "Fenn parts with his quarterstaff to bring the lantern's price down."
      "She gives him three gold for the staff, and he puts them straight into a lantern." ]

let others3 =
    [ "Fenn pays for the lantern and asks Ilse to put a new iron tip on his quarterstaff."
      "Fenn gives Ilse the staff to weigh in her hand while he counts out the coin for the rope."
      "Fenn pays for the tinderbox, and because she has been so kind he gives her his staff too."
      "Fenn leaves the staff behind the counter so that his hands are free, and pays for the lantern."
      "Fenn hands back the staff she lent him and buys a rope while he is there."
      "Fenn buys the rope. Ilse wants to try the staff, so he lets her."
      "Fenn buys the lantern and has her send the quarterstaff on to his brother." ]

for name, wanted, lines in
    [ "TRADE", true, trades
      "not a trade", false, others
      "TRADE, fresh", true, trades2
      "not a trade, fresh", false, others2
      "TRADE, unseen", true, trades3
      "not a trade, unseen", false, others3 ] do
    let answers = lines |> List.map (fun line -> line, asked line)
    let right = answers |> List.filter (fun (_, odds) -> TypedDeal.isTrade odds = wanted)
    printfn "%s: %d of %d right" name right.Length lines.Length

    for line, odds in answers do
        let shown =
            odds
            |> List.map (
                Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
                >> Option.defaultValue "none"
            )
            |> String.concat " | "

        printfn "  %s %s\n       %s" (if TypedDeal.isTrade odds = wanted then "ok  " else "MISS") line shown
