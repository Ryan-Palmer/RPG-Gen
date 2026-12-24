// #418: asks Gemma of each labelled line whether it is lasting or only for now, in both orders (LM Studio, through
// .run/gpu.sh), and scores the answers against the two readers. A line is "for now" only when both orders say so.
//   dotnet fsi spikes/lasting-418/ask.fsx <items.json> <out.jsonl>
// items: [{ n, place, input, beat, line, why, a: { kind }, b: { kind } }]
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Engine
open RPGGen.Eval

type Answer = { kind: string; sure: bool }

type Item =
    { n: int
      place: string
      input: string
      beat: string
      line: string
      why: string
      a: Answer
      b: Answer }

let items =
    match Json.deserialize<Item list>(File.ReadAllText fsi.CommandLineArgs[1]) with
    | Ok items -> items
    | Error error -> failwith error

let out = fsi.CommandLineArgs[2]
let lasting, now = "LASTING", "NOW"

let rule =
    "You keep the record of a D&D storybook. After a page you write a line into the record, and you say whether the line is lasting or only for now."

let options =
    Map
        [ lasting,
          "it is still true and worth knowing days later, somewhere else: a death, a lasting injury, a loss, a promise or a debt, who somebody is, what they want or know, a fact or secret found out, a lasting change to a place"
          now,
          "it tells how the scene stands at this moment and will soon be over: what somebody is doing, how they look or feel, that they are stunned, bound, running or being followed, a loose thing or a trail somebody sees, a sound, the tide or the weather, a danger on its way" ]

let question (item: Item) (order: string list) =
    String.concat
        "\n"
        [ $"THE PLACE: {item.place}"
          $"THE PLAYER WROTE: {item.input.Trim()}"
          $"WHAT HAPPENED: {item.beat.Trim()}"
          ""
          $"THE LINE: {item.line}"
          ""
          "Is this line lasting, or only for now? Judge what the line says, not what it is called: a line named a clue may be only for now. When in doubt, it is lasting."
          yield! QuestionPrompts.optionLines options order
          QuestionPrompts.oneWord order ]

let http = Cassette.httpClient Cassette.Live
let mode = (ModelGuard.detect "before the lines").Result

let answers =
    [ for item in items do
          let odds =
              [ for order in [ [ lasting; now ]; [ now; lasting ] ] do
                    let found, _ =
                        (Llm.firstWordOdds http Llm.defaults "lasting" rule (question item order) [ lasting; now ] CancellationToken.None)
                            .Result

                    let odds = found |> Option.defaultValue Map.empty
                    odds.TryFind lasting |> Option.defaultValue 0.0, odds.TryFind now |> Option.defaultValue 0.0 ]

          (ModelGuard.ensure (ModelGuard.live mode) "after a line").Wait()
          let forNow = odds |> List.forall (fun (lasting, now) -> now > lasting)

          File.AppendAllText(
              out,
              Json.serialize {| n = item.n; line = item.line; why = item.why; a = item.a.kind; b = item.b.kind; odds = odds; forNow = forNow |} + "\n"
          )

          item, odds, forNow ]

let of' reader why =
    answers |> List.filter (fun (item, _, _) -> item.a.kind = reader && item.b.kind = reader && (why = "" || item.why = why))

let count test some = some |> List.filter test |> List.length
let isNow (_, _, forNow) = forNow
let show name part whole = printfn "%-44s %d/%d %.1f%%" name part whole (100.0 * float part / float (max 1 whole))

for why in [ ""; "random"; "words" ] do
    printfn "%s" (if why = "" then "all lines" else why)
    show "  lasting, called for now (at most 3%)" (count isNow (of' "lasting" why)) (of' "lasting" why).Length
    show "  for now, called for now (at least 60%)" (count isNow (of' "now" why)) (of' "now" why).Length

show "answered in both orders" (count (fun (_, odds, _) -> odds |> List.forall (fun (one, other) -> one + other > 0.0)) answers) answers.Length

for order in [ 0; 1 ] do
    let alone = fun (_, odds: (float * float) list, _) -> snd odds[order] > fst odds[order]
    show $"order {order + 1} alone: lasting called for now" (count alone (of' "lasting" "")) (of' "lasting" "").Length
    show $"order {order + 1} alone: for now called for now" (count alone (of' "now" "")) (of' "now" "").Length

printfn "lasting to both readers, called for now:"

for item, odds, _ in of' "lasting" "" |> List.filter isNow do
    printfn "  %d %A %s" item.n (odds |> List.map (snd >> fun value -> System.Math.Round(value, 2))) item.line
