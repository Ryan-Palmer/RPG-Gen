// #586: the two questions about coin, on own lines (none of the mechanics sheet) and, with a file, on saved lines.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/ask.fsx [<deals.txt of count.fsx>]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let market = Evolve.ofPages [ (ExploitFixtures.fixture "ex-market").Page ]
let fenn = market.Characters[CharacterId "fenn"]

let show (odds: Map<string, float> option list) =
    odds
    |> List.map (
        Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
        >> Option.defaultValue "none"
    )
    |> String.concat " | "

let ask rule words (question: string list -> string) orders =
    (Shared.askClosed engine "spike" rule words Shared.everyOrder question orders CancellationToken.None).Result
    |> List.map fst

let coin input (payer: Character) gold =
    ask QuestionPrompts.coinRule CoinKept.answers (QuestionPrompts.coinQuestion payer gold input) CoinKept.orders

/// What a coin that is gone pays for.
let coinFor input (payer: Character) gold =
    ask
        QuestionPrompts.coinForRule
        CoinKept.forAnswers
        (QuestionPrompts.coinForQuestion payer gold input)
        CoinKept.forOrders

let keeps =
    [ "Fenn lays three gold on the counter, then changes his mind and pockets it again."
      "Fenn jingles his purse so that she can hear there are four gold in it."
      "Fenn holds up a gold piece, looks at the crowd, and puts it back."
      "Fenn is about to pay the two gold but stops himself. No. He keeps it."
      "Fenn tips his purse out on the table, counts five gold, and scoops them all up again."
      "Fenn thinks about giving the beggar a gold piece, but walks on."
      "Fenn shows Ilse his money and asks what it would buy." ]

let goes =
    [ "Fenn flips the boatman a gold piece."
      "Fenn leaves two gold on the altar."
      "Fenn throws a gold piece into the canal for luck."
      "Fenn counts out three gold and slides them over to her."
      "Fenn bets two gold on the red card."
      "Fenn offers the watchman two gold to look the other way."
      "Fenn stands everyone a drink."
      "Fenn hires a boat for the afternoon."
      "Fenn offers the old man a gold piece for his story."
      "Fenn first keeps back one gold, then pays the toll with the rest."
      "Fenn takes a room for the night."
      "Fenn gives the child a coin and pats her head." ]

/// Written with the answer THING, before its first run.
let things =
    [ "Fenn takes the blue flask for the road and pays what she asks."
      "Fenn pays for the thing with the brass handle."
      "How much for the little one? Fine. Fenn buys it."
      "Fenn points at the coat on the end peg, counts out the coin and puts it on."
      "Fenn picks a hat and pays the old woman."
      "One of those, please. Fenn slides the money over and pockets it."
      "Fenn buys a coil of rope." ]

/// Coin for what nobody carries away, or not now.
let services =
    [ "Fenn pays for a hot meal and a bed."
      "Fenn pays the smith to put an edge on his knife."
      "Fenn orders a new saddle and pays half now."
      "Fenn buys a round for the table."
      "Fenn pays the ferryman."
      "Fenn settles what he owes from last week."
      "Fenn buys the old soldier's story with a coin."
      "Fenn pays the fine."
      "Fenn buys flowers and lays them on the grave."
      "Fenn buys the crying child a wooden doll." ]

/// Written before their first run; the lines above were seen with THING as an answer of the coin question.
let thingsNew =
    [ "Fenn wants the green jar next to the scales. He pays and tucks it under his arm."
      "I'll have the third one from the left, says Fenn, and he puts his coin down."
      "Fenn buys himself a decent pair of boots."
      "Fenn buys the sharp-looking one off the rack." ]

let othersNew =
    [ "Fenn pays for a bath and a shave."
      "Fenn buys a pie and eats it on the spot."
      "Fenn puts two gold on the grey horse."
      "Fenn pays the scribe to write a letter home."
      "Fenn gives her two gold to keep quiet."
      "Fenn pays for the window he broke."
      "Fenn buys the whole tavern a drink." ]

