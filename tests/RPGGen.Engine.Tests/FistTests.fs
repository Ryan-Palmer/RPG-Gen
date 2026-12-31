/// The fist question (#543, docs/design/fist-for-weapon.md) after the attack question, and on a later round's order (#558,
/// docs/design/fight-lines.md), with a fake server: when it is asked, and what its answer does.
module RPGGen.Engine.Tests.FistTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers with `replies` in turn: the attack question's reply, or the word of a closed question; an empty one comes with
/// no odds.
type private Server(replies: string list) =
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

let private answered weapon = Json.serialize {| Target = "mira"; Weapon = weapon |}

let private ask written answer words : Task<ActionKind * Llm.CallRecord list * int> =
    task {
        let server = new Server(answered answer :: words)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askAttack engine world "Bram charges Mira." (blow written) CancellationToken.None

        return settled.Kind, calls, server.Asked.Length - 1
    }

/// A later round's order, whose own sentence names a sword that the player did not write.
let private orderOf (input: string) replies =
    task {
        let server = new Server(replies)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let written =
            { blow (Some longsword) with
                Intent = "Bram strikes Mira with his longsword" }

        let! struck, calls = SideQuestions.askBodies engine world input [ written ] CancellationToken.None

        return List.exactlyOne struck, calls, server.Asked
    }

