/// The questions about the plan's dangers (docs/design/real-dangers.md): what the answers make of somebody.
module RPGGen.Engine.Tests.MenaceStepTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private entry name role : CastEntry =
    { Key = CastKey "k1"
      Kind = CastPerson
      Name = name
      Role = role
      Wants = None
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

/// Answers each question with the letter of the line that has these words, or with no odds.
let private answering (answers: (string * string) list) : MenaceStep.Ask =
    fun agent _ question letters ->
        let words = answers |> List.tryFind (fst >> (=) agent) |> Option.map snd

        let letter =
            words
            |> Option.bind (fun words ->
                question.Split '\n'
                |> Array.tryFind (fun line -> line.Contains(words: string))
                |> Option.map (fun line -> string line[0]))

        letter
        |> Option.map (fun letter -> Map [ for each in letters -> each, (if each = letter then 1.0 else 0.0) ])
        |> Task.FromResult

let private judged answers person =
    task {
        let! found = MenaceStep.judge (answering answers) person

        return
            match found with
            | Some(MenaceJudged(_, blocks, attacks)) -> Some(List.tryHead blocks, attacks)
            | _ -> None
    }

[<Tests>]
let tests =
    testList
        "what the plan's danger is"
        [ testTask "a fighter, a creature, a clerk, and one the model said nothing of" {
              let hard = entry "Voss" "a hard captain"
              let attacks = "menaceaim", "attack them"

              let! fighter = judged [ "menacekind", "uses weapons"; attacks ] hard
              Expect.equal fighter (Some(Some "bandit-captain", true)) "a fighter"

              let! creature =
                  judged
                      [ "menacekind", "a creature"; "kindcheck", "an animal"; "creaturecheck", "a wolf"; attacks ]
                      hard

              Expect.isTrue
                  (creature |> Option.exists (fun (block: string option, attacks) -> block.IsSome && attacks))
                  "a creature"

              let! clerk = judged [ "menacekind", "does not fight"; attacks ] hard
              Expect.equal clerk (Some(None, false)) "a clerk has no block, and is not asked about"

              let! silent = judged [] hard
              Expect.isNone silent "no answer: asked again"

              let! noAim = judged [ "menacekind", "uses weapons" ] hard
              Expect.isNone noAim "nor half of one"
          }

          testTask "a band keeps the block of its words" {
              let! band = judged [ "menaceaim", "attack them" ] (entry "The Toll-Takers" "a gang of robbers")
              Expect.equal band (Some(None, true)) "only its aim is asked"
          }

          test "two orders that do not agree give nobody a block, and make nobody an attacker" {
              let odds answer =
                  Some(Map [ "A", (if answer = "A" then 1.0 else 0.0); "E", (if answer = "E" then 1.0 else 0.0) ])

              Expect.equal
                  (MenaceStep.kindOf [ MenacePrompts.kinds, odds "E"; List.rev MenacePrompts.kinds, odds "A" ])
                  (Some MenacePrompts.Kind.Bodiless)
                  "agreed"

              Expect.equal
                  (MenaceStep.kindOf [ MenacePrompts.kinds, odds "A"; List.rev MenacePrompts.kinds, odds "A" ])
                  (Some MenacePrompts.Kind.Plain)
                  "first a creature, then nothing with a body"

              Expect.isNone
                  (MenaceStep.kindOf [ MenacePrompts.kinds, None; List.rev MenacePrompts.kinds, None ])
                  "no odds"
          } ]
