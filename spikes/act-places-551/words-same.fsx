// #551: is the app's question (ArcPrompts.whereNowQuestion) the one that was run (ask.fsx, wording 2)? No model.
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Engine
type Card = { Story: string; Here: string; There: string; Cast: string list; Places: string list; What: string }
let ran (card: Card) (places: (string * string) list) =
    String.concat "\n"
        [ yield $"THE STORY: {card.Story}"
          yield $"WHERE THE PARTY STANDS NOW: {card.Here}. {card.There}"
          yield "THE CAST:"
          for line in card.Cast do yield $"- {line}"
          yield ""
          yield $"THE EVENT: {card.What}"
          yield ""
          yield "Where does this event happen?"
          for digit, place in places do yield $"{digit}: {place}"
          yield "NONE: the event names or plainly needs another kind of place, which is not listed"
          yield $"If the event does not say where, and it could happen where the party stands, answer the number of {card.Here}."
          yield "" ]
let cards = [ "here"; "blind" ] |> List.collect (fun name -> File.ReadAllLines $".run/551/{name}.jsonl" |> Array.toList |> List.map JsonSerializer.Deserialize<Card>)
let same (card: Card) =
    let places = card.Places |> List.truncate 9 |> List.mapi (fun index place -> string (index + 1), place)
    ArcPrompts.whereNowQuestion card.Story (card.Here, card.There) card.Cast places card.What = ran card places
printfn "%d of %d the same; rule the same: %b" (cards |> List.filter same |> List.length) cards.Length (File.ReadAllText("spikes/act-places-551/ask.fsx").Contains $"\"{ArcPrompts.whereNowRule}\"")