let private order replies = orderOf "Bram punches Mira." replies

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

          testTask "a later round's order is a blow with the body when both questions say so (#558)" {
              let! (struck: PlannedAction), calls, (asked: string list) = order [ "BODY"; "BODY"; answered "UNARMED" ]
              Expect.equal struck.Kind (Attack(mira, None)) "the fist"
              Expect.equal (asked.Length, count "bodyasked" calls, count "bodymade" calls) (3, 1, 1) "counted"
              Expect.stringContains asked[2] "Bram attacks Mira" "the attack question reads a plain intent"
              Expect.isFalse (asked[2].Contains "strikes Mira with his longsword") "not the order's own"
          }

          testTask "a hero named beside the player's own I is not asked, and a shouted threat is not read (#558)" {
              let! (struck: PlannedAction), _, (asked: string list) =
                  orderOf "I kick Mira in the knee while Bram swings at her." []

              Expect.equal (struck.Kind, asked) (Attack(mira, Some longsword), []) "the kick is the player's own"

              for input in [ "I kick Mira in the knee."; "I, Bram, kick Mira in the knee." ] do
                  let! (struck: PlannedAction), _, _ = orderOf input [ "BODY"; "BODY"; answered "UNARMED" ]
                  Expect.equal struck.Kind (Attack(mira, None)) input

              let! _, _, (asked: string list) =
                  orderOf "Bram shouts \"I will break you with my bare hands!\" and charges Mira." [ "OPEN" ]

              Expect.isFalse (asked[0].Contains "bare hands") "the threat"
          }

          testTask "several armed orders: the line is asked once, and each hero only when it says so (#558)" {
              let miras: PlannedAction =
                  { Actor = mira
                    Intent = "Mira attacks Bram"
                    Kind = Attack(CharacterId "bram", Some(ItemId "mira-shortsword")) }

              let ask (input: string) replies =
                  task {
                      let server = new Server(replies)
                      let engine = Shared.create (new HttpClient(server)) Llm.defaults

                      let! struck, _ =
                          SideQuestions.askBodies
                              engine
                              world
                              input
                              [ blow (Some longsword); miras ]
                              CancellationToken.None

                      return struck |> List.map _.Kind, server.Asked.Length
                  }

              let asWritten = [ Attack(mira, Some longsword); miras.Kind ]
              let! (kinds: ActionKind list), (asked: int) = ask "We keep fighting." [ "OPEN" ]
              Expect.equal (kinds, asked) (asWritten, 1) "one call"
              let! (kinds: ActionKind list), (asked: int) = ask "We keep fighting." [ "" ]
              Expect.equal (kinds, asked) (asWritten, 1) "no odds"

              let! (kinds: ActionKind list), (asked: int) =
                  ask "Bram kicks, Mira stabs." [ "BODY"; "BODY"; "BODY"; answered "UNARMED"; "OPEN" ]

              Expect.equal (kinds, asked) ([ Attack(mira, None); miras.Kind ], 5) "Bram alone"
          }

          testTask "a contest is a plain blow when the words say so in both orders (#613)" {
              // Mira is out of the party here.
              let apart =
                  { Evolve.fold world [ AttitudeChanged(mira, Hostile) ] with
                      Party = [ CharacterId "bram" ] }

              let written =
                  { blow None with
                      Intent = "Bram kicks Mira in the shin"
                      Kind = Contest(SkillCheck Athletics, mira, SkillCheck Athletics) }

              for replies, expected in
                  [ [ "BODY"; "BODY"; "STRIKE" ], Attack(mira, None)
                    [ "BODY"; "BODY"; "" ], Attack(mira, None)
                    [ "BODY"; "BODY"; "NOT"; "NOT" ], written.Kind
                    [ "BODY"; "OTHER" ], written.Kind
                    [ "OTHER" ], written.Kind
                    [ "" ], written.Kind ] do
                  let server = new Server(replies)
                  let engine = Shared.create (new HttpClient(server)) Llm.defaults

                  let! (struck: PlannedAction list), calls =
                      SideQuestions.askKicks engine apart "Bram kicks Mira." [ written ] CancellationToken.None

                  Expect.equal (List.exactlyOne struck).Kind expected $"{replies}"

                  Expect.equal
                      (server.Asked.Length, count "kickmade" calls)
                      (replies.Length, (if expected.IsAttack then 1 else 0))
                      $"{replies}: counted"
          }

          testTask "a spell that the words name is added only on a clear yes in both orders (#614)" {
              let marked =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              (CharacterId "bram")
                              (Option.map (fun hero ->
                                  { hero with
                                      Class = Some "cleric"
                                      Spells = Some(Set.ofList [ "shield-of-faith" ])
                                      Resources =
                                          hero.Resources.Add(
                                              Spellcasting.slotPool 1,
                                              { Current = 1
                                                Max = 1
                                                Recharge = OnLongRest }
                                          ) })) }

              let words = "Bram casts shield of faith and hits Mira."

              for replies, isAdded in [ [ "YES"; "YES" ], true; [ "YES"; "NO" ], false; [ "NO" ], false; [ "" ], false ] do
                  let server = new Server(replies)
                  let engine = Shared.create (new HttpClient(server)) Llm.defaults

                  let! (orders: PlannedAction list), calls =
                      SideQuestions.askBeside engine marked words [ blow (Some longsword) ] CancellationToken.None

                  Expect.equal orders.Length (if isAdded then 2 else 1) $"{replies}"

                  Expect.equal
                      (server.Asked.Length, count "useadded" calls)
                      (replies.Length, (if isAdded then 1 else 0))
                      $"{replies}"
          }

          testTask "a power that the Interpreter gave is taken away only on a clear no in both orders (#614)" {
              let rage =
                  { blow None with
                      Kind = UseFeature(FeatureId "rage", None) }

              for replies, isLeft in [ [ "NO"; "NO" ], false; [ "NO"; "YES" ], true; [ "YES" ], true; [ "" ], true ] do
                  let server = new Server(replies)
                  let engine = Shared.create (new HttpClient(server)) Llm.defaults
                  let words = "The storm rages and Bram hits Mira."

                  let! (orders: PlannedAction list), _ =
                      SideQuestions.askBeside engine world words [ rage; blow (Some longsword) ] CancellationToken.None

                  Expect.equal orders.Length (if isLeft then 2 else 1) $"{replies}"
                  Expect.equal server.Asked.Length replies.Length $"{replies}: asked"
          }

          testTask "in any doubt a later round's order stands (#558)" {
              for replies in
                  [ [ "OPEN" ]
                    [ "" ]
                    [ "BODY"; "OPEN" ]
                    [ "BODY"; "BODY"; answered "bram-longsword" ]
                    [ "BODY"; "BODY"; answered "IMPROVISED" ]
                    [ "BODY"
                      "BODY"
                      Json.serialize
                          {| Target = "old-tam"
                             Weapon = "UNARMED" |} ]
                    [ "BODY"; "BODY"; "no answer"; "no answer" ] ] do
                  let! (struck: PlannedAction), calls, (asked: string list) = order replies
                  Expect.equal struck.Kind (Attack(mira, Some longsword)) $"{replies}"
                  Expect.equal (asked.Length, count "bodymade" calls) (replies.Length, 0) $"{replies}: counted"
          } ]
