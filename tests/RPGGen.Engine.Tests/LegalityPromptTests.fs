/// #245: the legality question's words, and the asking step with fake odds (which ops are asked, what a refusal
/// returns, what the same answer's facts add, and that a page with no risky op asks nothing).
module RPGGen.Engine.Tests.LegalityPromptTests

open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "opening: %A" errors

let private mira = CharacterId "mira"

let private ask =
    Legality.asked (Denials.ofPage world []) [] world (ChangeGold(mira, 50000)) |> Option.get

let private call: Llm.CallRecord =
    { Agent = "legalcheck"
      Seconds = 0.1
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false
      Retried = None }

/// Fake odds: NO by `no` in every order, and the questions asked.
let private fake (no: float) =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

    let odds =
        fun (_: string) (question: string) (_: CancellationToken) ->
            asked.Enqueue question
            System.Threading.Tasks.Task.FromResult(Some(Map [ "YES", 1.0 - no; "NO", no ]), call)

    odds, asked

let private askWith odds input ops =
    (Settle.askLegality
        odds
        world
        []
        input
        []
        (Denials.ofPage world [])
        (ops |> List.map (fun op -> op, world))
        CancellationToken.None)
        .Result

[<Tests>]
let tests =
    testList
        "legality prompts (#245)"
        [ test "the question: the slice, the player's words, the dice, the gain, its rule, each option in order" {
              let lines =
                  QuestionPrompts.legalityQuestion
                      "SLICE"
                      "Mira counts her winnings."
                      "- Mira: no roll needed"
                      []
                      ask
                      [ "YES"; "NO" ]
                  |> fun text -> text.Split('\n')

              Expect.equal lines[0] "SLICE" "the slice first, so both orders share a prefix"
              Expect.equal lines[2] "The player wrote: Mira counts her winnings." "the words"
              Expect.equal lines[3] "The dice and the rules on this page:" "the dice"
              Expect.equal lines[5] "The DM is about to give Mira 500 gp." "the gain"
              Expect.stringStarts lines[6] "Rule: Coin comes from the story" "the coin rule"
              Expect.equal lines[7] "Does the story give this?" "the question"
              Expect.stringStarts lines[8] "YES: the story gives it" "YES first"
              Expect.stringStarts lines[9] "NO: nothing in the story gives it" "then NO"
              Expect.equal lines[10] "Answer with one word: YES, NO." "the words to answer with"

              let reversed =
                  QuestionPrompts.legalityQuestion "SLICE" "x" "" [ "Mira pays 1 cp" ] ask [ "NO"; "YES" ]
                  |> fun text -> text.Split('\n')

              Expect.isFalse (reversed |> Array.exists (fun line -> line.StartsWith "The dice")) "no dice, no line"
              Expect.equal reversed[3] "In the same answer: Mira pays 1 cp." "the same answer's facts"
              Expect.stringStarts reversed[7] "NO:" "NO first"
          }

          test "a clear NO in both orders refuses the op with the question's reason; a YES lets it stand" {
              let ops = [ ChangeGold(mira, 50000); ChangeGold(mira, -100); SetFact("tide", "high") ]
              let odds, asked = fake 0.95
              let refused, checks, calls = askWith odds "Mira counts her winnings." ops
              Expect.equal refused [ ChangeGold(mira, 50000), Legality.refusal ask ] "the coin is refused"
              Expect.equal (calls.Length, asked.Count) (2, 2) "one question, two orders"

              Expect.equal
                  (checks |> List.map (fun check -> check.Given, check.Refused, check.Odds.Length))
                  [ "Mira 500 gp", true, 2 ]
                  "the question as asked"

              Expect.stringContains (Seq.head asked) "In the same answer: Mira pays 1 gp." "the purchase is stated"
              let yes, _ = fake 0.1
              let kept, _, _ = askWith yes "Mira sells her rope." ops
              Expect.isEmpty kept "YES: nothing refused"
          }

          test "no risky op: nothing is asked" {
              let odds, asked = fake 0.95

              let refused, checks, calls =
                  askWith odds "Mira waves." [ SetFact("tide", "high"); ChangeGold(mira, -100) ]

              Expect.equal (refused, checks, calls, asked.Count) ([], [], [], 0) "no calls"
          }

          test "an op an earlier answer was asked about and passed is not asked again; any other op is" {
              let odds, asked = fake 0.1
              let gold = ChangeGold(mira, 50000)
              let judged = Denials.ofPage world [] |> Denials.withJudged [ gold ]

              let _, checks, _ =
                  (Settle.askLegality odds world [] "Mira takes it." [] judged [ gold, world ] CancellationToken.None)
                      .Result

              Expect.equal (checks, asked.Count) ([], 0) "not asked again"

              let other = ChangeGold(mira, 100)

              let _, again, _ =
                  (Settle.askLegality odds world [] "Mira takes it." [] judged [ other, world ] CancellationToken.None)
                      .Result

              Expect.equal again.Length 1 "a new op is asked"
          } ]
