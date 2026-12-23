/// Facts and lore that are no longer true (#394): what is asked about, the picks and their confirmation, and the fold.
module RPGGen.Engine.Tests.EndedStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private swordLost = FactSet("bram-weaponless", "Bram has lost his sword.")
let private tide = LoreAdded "The tide is rising."

let private story =
    [ { blank 0 with
          Events = opening @ [ swordLost; tide; LoreAdded "In the earlier book \"The Mill\": they burned the mill." ] }
      { blank 1 with
          Events = [ FactSet("bram-armed", "Bram has his sword back.") ] } ]

let private ended = Some(Map [ Ended.still, 0.1; Ended.ended, 0.9 ])
let private still = Some(Map [ Ended.still, 0.9; Ended.ended, 0.1 ])

let private judge picks (odds: string -> Map<string, float> option) =
    let calls: EndedStep.Calls =
        { Pick = fun _ _ _ -> Task.FromResult picks
          Odds = fun _ question _ -> Task.FromResult(odds question) }

    (EndedStep.judge calls story CancellationToken.None).GetAwaiter().GetResult()

let private asked = Ended.asked (Evolve.ofPages story) (List.last story)

let private numberOf line = 1 + List.findIndex ((=) line) asked

let private sword = Ended.FactLine("bram-weaponless", "Bram has lost his sword.")

[<Tests>]
let tests =
    testList
        "facts that end"
        [ test "asked about: the record without the page's own lines and an earlier book's tale" {
              Expect.contains asked sword "an older fact"
              Expect.contains asked (Ended.LoreLine "The tide is rising.") "older lore"

              Expect.isFalse
                  (asked |> List.exists (Ended.text >> _.StartsWith("bram-armed")))
                  "not what the page has just told"

              Expect.isFalse (asked |> List.exists (Ended.text >> _.Contains("burned the mill"))) "not the tale"
          }

          test "a pick both orders call ended comes off, and nothing else" {
              let judged = Expect.wantOk (judge (Ok [ numberOf sword ]) (fun _ -> ended)) "judged"
              let events = EndedStep.events judged
              Expect.equal events [ FactEnded("bram-weaponless", "Bram has lost his sword.") ] "the event"
              let before = Evolve.ofPages story
              let after = Evolve.fold before events

              Expect.equal
                  after
                  { before with
                      Facts = before.Facts.Remove "bram-weaponless" }
                  "only that fact"
          }

          test "a split, no answer or a pick out of the list takes nothing off" {
              let lastWord (question: string) =
                  if question.TrimEnd().EndsWith $"{Ended.still}, {Ended.ended}." then ended else still

              for odds in [ lastWord; (fun _ -> None); (fun _ -> still) ] do
                  let judged = Expect.wantOk (judge (Ok [ numberOf sword ]) odds) "judged"
                  Expect.isEmpty (EndedStep.events judged) "kept"

              Expect.isEmpty (Expect.wantOk (judge (Ok [ 0; 99 ]) (fun _ -> ended)) "judged") "no such line"
              Expect.isError (judge (Error "no answer") (fun _ -> ended)) "the pick failed"
          }

          test "a fact set again meanwhile stays; lore told again comes back" {
              let world = Evolve.fold (Evolve.ofPages story) [ FactSet("bram-weaponless", "He lost it again.") ]
              Expect.equal (Evolve.fold world [ Ended.event sword ]) world "another value"

              let over = Evolve.fold world [ LoreEnded "The tide is rising." ]
              Expect.isFalse (List.contains "The tide is rising." over.Lore) "ended"
              Expect.contains (Evolve.fold over [ tide ]).Lore "The tide is rising." "told again"
          }

          test "the picker may only name numbers from the list, at most five" {
              let schema = Schema.endedReply 3
              Expect.stringContains schema "\"enum\":[\"1\",\"2\",\"3\"]" "the numbers"
              Expect.stringContains schema $"\"maxItems\":{Ended.maxPicks}" "and how many"
          } ]
