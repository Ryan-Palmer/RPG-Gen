/// The creature questions (#406) with a fake model: what is asked, when it stops, and the words.
module RPGGen.Engine.Tests.CreatureStepTests

open System.Collections.Generic
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Engine

/// Answers with the letter of the option whose text holds one of these words. The questions asked, and the creature.
let private asking (chosen: string list) name look =
    let asked = Queue<string * string>()

    let ask: CreatureStep.Ask<unit> =
        fun agent _ question letters ->
            asked.Enqueue(agent, question)

            let answer =
                letters
                |> List.tryFind (fun letter ->
                    question.Split '\n'
                    |> Array.exists (fun line ->
                        line.StartsWith $"{letter}: " && chosen |> List.exists (fun words -> line.Contains words)))

            Task.FromResult(answer |> Option.map (fun letter -> Map [ letter, 1.0 ]), ())

    let found, _ = (CreatureStep.creature ask name "giant-rat" look).GetAwaiter().GetResult()
    List.ofSeq asked, found |> Option.map _.Word

[<Tests>]
let tests =
    testList
        "creature questions (#406)"
        [ test "a crab: the kind, then which, each in two orders" {
              let asked, found = asking [ "an animal"; "a crab" ] "Clacker" "a boulder with pincers"
              Expect.equal found (Some "crab") "by its look"
              Expect.equal (asked |> List.map fst) [ "kindcheck"; "kindcheck"; "creaturecheck"; "creaturecheck" ] "four"
              let first = snd asked.Head
              Expect.stringContains first "a boulder with pincers" "the look"
              Expect.isFalse (first.Contains "giant-rat") "a concept that is only a key is not shown"
          }

          test "a person is one call, and none of these is nobody" {
              Expect.equal
                  (asking [ "a person: a human" ] "Miller" "a man in a floury apron"
                   |> fun (asked, found) -> asked.Length, found)
                  (1, None)
                  "a miller"

              Expect.isNone (asking [ "an animal"; "none of these" ] "Seal" "a sleek grey seal" |> snd) "a seal"
              Expect.isNone (asking [] "Thing" "a thing" |> snd) "no odds"
          }

          test "every creature has its words, and no question has more options than letters" {
              for creature in all do
                  Expect.isNotEmpty (CreaturePrompts.creatureText creature.Word) creature.Word

              for kind in kinds do
                  Expect.isLessThanOrEqual (within kind).Length 26 $"{kind}"
          } ]