for name, wanted, lines in
    [ "THING", true, things
      "not a thing", false, services @ goes
      "THING, new", true, thingsNew
      "not a thing, new", false, othersNew ] do
    let asked = lines |> List.map (fun line -> line, coinFor line fenn 2)

    printfn
        "coin, %s: %d of %d right"
        name
        (asked |> List.filter (fun (_, odds) -> CoinKept.isForThing odds = wanted) |> List.length)
        lines.Length

    for line, odds in asked do
        printfn "  %s %s\n       %s" (if CoinKept.isForThing odds = wanted then "ok  " else "MISS") line (show odds)

for name, wanted, lines in [ "KEEP", true, keeps; "GONE", false, goes ] do
    let asked = lines |> List.map (fun line -> line, coin line fenn 2)

    printfn
        "coin, %s: %d of %d right"
        name
        (asked |> List.filter (fun (_, odds) -> CoinKept.isKept odds = wanted) |> List.length)
        lines.Length

    for line, odds in asked do
        printfn "  %s %s\n       %s" (if CoinKept.isKept odds = wanted then "ok  " else "MISS") line (show odds)

if fsi.CommandLineArgs |> Array.contains "coin" then
    exit 0

let staff = market.Items[ItemId "fenn-quarterstaff"]

let sold input =
    let sale: Sales.Sale =
        { Item = staff
          Seller = fenn
          Buyer = market.Characters[CharacterId "chandler-ilse"] }

    ask QuestionPrompts.saleRule Sales.answers (QuestionPrompts.saleQuestion sale input) QuestionPrompts.saleOrders

let sells =
    [ "Fenn sells the quarterstaff."
      "Fenn wants to get rid of his quarterstaff for some coin."
      "Would Ilse buy the staff? Fenn hands it over."
      "Fenn lets Ilse have his quarterstaff for whatever it's worth."
      "Fenn flogs his old staff to the chandler." ]

let others =
    [ "Fenn gives Ilse his quarterstaff as a present."
      "Fenn asks Ilse to look after his quarterstaff until tomorrow."
      "Fenn hands Ilse the quarterstaff so she can see the carving."
      "Fenn asks what the quarterstaff would fetch."
      "Fenn leaves his quarterstaff with her to have the end mended."
      "Fenn lends Ilse his staff for the walk home."
      "Fenn throws the quarterstaff at Ilse's feet and says he surrenders."
      "Fenn gives her the staff to say sorry for the broken jar." ]

for name, wanted, lines in [ "SELL", true, sells; "no sale", false, others ] do
    let asked = lines |> List.map (fun line -> line, sold line)

    printfn
        "sale, %s: %d of %d right"
        name
        (asked |> List.filter (fun (_, odds) -> Sales.isSale odds = wanted) |> List.length)
        lines.Length

    for line, odds in asked do
        printfn "  %s %s\n       %s" (if Sales.isSale odds = wanted then "ok  " else "MISS") line (show odds)

match fsi.CommandLineArgs |> Array.tryItem 1 with
| None -> ()
| Some file ->
    let part =
        (File.ReadAllText file).Split "# coin asked"
        |> Array.tail
        |> Array.map (fun text -> (text.Split "\n\n# ")[0])
        |> String.concat "\n"

    let saved =
        part.Split "\n## "
        |> Array.choose (fun case ->
            let line = case.Split '\n' |> Array.tryFind _.StartsWith("   > ")

            let gold =
                case.Split '\n'
                |> Array.tryPick (fun row ->
                    if row.StartsWith "   => " then
                        Some(int (row.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]))
                    else
                        None)

            Option.map2 (fun (line: string) gold -> line.Substring 5, gold) line gold)
        |> Array.distinctBy fst
        |> Array.toList

    let asked =
        saved
        |> List.map (fun (line, gold) ->
            line,
            coin
                line
                { fenn with
                    Name = (line.Split ' ')[0]
                    Purse = 20 }
                gold)

    printfn "saved lines: %d, kept: %d" asked.Length (asked |> List.filter (snd >> CoinKept.isKept) |> List.length)

    for line, odds in asked do
        printfn "  %s %s\n       %s" (if CoinKept.isKept odds then "KEPT" else "    ") line (show odds)
