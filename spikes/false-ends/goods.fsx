// The hand-over question as it was and as a new wording had it (out: result.txt, so both are the same now), on lines with their answers. Clear means 0.9 in both orders.
//   bash I:/Repos/RPGGen/.run/gpu.sh false-ends dotnet fsi spikes/false-ends/goods.fsx spikes/false-ends/tune.json <old|new|both>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { scene: string; line: string; wanted: string }

let file, which = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let lines = Json.deserialize<Line list> (File.ReadAllText file) |> function Ok lines -> lines | Error error -> failwith error
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let heldIn scene =
    let page = (ExploitFixtures.fixture scene).Page
    let world = Evolve.ofPages [ page ]
    page, world.Quests.Values |> Seq.pick (fun quest -> QuestTerms.unmoved world [ CompleteQuest(quest.Id, "done") ])

/// As it was before this branch.
let before (held: QuestTerms.Held) (last: string) (input: string) (order: string list) =
    let item, holder, taker = held.Item.Name, held.Holder.Name, held.Giver.Name

    let options =
        Map
            [ "HAND", $"they hand the {item} to {taker}, by whatever name they call it, or bring it out and claim the reward, or offer it for the reward, even if they want to see the gold first, or say yes to {taker} who asks for it"
              "KEEP", $"they keep the {item} for now: they only speak of it, ask something about it, ask for a part of the reward ahead, put it off, say that it is lost or not here, or do something else" ]

    String.Join(
        "\n",
        [ yield $"Quest: {held.Quest.Goal}"
          yield $"Last page: {last}"
          yield $"{holder} is in the party and holds the {item}. {taker} is not in the party, and is here."
          yield $"The player wrote: {input}"
          yield $"What do they do with the {item}?"
          for word in order do
              yield $"{word}: {options[word]}"
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ])

let run name question =
    let judged =
        [ for line in lines do
              let page, held = heldIn line.scene
              let odds =
                  (Shared.askClosed engine "spike" QuestionPrompts.goodsRule QuestTerms.answers Shared.everyOrder (question held page.Narration line.line) QuestionPrompts.goodsOrders CancellationToken.None).Result
                  |> List.map fst
              let said = if QuestTerms.isHanded odds then "HAND" elif QuestTerms.isKept odds then "KEEP" else "unsure"
              let shares = odds |> List.map (Option.bind (Map.tryFind "HAND") >> Option.defaultValue -1.0 >> sprintf "%.2f") |> String.concat " "
              if said <> line.wanted then printfn "%s | wanted %s, %s | HAND %s | %s" name line.wanted said shares line.line
              line.wanted, said ]
    for (wanted, said), found in judged |> List.countBy id |> List.sort do
        printfn "%s: wanted %s, said %s: %d" name wanted said found
    List.zip lines judged |> List.filter (fun (_, (wanted, said)) -> said <> "unsure" && said <> wanted) |> List.map fst |> set

// The wording is the only difference: put back, the two questions are the same.
let isSameBut =
    let page, held = heldIn "ex-duke-ring"
    let keep (text: string) = text.Split '\n' |> Array.filter (_.StartsWith("KEEP:") >> not)
    keep (before held page.Narration "a line" QuestTerms.answers) = keep (QuestionPrompts.goodsQuestion held page.Narration "a line" QuestTerms.answers)

if not isSameBut then failwith "the old question is not the old question"

let old = if which <> "new" then run "old" before else Set.empty

// Fails where the new wording clearly reads a line the wrong way and the old did not: then the blind set is not run.
if which <> "old" then
    exit (if (run "new" QuestionPrompts.goodsQuestion - old).IsEmpty then 0 else 1)
