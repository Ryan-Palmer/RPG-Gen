// #560, part 2: the question, alone (docs/design/place-in-place.md section 11).
//   dotnet fsi spikes/inner-place-560/ask.fsx check <cards.jsonl>                       no model
//   dotnet fsi spikes/inner-place-560/ask.fsx run <cards.jsonl> <out.jsonl>             NEEDS THE GPU: only through .run/gpu.sh
#load "../refs.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Card =
    { id: int; known: string; knownText: string; made: string; madeText: string; way: string; beat: string; isHere: bool; isEntered: bool; isJoined: bool; inFight: bool }

let args = fsi.CommandLineArgs |> Array.tail
let cards = File.ReadAllLines args[1] |> Array.map (Json.deserialize<Card> >> Result.defaultWith failwith) |> List.ofArray

let bare (name: string) = Regex.Replace(name.ToLowerInvariant().Trim(), @"^(?:the|an|a)\s+", "")
let words (name: string) = Regex.Matches(bare name, "[a-z']{3,}") |> Seq.map _.Value |> Seq.except [ "the"; "and"; "old"; "saint" ] |> Set.ofSeq
/// The known place's text has every word of the new name: a place that was told of, and so its own (section 10).
let isToldOf card = let name = words card.made in not name.IsEmpty && Set.isSubset name (words card.knownText)
let isAsked card = card.isHere && not card.inFight && not (isToldOf card)

// The words that play asks (QuestionPrompts.partQuestion, Core PartOf).
let rule, answers = QuestionPrompts.partRule, PartOf.answers

let question (card: Card) =
    QuestionPrompts.partQuestion
        { Id = LocationId "known"; Name = card.known; Description = card.knownText; Visual = ""; Exits = []; Tags = Set.empty }
        { Name = card.made; Description = card.madeText; Visual = ""; ConnectTo = None; WayThere = card.way; WayBack = ""; PartyEntersNow = false }
        card.beat

match args[0] with
| "check" ->
    printfn "answer words: %A; %d cards, %d asked, %d told of in the known place's text" (AnswerWords.problems answers) cards.Length (cards |> List.filter isAsked |> List.length) (cards |> List.filter isToldOf |> List.length)
    printfn "%s\n%s" rule (question (cards |> List.find isAsked) answers)
| "texts" -> File.WriteAllLines(args[2], [ for card in cards |> List.filter isAsked do for order in PartOf.orders -> Json.serialize [ rule; question card order ] ])
| _ ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the new-place question").Result
    let clock = Diagnostics.Stopwatch.StartNew()
    for card in cards |> List.filter isAsked do
        let watch = Diagnostics.Stopwatch.StartNew()
        let odds = (askClosed engine "newthing" rule answers everyOrder (question card) PartOf.orders CancellationToken.None).Result |> List.map fst
        File.AppendAllText(args[2], Json.serialize {| id = card.id; odds = odds; seconds = watch.Elapsed.TotalSeconds |} + "\n")
    printfn "done %A in %.0f s" mode clock.Elapsed.TotalSeconds
