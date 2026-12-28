// #551: "where does this event happen?" for the events that the rule by words leaves. Needs Gemma. Writes <out>.tsv and prints the marks.
// dotnet fsi spikes/act-places-551/ask.fsx <here|blind> <1|2, the wording> <out.tsv>
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine
open RPGGen.Engine.Shared
type Card = { Story: string; Here: string; There: string; Cast: string list; Places: string list; What: string }
let args = fsi.CommandLineArgs |> Array.skip 1
let none = "NONE"
let digits = [ for number in 1..9 -> string number ]
let rule =
    match args[1] with
    | "1" -> "You read the plan of a story and say where one of its events happens. You answer with one word."
    | _ -> "You read the plan of a story and say where one of its events happens. You answer with one digit, or NONE."
let question (card: Card) (places: string list) =
    String.concat "\n"
        [ yield $"THE STORY: {card.Story}"
          yield $"WHERE THE PARTY STANDS NOW: {card.Here}. {card.There}"
          yield "THE CAST:"
          for line in card.Cast do yield $"- {line}"
          yield ""
          yield $"THE EVENT: {card.What}"
          yield ""
          yield "Where does this event happen?"
          for digit, place in List.zip (List.truncate places.Length digits) places do yield $"{digit}: {place}"
          match args[1] with
          | "1" -> yield $"{none}: at none of these places"
          | _ ->
              yield $"{none}: the event names or plainly needs another kind of place, which is not listed"
              yield $"If the event does not say where, and it could happen where the party stands, answer the number of {card.Here}."
          yield "" ]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let cards = File.ReadAllLines $".run/551/{args[0]}.jsonl" |> Array.toList |> List.map JsonSerializer.Deserialize<Card>
let labels = File.ReadAllLines $"spikes/act-places-551/{args[0]}.tsv" |> Array.toList |> List.skip 1 |> List.map _.Split('\t')
let answer (card: Card) =
    let places = List.truncate digits.Length card.Places
    let odds =
        [ for order in [ places; List.rev places ] do
              let words = List.truncate order.Length digits
              let found, _ = (askOdds engine "wherecheck" rule (question card order) (words @ [ none ]) CancellationToken.None).Result
              let found = found |> Option.defaultValue Map.empty
              Map.ofList [ for word, place in List.zip words order do place, (found.TryFind word |> Option.defaultValue 0.0)
                           none, (found.TryFind none |> Option.defaultValue 0.0) ] ]
    [ for place in places @ [ none ] -> place, List.averageBy (Map.find place) odds ] |> List.maxBy snd
let rows =
    [ for card, label in List.zip cards labels do
          if label[5].Trim() <> card.What.Trim() then failwith $"card {label[0]} is not the labelled one"
          let place, odds = answer card
          let agreed = if label[2] = label[3] then label[2] else "split"
          let right =
              match agreed with
              | "HERE" -> place = card.Here
              | "THERE" -> place = label[4]
              | "NOT" -> place = none
              | _ -> false
          {| Card = label[0]; Agreed = agreed; Place = place; Odds = odds; Here = (place = card.Here); Right = right; What = card.What |} ]
File.WriteAllLines(args[2], [ "card\tagreed\tplace\todds\tright\tevent"; for row in rows do $"{row.Card}\t{row.Agreed}\t{row.Place}\t{row.Odds:F2}\t{row.Right}\t{row.What}" ])
let of' kind = rows |> List.filter (fun row -> row.Agreed = kind)
let right kind = of' kind |> List.filter _.Right |> List.length
let judged = rows |> List.filter (fun row -> row.Agreed <> "split" && row.Agreed <> "OPEN")
printfn "Q1: %d of %d right (always here: %d); HERE %d of %d, THERE %d of %d, NOT %d of %d" (judged |> List.filter _.Right |> List.length) judged.Length (of' "HERE").Length (right "HERE") (of' "HERE").Length (right "THERE") (of' "THERE").Length (right "NOT") (of' "NOT").Length
let opened = of' "OPEN"
printfn "Q2: OPEN given a place %d of %d; here %d" (opened |> List.filter (fun row -> row.Place <> none) |> List.length) opened.Length (opened |> List.filter _.Here |> List.length)
for row in judged do if not row.Right then printfn "  wrong %s %s -> %s %.2f | %s" row.Card row.Agreed row.Place row.Odds row.What
