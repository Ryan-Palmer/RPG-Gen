/// The strike question (#317, docs/design/ready-question.md) and the described question (#478) with a fake server: when it is asked, and what its answer does.
module RPGGen.Engine.Tests.StrikeTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// A reply of this one word, with its odds; an empty word comes back with no odds.
let private answer (word: string) =
    let odds =
        if word = "" then
            []
        else
            [ {| token = word
                 logprob = 0.0
                 top_logprobs = [ {| token = word; logprob = 0.0 |} ] |} ]

    let reply =
        Json.serialize
            {| id = "strike"
               ``object`` = "chat.completion"
               created = 0
               model = Llm.defaults.Model
               choices =
                [ {| index = 0
                     finish_reason = "stop"
                     message = {| role = "assistant"; content = word |}
                     logprobs = {| content = odds |} |} ] |}

    new HttpResponseMessage(
        HttpStatusCode.OK,
        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
    )

/// Answers the first question with `first` and every later one with `later`; an empty word comes back with no odds.
type private Server(first: string, later: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body
            let word = if asked.Count = 1 then first else later

            return answer word
        }

/// The attack question picks `target`, unarmed; then `first` and `later` answer the described question, and the blow question
/// is told of a thing.
type private TargetServer(target: string, first: string, later: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let word =
                if asked.Count = 1 then $"""{{"Target":"{target}","Weapon":"UNARMED"}}"""
                elif body.Contains "What is this blow meant for?" then AttackChoice.AtThing
                elif asked.Count = 2 then first
                else later

            return answer word
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private bram = CharacterId "bram"

let private attack: PlannedAction =
    { Actor = bram
      Intent = "Bram draws his longsword to strike."
      Kind = Attack(bram, None) }

let private ask (action: PlannedAction) first later : Task<PlannedAction * Llm.CallRecord list * int> =
    task {
        let server = new Server(first, later)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askStrike engine world "Bram draws his longsword." action CancellationToken.None

        return settled, calls, server.Asked.Length
    }

let private askTarget target first later (intent: string) : Task<PlannedAction * Llm.CallRecord list * string list> =
    task {
        let withPorters, _, _ =
            let context: Decide.Context =
                { Rng = Rng.seeded 7UL
                  AttackedThisPage = Set.empty
                  Denials = None
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }

            let person name look : Op =
                CreateCharacter
                    { Name = name
                      Pronouns = Some Pronouns.They
                      Concept = look
                      Visual = look
                      Description = ""
                      StatBlock = None
                      Attitude = Indifferent
                      Place = Place "here"
                      Carrying = [] }

            Decide.applyOps
                context
                world
                [ person "Porters" "broad men in leather aprons"; person "Clerk" "a thin man with a ledger" ]

        let server = new TargetServer(target, first, later)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let blow =
            { attack with
                Intent = intent
                Kind = Attack(CharacterId "clerk", None) }

        let! settled, calls =
            SideQuestions.askAttack
                engine
                withPorters
                "Porters crowd the jetty."
                "Bram punches the nearest porter."
                blow
                CancellationToken.None

        return settled, calls, server.Asked
    }

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "the strike question (#317)"
        [ testTask "no blow in both orders: the attack becomes an act with no roll that says so" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask attack "NOT" "NOT"
              Expect.equal settled.Kind (NoRoll AttackChoice.NoBlowReason) "no roll"

              Expect.equal
                  settled.Intent
                  "Bram draws his longsword to strike (no blow is struck)"
                  "the storyteller is told"

              Expect.equal (asked, count "strikeasked" calls, count "strikenone" calls) (2, 1, 1) "counted"
          }

          testTask "a blow is settled by the first order" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask attack "STRIKE" "NOT"
              Expect.equal settled attack "kept"
              Expect.equal (asked, count "strikeasked" calls, count "strikenone" calls) (1, 1, 0) "one call"
          }

          testTask "orders that differ, and an order with no odds, keep the attack" {
              let! (differ: PlannedAction), _, _ = ask attack "NOT" "STRIKE"
              Expect.equal differ attack "they differ"
              let! (failed: PlannedAction), (calls: Llm.CallRecord list), _ = ask attack "NOT" ""
              Expect.equal failed attack "no odds"
              Expect.equal (count "strikefailed" calls) 1 "the failure is counted"
          }

          testTask "after NOBODY, a blow at somebody only described lands when both orders are sure (#478)" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: string list) =
                  askTarget "NOBODY" "2" "1" "Bram swings his fist."

              Expect.equal
                  settled
                  { attack with
                      Intent = "Bram swings his fist (at Porters)"
                      Kind = Attack(CharacterId "porters", None) }
                  "at the one meant, with their name for the later guards"

              Expect.equal
                  (asked.Length, count "describedasked" calls, count "describedstruck" calls, count "blowasked" calls)
                  (3, 1, 1, 0)
                  "counted, and no question about a thing"

              Expect.stringContains asked[1] "Porters crowd the jetty." "the page before"
              Expect.stringContains asked[1] "a thin man with a ledger" "who is here"
          }

          testTask "in doubt, today's way goes on: the question about a thing (#478)" {
              for first, later in [ "NONE", "1"; "2", "2"; "2", "UNCLEAR"; "2", "" ] do
                  let! (settled: PlannedAction), (calls: Llm.CallRecord list), _ =
                      askTarget "NOBODY" first later "Bram swings his fist."

                  Expect.isTrue settled.Kind.IsCheck $"{first}, {later}: a blow at a thing"

                  Expect.equal
                      (count "describedasked" calls, count "describedstruck" calls, count "blowplayed" calls)
                      (1, 0, 1)
                      "asked"
          }

          testTask "somebody picked, and an act that stands after NOBODY, are not asked about (#478)" {
              for target, intent in [ "porters", "Bram swings his fist."; "NOBODY", "Bram punches the Clerk." ] do
                  let! (settled: PlannedAction), (calls: Llm.CallRecord list), _ = askTarget target "2" "1" intent
                  Expect.equal settled.Intent intent target
                  Expect.equal (count "describedasked" calls) 0 "not asked"
          }

          testTask "any other act, and an attack by somebody outside the party, asks nothing" {
              for action in
                  [ { attack with Kind = NoRoll "talking" }
                    { attack with
                        Actor = CharacterId "old-tam" } ] do
                  let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: int) = ask action "NOT" "NOT"
                  Expect.equal (settled, calls, asked) (action, [], 0) "as it was"
          } ]
