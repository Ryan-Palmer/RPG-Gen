// docs/design/bought-unpaid.md: the lines of blind.json with the answer that has nobody pay, through `Settle.judgeOneSided`. Gemma, after a build:
//   dotnet fsi spikes/bought-unpaid/run.fsx <set.json>      prints ids and sums only
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let opened =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "%A")
    |> Evolve.fold Evolve.empty

let first, second = opened.Characters[opened.Party[0]], opened.Characters[opened.Party[1]]
let briar, oswin, linnet = CharacterId "briar", CharacterId "oswin", CharacterId "linnet"

let world =
    let people =
        [ { first with Id = briar; Name = "Briar"; Purse = 60; Location = opened.PartyLocation }
          { second with Id = oswin; Name = "Oswin"; Purse = 45; Location = opened.PartyLocation }
          { first with
              Id = linnet
              Name = "Linnet"
              Kind = NonPlayer
              Concept = "an apothecary"
              Attitude = Friendly
              Purse = 5
              Location = opened.PartyLocation } ]

    { opened with
        Party = [ briar; oswin ]
        Items = Map.empty
        Characters = people |> List.map (fun one -> one.Id, one) |> Map.ofList
        Shops =
            Map
                [ linnet,
                  { Stock = Map [ "potion of healing", 2; "antitoxin", 1; "healer's kit", 2; "candle", 3 ]
                    Goods = []
                    Till = 80
                    Mood = Plain
                    Haggled = None } ] }

let engine = Shared.create (new HttpClient()) Llm.defaults

let act who : PlannedAction = { Actor = who; Intent = "speaks"; Kind = NoRoll "talk" }

let rows =
    [ for entry in (JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])).RootElement.EnumerateArray() do
          let text (name: string) = entry.GetProperty(name).GetString()
          let number (name: string) = entry.GetProperty(name).GetInt32()
          let input, kind, gold, wanted = text "input", text "kind", number "gold", (number "briar", number "oswin")

          let getter = if snd wanted > 0 then oswin else briar

          let ops =
              [ ChangeGold(linnet, gold)
                CreateItem
                    { Name = text "thing"
                      Description = ""
                      Category = ItemCategory.Gear
                      SrdKey = None
                      Worth = None
                      Destination = Destination(Id.character getter)
                      Quantity = 1 } ]

          let settled, _, calls =
              (Settle.judgeOneSided engine world [] [ act briar; act oswin ] input ops CancellationToken.None).Result

          let paid who =
              settled
              |> List.sumBy (function
                  | ChangeGold(one, gold) when one = who -> -gold
                  | _ -> 0)

          let got = paid briar, paid oswin
          printfn $"""{text "id"} {kind} {gold} wanted {wanted} got {got} {if got = wanted then "ok" else "MISS"} questions {calls.Length}"""
          kind, (got = wanted), got ]

for kind in [ "pay"; "not" ] do
    let of' = rows |> List.filter (fun (one, _, _) -> one = kind)
    printfn $"{kind}: {of' |> List.filter (fun (_, ok, _) -> ok) |> List.length} of {of'.Length} right; charged {of' |> List.filter (fun (_, _, got) -> got <> (0, 0)) |> List.length}"
