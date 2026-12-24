/// The cast question (#333, docs/design/plain-casts.md) with a fake server: when it is asked, and what its answers do.
module RPGGen.Engine.Tests.CastQuestionTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Replies in turn; one that is empty fails the call.
type private Server(replies: string list) =
    inherit HttpMessageHandler()
    let left = ConcurrentQueue<string>(replies)
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            bodies.Enqueue body

            let content =
                match left.TryDequeue() with
                | true, reply -> reply
                | _ -> failwith "more calls than replies"

            let reply =
                Json.serialize
                    {| id = "cast"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private bram = CharacterId "bram"

/// Compass Bay with a Bram who knows Cure Wounds and Light.
let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty
    |> fun world -> Evolve.fold world [ SpellsSet(bram, Set [ "cure-wounds"; "light"; "speak-with-animals" ]) ]

let private does intent : PlannedAction =
    { Actor = bram
      Intent = intent
      Kind = NoRoll "easy" }

let private yes (targets: string list) =
    Json.serialize
        {| Answer = "OnPeople"
           People = targets |}

let private says answer =
    Json.serialize
        {| Answer = answer
           People = [ "NOBODY" ] |}

let private no = says "OtherDeed"

let private ask input (actions: PlannedAction list) replies =
    task {
        let server = new Server(replies)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults
        let! settled, calls = SideQuestions.askCasts engine world "" input actions CancellationToken.None
        let count agent = calls |> List.filter (fun call -> call.Agent = agent) |> List.length
        return settled |> List.map _.Kind, (count "caster", count "spellasked", count "spellmade"), server.Bodies
    }

let private cure = Cast(SpellId "cure-wounds", [ CharacterId "mira" ])
let private words = "Bram kneels and casts cure wounds on Mira."

[<Tests>]
let tests =
    testList
        "the cast question (#333)"
        [ testTask "both orders say it is a cast: the act becomes the cast" {
              let! (kinds: ActionKind list), counts, (bodies: string list) =
                  ask words [ does "Bram kneels by Mira" ] [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal kinds [ cure ] "the cast"
              Expect.equal counts (2, 1, 1) "two calls, asked once, one cast"
              Expect.notEqual bodies[0] bodies[1] "the second in the other order"
          }

          testTask "a spell on the caster alone is cast, whoever the words speak to (#404)" {
              let talk = Cast(SpellId "speak-with-animals", [])

              for replies, expected in
                  [ [ says "OnAbsent"; yes [ "mira" ] ], talk; [ says "OnThing"; says "OnlyNamed" ], NoRoll "easy" ] do
                  let! (kinds: ActionKind list), _, (_: string list) =
                      ask "Bram casts speak with animals and asks the gulls." [ does "Bram asks the gulls" ] replies

                  Expect.equal kinds [ expected ] $"%A{replies}"
          }

          testTask "either order says no, they name different people, or a call fails: the act stays" {
              for replies in
                  [ [ yes [ "mira" ]; no ]
                    [ no ]
                    [ yes [ "mira" ]; yes [ "bram" ] ]
                    [ yes [ "mira" ]; says "OnThing" ]
                    [ yes [ "NOBODY" ] ]
                    [ says "OnAbsent" ]
                    [ says "OnlyNamed" ]
                    [ "" ]
                    [ yes [ "mira" ]; "" ] ] do
                  let! (kinds: ActionKind list), counts, (_: string list) = ask words [ does "Bram kneels" ] replies
                  Expect.equal kinds [ NoRoll "easy" ] $"as it was: %A{replies}"
                  Expect.equal counts (replies.Length, 1, 0) $"asked, nothing changed: %A{replies}"
          }

          testTask "a thing or a place is a cast on nobody; of two acts, the one that says yes is the cast" {
              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask
                      "Bram casts light on his shield."
                      [ does "Bram lights his shield"; does "Bram looks about" ]
                      [ says "OnThing"; says "OnThing"; no ]

              Expect.equal kinds [ Cast(SpellId "light", []); NoRoll "easy" ] "the first is the cast"
              Expect.equal counts (3, 2, 1) "both asked"

              let acts = [ does "Bram looks about"; does "Bram lights his shield" ]
              let twice = [ says "OnThing"; says "OnThing" ]
              let! (kinds: ActionKind list), counts, (_: string list) = ask "Bram casts light." acts (no :: twice)
              Expect.equal kinds [ NoRoll "easy"; Cast(SpellId "light", []) ] "the second is the cast"
              Expect.equal counts (3, 2, 1) "both asked"

              let! (kinds: ActionKind list), counts, (_: string list) = ask "Bram casts light." acts (twice @ twice)
              Expect.equal kinds [ NoRoll "easy"; NoRoll "easy" ] "two say yes: neither"
              Expect.equal counts (4, 2, 0) "both asked, nothing changed"
          }

          testTask "an act with its own roll is not asked about, so it cannot take the cast" {
              let listens =
                  { does "Bram listens at the door" with
                      Kind = Check("listening", SkillCheck Perception, Easy, Normal, None) }

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask
                      "After casting light, Bram listens at the door."
                      [ listens; does "Bram glows" ]
                      [ says "OnThing"; says "OnThing" ]

              Expect.equal kinds [ listens.Kind; Cast(SpellId "light", []) ] "the roll is kept"
              Expect.equal counts (2, 1, 1) "one act asked"
          }

          testTask "no spell of his in the words, or a cast already read: no call" {
              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask "Bram casts bless on Mira." [ does "Bram prays" ] []

              Expect.equal (kinds, counts) ([ NoRoll "easy" ], (0, 0, 0)) "he does not know Bless"

              let read =
                  { does "Bram heals her" with
                      Kind = cure }

              let! (kinds: ActionKind list), counts, (_: string list) = ask words [ does "Bram kneels"; read ] []
              Expect.equal (kinds, counts) ([ NoRoll "easy"; cure ], (0, 0, 0)) "the Interpreter's own cast"
          } ]
