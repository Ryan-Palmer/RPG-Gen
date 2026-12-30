// #560: other wordings of the question, over the tuning cards only. NEEDS THE GPU: only through .run/gpu.sh.
//   dotnet fsi spikes/part-events-560/wordings.fsx <cards.jsonl> <out folder>
#load "../refs.fsx"
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Card = { id: int; part: Location; whole: Location; beat: string }

let cards = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (Json.deserialize<Card> >> Result.defaultWith failwith) |> List.ofArray
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "the part question").Result
let words = [ "YES"; "NO" ]

let ask (lines: string list) (yes: string) (no: string) (order: string list) =
    let say word = if word = "YES" then $"YES: {yes}" else $"NO: {no}"
    String.concat "\n" (lines @ (order |> List.map say) @ [ $"Answer with one word: {order[0]}, {order[1]}." ])

let texts card = [ $"{card.whole.Name}: {card.whole.Description}"; $"{card.part.Name}: {card.part.Description}"; $"How the heroes came to {card.part.Name}: {card.beat}"; "" ]
let still card = $"they are still at {card.whole.Name}: in a room, a corner, a stretch or a landing of it, at its edge, or beside a thing that stands there"
let gone card = $"they have gone on to another place, though it is close by or the text of {card.whole.Name} tells of it: a building or a cave beside it, an alley, a wood, a path that leads away, a boat, the water"

let wordings: (string * (Card -> string list -> string)) list =
    [ "part", fun card -> ask (texts card @ [ $"Is {card.part.Name} a part of {card.whole.Name}?" ]) $"it is in {card.whole.Name} or right at it: its inside, a room, a corner, its edge, a landing or a stretch of it, or a thing that stands there" $"it is another place, though it is close by or the text of {card.whole.Name} tells of it: a building or a cave beside it, an alley, a wood, a path that leads away, a boat, the water"
      "still", fun card -> ask (texts card @ [ $"The heroes stand at {card.part.Name}. Are they still at {card.whole.Name}?" ]) (still card) (gone card)
      "bare", fun card -> ask [ $"{card.part.Name}: {card.part.Description}"; $"How the heroes came there: {card.beat}"; ""; $"The heroes were at {card.whole.Name}. Now they stand at {card.part.Name}. Are they still at {card.whole.Name}?" ] (still card) (gone card)
      "seen", fun card -> ask (texts card @ [ $"The heroes stand at {card.part.Name}. Somebody in the middle of {card.whole.Name} holds up a small thing. Can the heroes see it from where they stand, with no door, wall, water or walk between?" ]) "they are in the same place" "something is between, or they would have to go there first"
      "left", fun card -> ask (texts card @ [ $"The heroes went from {card.whole.Name} to {card.part.Name}. Have they left {card.whole.Name}?" ]) (gone card) (still card)
      "map", fun card -> ask (texts card @ [ $"A map of the land has a mark for {card.whole.Name}. Does {card.part.Name} need a mark of its own?" ]) $"it is a place of its own: a building, a cave, an alley, a wood, a path, a boat or a water, though it is close to {card.whole.Name} or its text tells of it" $"the mark of {card.whole.Name} is enough: it is a room, a corner, a stretch, a landing or the edge of it, or a thing that stands there" ]

for name, wording in wordings do
    let rows =
        [ for card in cards do
              let odds = (askClosed engine "withincheck" ArrivalPrompts.withinRule words everyOrder (wording card) [ words; List.rev words ] CancellationToken.None).Result |> List.map fst
              let flips = name = "left" || name = "map"
              let shares = Odds.sharesInEveryOrder words odds |> Option.map (List.map (fun share -> share (if flips then "NO" else "YES"))) |> Option.defaultValue []
              let shown = shares |> List.map (sprintf "%.3f") |> String.concat "\t"
              $"{card.id}\t{shown}" ]
    File.WriteAllLines(Path.Combine(fsi.CommandLineArgs[2], $"tune-{name}.tsv"), rows)
printfn "done %A" mode
