/// The link question (#262, docs/design/chained-checks.md): when it is asked, and how its odds become a link.
module RPGGen.Engine.Tests.LinkQuestionTests

open System.Net
open System.Net.Http
open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private step actor intent kind : PlannedAction =
    { Actor = CharacterId actor
      Intent = intent
      Kind = kind }

let private bump = step "bram" "Bram barges in" (Check("", SkillCheck Athletics, Medium, Normal, None))

let private pick =
    step "mira" "Mira lifts a purse" (Check("", SkillCheck SleightOfHand, Medium, Normal, None))

let private strike = step "mira" "Mira stabs the jar" (Attack(CharacterId "bram", None))

/// The engine against a fake LM Studio: each question's answer word (with its odds) by a phrase in it, in order asked, and
/// the Interpreter's second answer. It keeps which were asked.
type private Server(tries: (string * float) list, split: PlannedAction list, links: (string * float) list) =
    inherit HttpMessageHandler()
    let queue items = ConcurrentQueue<string * float>(items: (string * float) list)
    let tries, links = queue tries, queue links
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let next name (words: ConcurrentQueue<string * float>) =
                asked.Enqueue name

                match words.TryDequeue() with
                | true, answer -> answer
                | _ -> failwith $"no answer left for {name}"

            let content, odds =
                if body.Contains "How many rolls does this need?" then
                    next "tries" tries
                elif body.Contains "What is true of the second step?" then
                    next "link" links
                else
                    asked.Enqueue "split"

                    let tryOf (action: PlannedAction) : Interpret.OwnTry =
                        { Intent = action.Intent
                          Kind = action.Kind }

                    Json.serialize
                        { Interpret.FirstTry = tryOf split[0]
                          Interpret.SecondTry = tryOf split[1] },
                    1.0

            let reply =
                Json.serialize
                    {| id = "chain"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             logprobs =
                              {| content =
                                  [ {| token = content
                                       logprob = log odds
                                       top_logprobs =
                                        [ {| token = content
                                             logprob = log odds |}
                                          {| token = (if content = "TWO" then "ONE" else "APART")
                                             logprob = log (1.001 - odds) |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

/// `askLinks` with the nth question answered by the nth of these words, with this probability.
let private ask (replies: (string * float) list) actions =
    task {
        let server = new Server([], [], replies)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults
        let! links, calls = SideQuestions.askLinks engine world "the plan" actions CancellationToken.None
        Expect.hasLength server.Asked replies.Length "one question per order"
        Expect.hasLength calls replies.Length "each call is recorded"
        return links
    }

/// `unfold` on these actions: the actions and links that stand, and what was asked.
let private unfold tries split links (actions: PlannedAction list) =
    task {
        let server = new Server(tries, split, links)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let folded: Interpret.Prepared =
            { Answer = actions
              Actions = actions
              Guards = []
              Calls = [] }

        let! (plan: Interpret.Prepared), (found: LinkedStep list), _ =
            Interpret.unfold engine world (Interpret.view world []) "the plan" folded CancellationToken.None

        return plan.Actions, found, server.Asked
    }

let private helps =
    [ { Step = 1
        After = 0
        Link = StepLink.Helps } ]

[<Tests>]
let tests =
    testList
        "the link question (#262)"
        [ testTask "HELPED and REQUIRES, clear in both orders, make their links" {
              let! (links: LinkedStep list) = ask [ "HELPED", 0.9; "HELPED", 0.8 ] [ bump; pick ]
              Expect.equal links helps "helps"
              let! (links: LinkedStep list) = ask [ "REQUIRES", 0.9; "REQUIRES", 0.8 ] [ bump; pick ]

              Expect.equal
                  links
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Needs } ]
                  "needs"
          }

          testTask "an answer unclear in one order makes no link; one step, or an attack, asks nothing" {
              let! (links: LinkedStep list) = ask [ "HELPED", 0.9; "HELPED", 0.6 ] [ bump; pick ]
              Expect.isEmpty links "0.6 is under the threshold"
              let! (links: LinkedStep list) = ask [] [ bump ]
              Expect.isEmpty links "no question"
              let! (links: LinkedStep list) = ask [] [ bump; strike ]
              Expect.isEmpty links "an attack on a creature is no step"
          }

          testTask "a folded plan is split when the line holds two tries and they are linked (#273)" {
              let! (actions: PlannedAction list), (links: LinkedStep list), (asked: string list) =
                  unfold [ "TWO", 0.9 ] [ bump; pick ] [ "HELPED", 0.9; "HELPED", 0.9 ] [ pick ]

              Expect.equal actions [ { bump with Actor = pick.Actor }; pick ] "two steps, both by the one hero"
              Expect.equal links helps "linked"
              Expect.equal asked [ "tries"; "split"; "link"; "link" ] "the calls"
          }

          test "the second answer names no actor and holds only acts that roll (#273)" {
              let schema, prompt = Interpret.splitRequest (Interpret.view world []) "the plan" (CharacterId "mira")

              Expect.stringContains schema "FirstTry" "the first try"
              Expect.isFalse (schema.Contains "\"Actor\"") "code fills in the actor"
              Expect.isFalse (schema.Contains "TakeRest" || schema.Contains "NoRoll") "acts that roll"
              Expect.stringContains prompt "In this line Mira makes two tries" "the hero is named"
          }

          test "the two-tries question is asked word for word as its threshold was set (#273)" {
              Expect.equal
                  (QuestionPrompts.triesQuestion "the plan")
                  "The player writes: the plan\nHow many rolls does this need?\nTWO: two rolls, one after the other: first a hard or risky act that could fail on its own, then another act that builds on it\nONE: one roll decides it all; any other act in the line is easy, safe, or only how the thing is done\nAnswer with one word: TWO or ONE."
                  "20261223-273-probe-2, wording 2"
          }

          testTask "an ordinary line costs one question and stays as it was (#273)" {
              let! (actions: PlannedAction list), (links: LinkedStep list), (asked: string list) =
                  unfold [ "ONE", 0.9 ] [] [] [ pick ]

              Expect.equal (actions, links) ([ pick ], []) "one step"
              Expect.equal asked [ "tries" ] "one call"
          }

          testTask "steps with no link between them leave the one action, and so does an unsure answer (#273)" {
              let! (actions: PlannedAction list), (links: LinkedStep list), _ =
                  unfold [ "TWO", 0.9 ] [ bump; pick ] [ "APART", 0.9 ] [ pick ]

              Expect.equal (actions, links) ([ pick ], []) "one step"

              let! (actions: PlannedAction list), (links: LinkedStep list), (asked: string list) =
                  unfold [ "TWO", 0.5 ] [] [] [ pick ]

              Expect.equal (actions, links) ([ pick ], []) "one step"
              Expect.equal asked [ "tries" ] "no second answer"
          }

          testTask "an attack on a creature is never asked about (#273)" {
              let! (actions: PlannedAction list), (links: LinkedStep list), (asked: string list) =
                  unfold [] [] [] [ strike ]

              Expect.equal (actions, links, asked) ([ strike ], [], []) "as it was"
          }

          test "the Resolver's dice say what the link did" {
              let line link before = Slice.rollLine world (Chained(CharacterId "mira", link, before))

              Expect.equal
                  (line StepLink.Helps StepOutcome.Worked)
                  "Mira: the step before worked, so this is easier"
                  "helped"

              Expect.equal
                  (line StepLink.Needs StepOutcome.Failed)
                  "Mira: the step before failed, so this is not tried"
                  "dropped"
          } ]
