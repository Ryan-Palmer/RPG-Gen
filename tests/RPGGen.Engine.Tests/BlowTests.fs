/// The blow question (#314, docs/design/blow-at-thing.md) after the attack question, with a fake server: when it is
/// asked, and what its answer does.
module RPGGen.Engine.Tests.BlowTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The attack question's reply, and the first word of every blow question; it keeps the questions asked.
/// `word`: the blow question's; `yielded`: the answer about a foe who gave up (#588), whose name is `spent`.
type Server(target: string, weapon: string, word: string, yielded: string, spent: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    /// "attack", "yielded" or "blow", in order.
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let isBlow = body.Contains "What is this blow meant for?"
            let isYielded = body.Contains $"blow meant for {spent}?"

            asked.Enqueue(
                if isBlow then "blow"
                elif isYielded then "yielded"
                else "attack"
            )

            let content =
                if isBlow then word
                elif isYielded then yielded
                else Json.serialize {| Target = target; Weapon = weapon |}

            let reply =
                Json.serialize
                    {| id = "blow"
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
                                       logprob = 0.0
                                       top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private bram = CharacterId "bram"

let private strikes: PlannedAction =
    { Actor = bram
      Intent = "Bram strikes the boathouse door"
      Kind = Attack(bram, None) }

let private ask (action: PlannedAction) target word : Task<PlannedAction * Llm.CallRecord list * string list> =
    task {
        let server = new Server(target, "bram-longsword", word, "", "Mira")
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askAttack engine world "Bram strikes the boathouse door." action CancellationToken.None

        return settled, calls, server.Asked
    }

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "the blow question (#314)"
        [ testTask "after NOBODY it is asked in both orders, and a thing is played" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: string list) =
                  ask strikes "NOBODY" "THING"

              Expect.isTrue settled.Kind.IsCheck "a check"
              Expect.equal asked [ "attack"; "blow"; "blow" ] "the calls"

              Expect.equal
                  (count "blowcheck" calls, count "blowasked" calls, count "blowplayed" calls)
                  (2, 1, 1)
                  "counted"
          }

          testTask "somebody absent stays refused" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), _ = ask strikes "NOBODY" "SOMEONE"
              Expect.equal settled.Kind (Impossible(AttackChoice.nobodyReason strikes.Intent)) "as before"
              Expect.equal (count "blowasked" calls, count "blowplayed" calls) (1, 0) "asked, nothing changed"
          }

          testTask "an attack on somebody listed asks nothing more" {
              let! (settled: PlannedAction), _, (asked: string list) = ask strikes "mira" "THING"
              Expect.isTrue settled.Kind.IsAttack "an attack (code refuses it later: a companion)"
              Expect.equal asked [ "attack" ] "one call"
          }

          testTask
              "a foe who gave up is asked about by name after NOBODY, and struck only when both orders say so (#588)" {
              let mira = CharacterId "mira"

              let beaten =
                  { world with
                      PaidFoes = Set [ mira ]
                      Party = world.Party |> List.filter ((<>) mira)
                      Characters =
                          world.Characters.Change(
                              mira,
                              Option.map (fun one ->
                                  { one with
                                      Kind = NonPlayer
                                      Attitude = Indifferent })
                          ) }

              let blow =
                  { strikes with
                      Intent = "Bram strikes the robber who gave up"
                      Kind = Attack(mira, None) }

              // The attack question may name them itself: that alone strikes nobody.
              for target, yielded, isStruck, expected in
                  [ "NOBODY", "YES", true, [ "attack"; "yielded"; "yielded" ]
                    "NOBODY", "NO", false, [ "attack"; "yielded"; "blow"; "blow" ]
                    "mira", "YES", true, [ "attack"; "yielded"; "yielded" ]
                    "mira", "NO", false, [ "attack"; "yielded" ] ] do
                  let server = new Server(target, "bram-longsword", "SOMEONE", yielded, "Mira")
                  let engine = Shared.create (new HttpClient(server)) Llm.defaults

                  let! (settled: PlannedAction), (calls: Llm.CallRecord list) =
                      SideQuestions.askAttack engine beaten "Bram finishes her." blow CancellationToken.None

                  Expect.equal
                      (Combat.partyAttacks 7UL 3 beaten [ settled ]).IsEmpty
                      (not isStruck)
                      $"{target} {yielded}"

                  Expect.equal (settled.Intent.Contains "Mira") isStruck $"{yielded}: named for the later guards"
                  Expect.equal server.Asked expected $"{yielded}: the calls"
                  Expect.equal (count "yieldedasked" calls) 1 "counted"
                  Expect.equal (count "yieldedstruck" calls) (if isStruck then 1 else 0) "counted"

              // A harmful spell asks the same, and is not cast when it is meant for nobody here.
              let bolt =
                  { blow with
                      Intent = "Bram casts Guiding Bolt at the bandit"
                      Kind = Cast(SpellId "guiding-bolt", [ mira ]) }

              for yielded, isCast in [ "YES", true; "NO", false ] do
                  let server = new Server("mira", "", "", yielded, "Mira")
                  let engine = Shared.create (new HttpClient(server)) Llm.defaults

                  let! (settled: PlannedAction), _ =
                      SideQuestions.askAtSpent engine beaten "If the thug is there, a bolt." bolt CancellationToken.None

                  Expect.equal settled.Kind.IsCast isCast $"{yielded}: cast"
                  Expect.isTrue (List.contains "yielded" server.Asked) "asked"

              let heal =
                  { bolt with
                      Kind = Cast(SpellId "cure-wounds", [ mira ]) }

              let server = new Server("mira", "", "", "NO", "Mira")
              let engine = Shared.create (new HttpClient(server)) Llm.defaults

              let! (healed: PlannedAction), _ =
                  SideQuestions.askAtSpent engine beaten "Bram heals her." heal CancellationToken.None

              Expect.equal healed heal "healing is never held back"
          }

          testTask "in a fight a spell at a foe who gave up asks the same" {
              let mira = CharacterId "mira"

              let one id side zone =
                  { Id = id
                    Side = side
                    Initiative = 10
                    Zone = zone }

              let fight =
                  { Round = 2
                    Order = [ one bram PartySide None; one mira FoeSide (Some Close) ]
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              let yieldedNow =
                  { world with
                      Party = world.Party |> List.filter ((<>) mira)
                      Combat = Some fight
                      Characters =
                          world.Characters
                              .Change(
                                  mira,
                                  Option.map (fun one ->
                                      { one with
                                          Kind = NonPlayer
                                          Attitude = Indifferent })
                              )
                              .Change(
                                  bram,
                                  Option.map (fun one ->
                                      { one with
                                          Spells = Some(Set [ "burning-hands" ]) })
                              ) }

              let orders =
                  """{"Orders":[{"Actor":"bram","Intent":"Bram casts Burning Hands at Mira","Kind":{"Cast":{"spell":"burning-hands","targets":["mira"]}}}]}"""

              for yielded, isCast in [ "YES", true; "NO", false ] do
                  let server = new Server("mira", "", "", yielded, "Mira")

                  let engine =
                      { Shared.create (new HttpClient(server)) Llm.defaults with
                          Orders = DrawnInTests.agent "orders" orders }

                  let! (result: Result<PlannedAction list * InterpreterTrace option, string>), _, _ =
                      Interpret.interpretOrders
                          engine
                          yieldedNow
                          fight
                          (Interpret.view yieldedNow [])
                          "Bram casts burning hands at them."
                          CancellationToken.None

                  let actions, _ = Expect.wantOk result "read"

                  Expect.equal
                      (actions |> List.map (fun action -> action.Kind.IsCast))
                      [ isCast ]
                      $"{yielded}: %A{actions}"
          } ]
