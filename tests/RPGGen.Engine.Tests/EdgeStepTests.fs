/// The edge question as a turn asks it (#398): which acts are asked about, a contest's own question first, what an
/// answer becomes, and how an edge and a finished fight (#401) are told.
module RPGGen.Engine.Tests.EdgeStepTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private wolf = CharacterId "wolf"

let private world =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, _ =
        Decide.applyOps
            context
            opened
            [ CreateCharacter
                  { Name = "Wolf"
                    Pronouns = None
                    Concept = "wolf"
                    Visual = "wolf"
                    Description = "wolf"
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    built

/// Answers every odds question with the first of `answers` whose words it holds ("FAIL": the call fails), else with a
/// word that is no answer.
type private Answers(answers: (string * string) list) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let word =
                answers
                |> List.tryFind (fun (words, _) -> body.Contains words)
                |> Option.map snd
                |> Option.defaultValue "HMM"

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", word)

            return
                new HttpResponseMessage(
                    (if word = "FAIL" then HttpStatusCode.BadRequest else HttpStatusCode.OK),
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

let private contestWords = "what does this action do to Wolf"
let private edgeWords = "what does that do to Wolf"
let private clearWords = "is Mira harder to hit"

/// The answers kept after the edge step, and how many questions were asked.
let private ask answers foes before (action: PlannedAction) =
    let odds = new Answers(answers)
    let engine = Shared.create (new HttpClient(odds)) Llm.defaults

    let kept, calls =
        (SideQuestions.askEdges engine world foes before [ action ] CancellationToken.None).Result

    RulingAnswers.tryFind kept action, odds.Asked, calls

let private act intent kind : PlannedAction =
    { Actor = mira
      Intent = intent
      Kind = kind }

let private sand =
    act "Mira kicks sand at the wolf" (Check("a trick", SkillCheck SleightOfHand, Medium, Normal, None))

let private wrestle =
    act "Mira wrestles the wolf" (Contest(SkillCheck Athletics, wolf, SkillCheck Athletics))

[<Tests>]
let tests =
    testList
        "the edge question (#398)"
        [ test "each clear answer is kept, asked in both orders" {
              for word, edge in Rulings.edgeWords do
                  let kept, asked, _ = ask [ edgeWords, word ] [ wolf ] RulingAnswers.none sand
                  Expect.equal kept (Some(EdgeAnswer(wolf, edge))) word
                  Expect.equal asked.Length 2 "two orders"
          }

          test "a bodily act that does nothing to the foe is asked whether it gets the hero out of the way (#547)" {
              let roll =
                  act "Mira rolls away from the wolf" (Check("a roll", SkillCheck Acrobatics, Medium, Normal, None))

              let kept answers action =
                  let kept, asked, calls = ask ((edgeWords, "OTHER") :: answers) [ wolf ] RulingAnswers.none action
                  kept, asked.Length, calls |> List.exists (fun call -> call.Agent = "clearused")

              let given edge = Some(EdgeAnswer(wolf, edge))
              Expect.equal (kept [ clearWords, "CLEAR" ] roll) (given Clear, 4, true) "clear, in both orders"
              Expect.equal (kept [ clearWords, "OTHER" ] roll) (given NoEdge, 3, false) "OTHER in the first: enough"
              Expect.equal (kept [] roll) (given NoEdge, 3, false) "no clear answer"
              Expect.equal (kept [ clearWords, "FAIL" ] roll) (given NoEdge, 4, false) "a failed call"
              Expect.equal (kept [ clearWords, "CLEAR" ] sand) (given NoEdge, 2, false) "not a bodily act"
          }

          test "unclear odds hinder, a failed call gives nothing; both are counted as asked, not as used" {
              for answers, expected in [ [], Some(EdgeAnswer(wolf, Hinder)); [ edgeWords, "FAIL" ], None ] do
                  let kept, _, calls = ask answers [ wolf ] RulingAnswers.none sand
                  Expect.equal kept expected $"%A{answers}"
                  Expect.isTrue (calls |> List.exists (fun call -> call.Agent = "edgeasked")) "asked"
                  Expect.isFalse (calls |> List.exists (fun call -> call.Agent = "edgeused")) "not used"
          }

          test "one failed call gives nothing, though the other answer was clear" {
              // The first order lists OPEN first; the second, reversed, lists it last, and that call fails.
              let first, last = "Answer with one word: OPEN", "Answer with one word: OTHER"
              let kept, _, _ = ask [ last, "FAIL"; first, "OTHER" ] [ wolf ] RulingAnswers.none sand
              Expect.equal kept None "no edge, for either side"
          }

          test "nothing is asked with no foe in a round, or after a hold, a knock-down or a push" {
              let silent foes before action =
                  let _, asked, _ = ask [ edgeWords, "OPEN" ] foes before action
                  Expect.isEmpty asked "no question"

              silent [] RulingAnswers.none sand

              for effect in [ Grapple; ShoveDown; PushAway ] do
                  silent [ wolf ] (Map.ofList [ (mira, wrestle.Intent), ContestAnswer effect ]) wrestle
          }

          test "a contest that is no hold or shove is asked about, and the edge takes its place" {
              let before: RulingAnswers = Map.ofList [ (mira, wrestle.Intent), ContestAnswer NoHold ]
              let kept, asked, _ = ask [ contestWords, "OTHER"; edgeWords, "WEAK" ] [ wolf ] before wrestle
              Expect.equal kept (Some(EdgeAnswer(wolf, Hinder))) "hindered"
              Expect.equal asked.Length 2 "only the edge question"
          }

          test "what somebody new fights with is told only when they fight at once (#467)" {
              let made = world.Characters[CharacterId "wolf"]

              let before =
                  { world with
                      Characters = world.Characters.Remove made.Id }

              let took = [ TookUp(made.Id, OwnThing.BareHands) ]
              Expect.isEmpty (Slice.facts before world took) "nobody has seen them fight"

              let fighting =
                  Combat.ambush 7UL 3 world [ StartFight([ wolf ], false, "it springs") ] |> fst |> Evolve.fold world

              Expect.equal (Slice.facts before fighting took) [ "Wolf fights with bare hands" ] "in a fight"
              Expect.equal (Slice.facts world world took) [ "Wolf fights with bare hands" ] "known before"
          }

          test "an edge and the end of a won fight are told as plain facts" {
              let edge kind =
                  EdgeWon
                      { On = wolf
                        Kind = kind
                        By = mira
                        EndsAfterRound = 2 }

              let foe = world.Characters[wolf]

              let fell = Damaged(wolf, 4, Bludgeoning, "the heroes' last blows", { foe.Hp with Current = 0 })

              let facts =
                  Slice.facts world world [ edge EdgeKind.Open; edge EdgeKind.Hindered; fell ] |> String.concat "\n"

              Expect.stringContains facts "Wolf is open to the party's blows, thanks to Mira" "an opening"
              Expect.stringContains facts "Wolf is hampered by Mira and strikes badly" "hindered"
              Expect.stringContains facts "from the heroes' last blows and falls" "the end"
          }

          test
              "a breath to come is told as held, once, and nothing is told when the sign goes or the breath is back (#443)" {
              let sign: Resource =
                  { Current = 1
                    Max = 1
                    Recharge = Never }

              let told events = Slice.facts world world events
              let drawn = ResourceGranted(wolf, Srd.BreathSign, sign)
              Expect.equal (told [ drawn; drawn ]) [ "Wolf draws in a long, deep breath and holds it" ] "the sign"

              let silent =
                  [ ResourceSet(wolf, Srd.BreathSign, 0)
                    ResourceSet(wolf, Srd.BreathPool, 1)
                    ResourceGranted(wolf, Srd.BreathPool, { sign with Current = 0 }) ]

              Expect.isEmpty (told silent) "nothing"
          } ]
