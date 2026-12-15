/// The downed check (#115): the question's text and `Pipeline.downedCheck` against fake odds and a fake rewrite.
module RPGGen.Engine.Tests.DownedCheckTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Engine

/// Fake odds in both orders: YES where `acting` holds for the question, else NO. `asked` keeps every question.
let private fakeOdds (acting: string -> bool) (asked: ResizeArray<string>) =
    fun (_: string) (question: string list -> string) (_: CancellationToken) ->
        let questions = Prompts.yesNoOrders |> List.map question
        asked.AddRange questions

        let odds =
            questions
            |> List.map (fun text ->
                let yes = acting text
                Some(Map [ "YES", (if yes then 0.9 else 0.05); "NO", (if yes then 0.1 else 0.95) ]))

        Task.FromResult odds

/// A question's text names `name` as the one asked about, and quotes `text`.
let private about (name: string) (text: string) (question: string) =
    question.Contains $"does {name} act?" && question.Contains text

[<Tests>]
let tests =
    testList
        "downed check (#115)"
        [ test "the question gives only the text and the name, in the order asked" {
              let forward = Prompts.downedQuestion "Mira" "Mira lunges." [ "YES"; "NO" ]
              let reversed = Prompts.downedQuestion "Mira" "Mira lunges." [ "NO"; "YES" ]
              Expect.stringContains forward "The text: Mira lunges." "the page's text"
              Expect.stringContains forward "In this text, does Mira act?" "Ryan's question"
              Expect.stringEnds forward "Answer with one word: YES, NO." "forward order"
              Expect.stringEnds reversed "Answer with one word: NO, YES." "reversed order"
              Expect.isLessThan (forward.IndexOf "YES: Mira acts") (forward.IndexOf "NO: Mira does not act") "YES first"
          }

          testTask "nobody acting: no rewrite, the first text kept" {
              let asked = ResizeArray()
              let rewrites = ResizeArray()

              let rewrite actors =
                  rewrites.Add actors
                  Task.FromResult(Ok "again")

              let! text, first, (counts: Map<string, float>) =
                  Pipeline.downedCheck
                      (fakeOdds (fun _ -> false) asked)
                      rewrite
                      0.5
                      [ "Mira"; "Bram" ]
                      "They lie still."
                      CancellationToken.None

              Expect.equal text "They lie still." "first text"
              Expect.isNone first "nothing kept aside"
              Expect.isEmpty rewrites "no rewrite"
              Expect.equal asked.Count 4 "two names, both orders"
              Expect.equal counts["downedasked"] 2.0 "asked"
              Expect.equal counts["downedrewrites"] 0.0 "rewrites"
              Expect.equal counts["downedstill"] 0.0 "still"
          }

          testTask "an acting member: one rewrite for them alone, asked about again and kept" {
              let asked = ResizeArray()
              let rewrittenFor = ResizeArray()

              let rewrite actors =
                  rewrittenFor.Add actors
                  Task.FromResult(Ok "Mira lies still. Bram holds.")

              let acting = about "Mira" "Mira lunges"

              let! text, first, (counts: Map<string, float>) =
                  Pipeline.downedCheck
                      (fakeOdds acting asked)
                      rewrite
                      0.5
                      [ "Mira"; "Bram" ]
                      "Mira lunges at the wolf."
                      CancellationToken.None

              Expect.equal text "Mira lies still. Bram holds." "the rewrite is kept"
              Expect.equal first (Some "Mira lunges at the wolf.") "the first text is kept on the page"
              Expect.equal (List.ofSeq rewrittenFor) [ [ "Mira" ] ] "one rewrite, for the actor alone"
              Expect.equal asked.Count 6 "two names, then Mira again, both orders each"
              Expect.isTrue (asked |> Seq.skip 4 |> Seq.forall (about "Mira" "Mira lies still")) "second pass"
              Expect.equal counts["downedrewrites"] 1.0 "one rewrite"
              Expect.equal counts["downedstill"] 0.0 "clean after the rewrite"
          }

          testTask "a rewrite still acting is kept and counted; never a second rewrite" {
              let rewrites = ResizeArray()

              let rewrite actors =
                  rewrites.Add actors
                  Task.FromResult(Ok "Mira lunges again.")

              let! text, first, (counts: Map<string, float>) =
                  Pipeline.downedCheck
                      (fakeOdds (fun question -> question.Contains "does Mira act?") (ResizeArray()))
                      rewrite
                      0.5
                      [ "Mira" ]
                      "Mira lunges."
                      CancellationToken.None

              Expect.equal text "Mira lunges again." "kept"
              Expect.equal rewrites.Count 1 "one rewrite only"
              Expect.equal counts["downedstill"] 1.0 "still acting"
          }

          testTask "a failed rewrite keeps the first text" {
              let! text, first, (counts: Map<string, float>) =
                  Pipeline.downedCheck
                      (fakeOdds (fun _ -> true) (ResizeArray()))
                      (fun _ -> Task.FromResult(Error "the storyteller wrote nothing"))
                      0.5
                      [ "Mira" ]
                      "Mira lunges."
                      CancellationToken.None

              Expect.equal text "Mira lunges." "first text"
              Expect.isNone first "no rewrite to set it aside for"
              Expect.equal counts["downedrewrites"] 0.0 "no rewrite"
              Expect.equal counts["downedstill"] 1.0 "still acting"
          }

          testTask "missing odds never count as acting" {
              let none =
                  fun (_: string) (_: string list -> string) (_: CancellationToken) ->
                      Task.FromResult [ None; Some(Map [ "YES", 0.99; "NO", 0.01 ]) ]

              let! shares = Pipeline.downedShares none "Mira lunges." [ "Mira" ] CancellationToken.None
              Expect.equal shares [ "Mira", None ] "no share"

              let! text, first, (counts: Map<string, float>) =
                  Pipeline.downedCheck
                      none
                      (fun _ -> Task.FromResult(Ok "again"))
                      0.5
                      [ "Mira" ]
                      "Mira lunges."
                      CancellationToken.None

              Expect.equal text "Mira lunges." "first text"
              Expect.equal counts["downedrewrites"] 0.0 "no rewrite"
          } ]

[<Tests>]
let requests =
    test "the rewrite's request has the state and the facts, not the player's words or the beat (#115)" {
        let request = Prompts.narrateFactsUser "SLICE" [ "Mira is stable."; "The wolf bites Bram." ] []

        Expect.equal request "SLICE\nFACTS:\n- Mira is stable.\n- The wolf bites Bram.\n\nTell it." "facts only"
        Expect.isFalse (request.Contains "THE PLAYER WROTE") "no player's words"
        Expect.isFalse (request.Contains "the beat") "no beat"
    }
