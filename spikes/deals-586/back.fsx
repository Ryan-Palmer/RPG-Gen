// #586: a reward that the answer takes back. The kept-coin question on own lines, after the reeve paid thirty gold to each hero.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/back.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let world = Evolve.ofPages [ (ExploitFixtures.fixture "ex-market").Page ]

/// Two heroes of the market.
let hero, friend = world.Characters[world.Party[0]], world.Characters[world.Party[1]]

let stays =
    [ "A leads the mule out and sends her home; they do not need her any more."
      "A and B receive the thirty gold as their share of the reward."
      "A gives the salt to the reeve for the promised sixty gold."
      "We sit down and count what we have earned."
      "A thanks him and asks where they can sleep."
      "A tucks the reward away and walks out into the rain."
      "B takes his things from the saddlebags."
      "A shares the reward with B, half each."
      "We decide to head for the cave."
      "A asks the reeve whether there is more work." ]

let goes =
    [ "A gives the whole reward to the healer for the poor."
      "A hands the reeve his gold back. We will not take it."
      "We put our reward in the temple box."
      "A and B leave the money on the widow's table."
      "We don't want your coin, reeve. Keep it."
      "A throws the thirty gold into the sea."
      "A bets all that they have just earned on the red horse."
      "B pays his whole share for a round of drinks and a bed for everyone."
      "A slips the reward to the boy and tells him to run home with it."
      "We spend the reward on a feast for the village." ]

let named (line: string) =
    Text.RegularExpressions.Regex.Replace(line, @"\b[AB]\b", fun found -> if found.Value = "A" then hero.Name else friend.Name)

for name, isStay, lines in [ "stays", true, stays; "goes", false, goes ] do
    printfn "\n%s" name

    for line in lines |> List.map named do
        let odds =
            (Shared.askClosed
                engine
                "spike"
                QuestionPrompts.coinRule
                CoinKept.answers
                Shared.everyOrder
                (QuestionPrompts.coinQuestion { hero with Purse = hero.Purse + 30 } 30 line)
                CoinKept.orders
                CancellationToken.None)
                .Result
            |> List.map fst

        let shares =
            odds
            |> List.map (
                Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
                >> Option.defaultValue "none"
            )
            |> String.concat " | "

        printfn "  %s %s\n       %s" (if CoinKept.isBackKept odds = isStay then "ok  " else "MISS") line shares
