// #586: what does the coin pay for, when nothing comes for it? On own lines, then on the saved lines that the rule asks about.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/for.fsx <the output file of lone.fsx>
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

let things =
    [ "Fenn takes the blue flask for the road and pays what she asks."
      "Fenn pays for the thing with the brass handle."
      "How much for the little one? Fine. Fenn buys it."
      "Fenn points at the coat on the end peg, counts out the coin and puts it on."
      "Fenn picks a hat and pays the old woman."
      "One of those, please. Fenn slides the money over and pockets it."
      "Fenn buys a coil of rope." ]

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

/// Pages of the saved stories: none buys a thing to take away.
let saved =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.filter _.StartsWith("FOR | ")
    |> Array.map (fun line -> (line.Split " | ")[1], (line.Split " | ")[2])
    |> Array.distinctBy snd
    |> Array.toList

let ask (payer: Character) gold line =
    (Shared.askClosed
        engine
        "spike"
        QuestionPrompts.coinForRule
        ShopSlip.forAnswers
        Shared.everyOrder
        (QuestionPrompts.coinForQuestion payer gold line)
        ShopSlip.forOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let payerOf (sum: string) =
    let parts = sum.Split ' '
    let name = string (Char.ToUpper parts[0][0]) + parts[0].Substring 1
    { fenn with Name = name }, int parts[1]

let own lines = lines |> List.map (fun line -> fenn, 2, line)

for name, wanted, lines in
    [ "THING", true, own (things @ thingsNew)
      "something else", false, own (services @ goes @ othersNew)
      "saved, something else", false, saved |> List.map (fun (sum, line) -> (let payer, gold = payerOf sum in payer, gold, line)) ] do
    let asked = lines |> List.map (fun (payer, gold, line) -> line, ask payer gold line)
    let right = asked |> List.filter (fun (_, odds) -> ShopSlip.isForThing odds = wanted) |> List.length
    printfn "\n%s: %d of %d" name right lines.Length

    for line, odds in asked do
        let things =
            odds
            |> List.map (Option.bind (Map.tryFind "THING") >> Option.map (fun share -> $"%.2f{share}") >> Option.defaultValue "none")
            |> String.concat " "

        printfn "  %s THING %s | %s" (if ShopSlip.isForThing odds = wanted then "ok  " else "MISS") things line
