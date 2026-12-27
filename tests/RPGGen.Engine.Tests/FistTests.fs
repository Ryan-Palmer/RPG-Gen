/// The fist question (#543, #558, docs/design/fist-for-weapon.md) after the attack question and on a later round's orders,
/// with a fake server: when it is asked, and what its answer does.
module RPGGen.Engine.Tests.FistTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers with `replies` in turn: the attack question's reply, or the first word of a closed question; an empty word comes
/// with no odds.
type private Server(replies: string list) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = asked.Count

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let content = replies[asked.Count - 1]

            let odds =
                if content = "" then
                    []
                else
                    [ {| token = content
                         logprob = 0.0
                         top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ]

            let reply =
                Json.serialize
                    {| id = "fist"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             logprobs = {| content = odds |} |} ] |}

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

let private longsword = ItemId "bram-longsword"
/// A companion: code refuses the blow later, and the weapon is settled all the same.
let private mira = CharacterId "mira"

let private blow weapon : PlannedAction =
    { Actor = CharacterId "bram"
      Intent = "Bram charges Mira"
      Kind = Attack(mira, weapon) }

let private ask written answer words : Task<ActionKind * Llm.CallRecord list * int> =
    task {
        let reply =
            Json.serialize
                {| Target = "mira"
                   Weapon = (answer: string) |}

        let server = new Server(reply :: words)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askAttack engine world "Bram charges Mira." (blow written) CancellationToken.None

        return settled.Kind, calls, server.Asked - 1
    }

/// A later round's order, put to the question alone.
let private askBody action words : Task<ActionKind * Llm.CallRecord list * int> =
    task {
        let server = new Server(words)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults
        let! made, calls = SideQuestions.askBody engine world "Bram punches Mira." action CancellationToken.None
        return made.Kind, calls, server.Asked
    }

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "the fist question (#543)"
        [ testTask "OPEN in both orders gives the weapon back" {
              let! (kind: ActionKind), (calls: Llm.CallRecord list), (asked: int) =
                  ask (Some longsword) "UNARMED" [ "OPEN"; "OPEN" ]

              Expect.equal kind (Attack(mira, Some longsword)) "the longsword"
              Expect.equal (asked, count "fistasked" calls, count "fistarmed" calls) (2, 1, 1) "counted"
          }

          testTask "a blow with the body, orders that differ and an order with no odds stay a fist" {
              for words in [ [ "BODY" ]; [ "OPEN"; "BODY" ]; [ "OPEN"; "" ]; [ "" ] ] do
                  let! (kind: ActionKind), (calls: Llm.CallRecord list), (asked: int) =
                      ask (Some longsword) "UNARMED" words

                  Expect.equal kind (Attack(mira, None)) $"{words}"
                  Expect.equal (asked, count "fistarmed" calls) (words.Length, 0) $"{words}: counted"
          }

          testTask "it is asked of no other answer, and of no weapon the hero does not hold" {
              for written, answer, expected in
                  [ Some longsword, "bram-longsword", Some longsword
                    Some longsword, "IMPROVISED", None
                    None, "UNARMED", None
                    Some(ItemId "mira-dagger"), "UNARMED", None ] do
                  let! (kind: ActionKind), _, (asked: int) = ask written answer []
                  Expect.equal (kind, asked) (Attack(mira, expected), 0) $"{written} {answer}"
          }

          testTask "in a later round BODY in both orders takes the weapon away (#558)" {
              let! (kind: ActionKind), (calls: Llm.CallRecord list), (asked: int) =
                  askBody (blow (Some longsword)) [ "BODY"; "BODY" ]

              Expect.equal kind (Attack(mira, None)) "a fist"
              Expect.equal (asked, count "bodyasked" calls, count "bodymade" calls) (2, 1, 1) "counted"
          }

          testTask "in a later round any doubt keeps the weapon (#558)" {
              for words in [ [ "OPEN" ]; [ "BODY"; "OPEN" ]; [ "BODY"; "" ]; [ "" ] ] do
                  let! (kind: ActionKind), (calls: Llm.CallRecord list), (asked: int) =
                      askBody (blow (Some longsword)) words

                  Expect.equal kind (Attack(mira, Some longsword)) $"{words}"
                  Expect.equal (asked, count "bodymade" calls) (words.Length, 0) $"{words}: counted"
          }

          testTask
              "in a later round it is asked only of a party member's blow with a thing that the order does not name (#558)" {
              for action in
                  [ blow None
                    { blow (Some longsword) with
                        Intent = "Bram kicks a stone away and swings his longsword at Mira" }
                    { blow (Some longsword) with
                        Actor = CharacterId "wolf" }
                    { blow (Some longsword) with
                        Kind = NoRoll "ready" } ] do
                  let! (kind: ActionKind), (calls: Llm.CallRecord list), (asked: int) = askBody action []
                  Expect.equal (kind, calls.Length, asked) (action.Kind, 0, 0) $"{action}"
          } ]
