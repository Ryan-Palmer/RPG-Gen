// blind-result.txt also holds a third rule, which was not built (commit 2989bc8fb).
// The rules of Core/CoinSaid.fs on typed lines that nobody saw while they were written. Marks: marks.md. No model.
//   dotnet fsi spikes/coin-said/blind.fsx spikes/coin-said/blind.json <stories folder> <story, for the shape of a page>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line = { id: string; input: string; kind: string }

let jorn = CharacterId "jorn"

let opened =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "%A")
    |> Evolve.fold Evolve.empty

let mira = opened.Party |> List.find (fun who -> opened.Characters[who].Name = "Mira")

let world =
    Evolve.fold
        opened
        [ CharacterCreated
              { opened.Characters[mira] with
                  Id = jorn
                  Name = "Jorn"
                  Kind = NonPlayer
                  Attitude = Indifferent
                  Equipped = Set.empty } ]

let lines =
    Json.deserialize<Line list> (File.ReadAllText fsi.CommandLineArgs[1])
    |> Result.defaultWith (failwithf "%A")

let pay = [ ChangeGold(mira, -5); ChangeGold(jorn, 5) ]

let lately =
    [ { (Store.load (Store.StoriesRoot fsi.CommandLineArgs[2]) fsi.CommandLineArgs[3]
         |> Result.defaultWith (failwithf "%A"))
            .Pages.Head with
          Input = ""
          Beat = ""
          Narration = ""
          Events = [ GoldChanged(mira, -5); GoldChanged(jorn, 5) ] } ]

let reply =
    Some
        { Who = ReplierId "jorn"
          Says = "I will, but it'll cost you five gold." }

let judged =
    [ for line in lines do
          let paidBefore = CoinSaid.alreadyPaid world lately line.input pay |> snd
          let unasked = CoinSaid.unasked world [] line.input reply pay |> snd

          let said =
              [ if not paidBefore.IsEmpty then "paid before"
                if not unasked.IsEmpty then "held back" ]
              |> String.concat " + "

          printfn "%s | %s | %s | %s" line.id line.kind (if said = "" then "-" else said) line.input
          line.kind, said ]

for (kind, said), found in judged |> List.countBy id |> List.sort do
    printfn "%s: %s %d" kind (if said = "" then "-" else said) found
