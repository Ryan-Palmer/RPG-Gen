/// Whom a fight's orders may be at beside the foes who fight (docs/design/right-target.md, "The rest of the list"): prisoners,
/// friends in a burst, a friend of a foe's name.
module RPGGen.Engine.Tests.FightLeftTests

open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private bram, private mira = CharacterId "bram", CharacterId "mira"

let private thug, private kael, private tam =
    CharacterId "thug", CharacterId "kael-dorn", CharacterId "old-tam"

let private opening =
    Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A") |> Evolve.fold Evolve.empty

let private person (id: CharacterId) name attitude =
    CharacterCreated
        { opening.Characters[mira] with
            Id = id
            Name = name
            Kind = NonPlayer
            Attitude = attitude
            Concept = "somebody"
            Description = "somebody"
            Visual = "somebody"
            Equipped = Set.empty }

/// Bram and Mira against a Thug, with Kael Dorn tied up beside them and Old Tam looking on.
let private world, private fight =
    let one id side zone =
        { Id = id
          Side = side
          Initiative = 10
          Zone = zone }

    let fight =
        { Round = 1
          Order = [ one bram PartySide None; one mira PartySide None; one thug FoeSide (Some Close) ]
          Timers = []
          StartedOnPage = 1
          Fled = None
          Edges = None }

    let made =
        Evolve.fold
            opening
            [ person thug "Thug" Hostile
              person kael "Kael Dorn" Indifferent
              person tam "Old Tam" Friendly
              BoundSet(kael, true)
              SpellsSet(bram, Set [ "burning-hands" ])
              FightBegan fight ]

    { made with
        Characters =
            made.Characters
                .Change(kael, Option.map (fun one -> { one with Attitude = Indifferent }))
                .Change(
                    tam,
                    Option.map (fun one ->
                        { one with
                            Location = made.PartyLocation })
                ) },
    fight

let private act intent kind : PlannedAction =
    { Actor = bram
      Intent = intent
      Kind = kind }

let private view = Interpret.view world []

let private targets input =
    let ids, _, _ = Interpret.ordersRequest world fight view input
    ids.Targets

let private check input order = (Interpret.orderChecks world view input [ order ]).Head.Kind

/// The orders call's answer, then its checks and questions; the "yielded" question answers `word`.
let private read input word (order: string) =
    task {
        let server = new BlowTests.Server("NOBODY", "UNARMED", "SOMEONE", word, "Kael Dorn")

        let engine =
            { Shared.create (new System.Net.Http.HttpClient(server)) Llm.defaults with
                Orders = DrawnInTests.agent "orders" order }

        let! (result: Result<PlannedAction list * InterpreterTrace option, string>), _, _ =
            Interpret.interpretOrders engine world fight view input CancellationToken.None

        let actions, _ = Expect.wantOk result "read"
        return actions |> List.filter (fun action -> action.Actor = bram) |> List.head, server.Asked
    }

let private blowAtKael =
    """{"Orders":[{"Actor":"bram","Intent":"Bram strikes at the man","Kind":{"Attack":{"target":"kael-dorn"}}}]}"""

[<Tests>]
let tests =
    testList
        "whom a fight's orders may be at"
        [ test "the orders offer a prisoner when the player's words mean one, and only then" {
              for input in
                  [ "Bram cuts the prisoner's throat."
                    "Bram cuts Kael's throat."
                    "bram cuts the throat of kael"
                    "Bram strikes the man he tied up." ] do
                  Expect.equal (targets input) [ "thug"; "kael-dorn" ] input

              for input in [ "Bram strikes the thug."; "Bram strikes him down."; "We fight on." ] do
                  Expect.equal (targets input) [ "thug" ] input
          }

          test "a blow at somebody who is here is not refused as at nobody" {
              let blow = Attack(kael, None)
              Expect.equal (check "Bram cuts Kael's throat." (act "Bram cuts Kael's throat" blow)) blow "the prisoner"

              // The answer aims at the thug all the same: the reason must be true.
              for input, name in [ "Bram cuts Kael's throat.", "Kael Dorn"; "Bram strikes Old Tam.", "Old Tam" ] do
                  match check input (act input (Attack(thug, None))) with
                  | Impossible reason ->
                      Expect.stringContains reason name input
                      Expect.isFalse (reason.Contains "there is no") reason
                      Expect.isTrue (Targets.isNobodyHere reason) "the page is told that no blow lands"
                  | other -> failtest $"%A{other}"
          }

          testTask "an order at a prisoner whom the words do not name is asked about" {
              for word, isBlow in [ "YES", true; "NO", false ] do
                  let! (action: PlannedAction, asked: string list) =
                      read "Bram cuts the prisoner's throat." word blowAtKael

                  Expect.contains asked "yielded" word
                  Expect.equal action.Kind.IsAttack isBlow $"{word}: %A{action}"
          }

          testTask "a prisoner named by the player is struck, and the round plays it" {
              let! (action: PlannedAction, asked: string list) = read "Bram cuts Kael's throat." "NO" blowAtKael
              Expect.isFalse (List.contains "yielded" asked) "no question"

              let play =
                  Combat.playRoundWith None 3UL 2 world [] [] [ action ]
                  |> Option.defaultWith (fun () -> failwith "no fight")

              Expect.isTrue
                  (play.Outcome.Rolls
                   |> List.exists (function
                       | Attacked(who, target, _, _, _, _, _, _) -> who = bram && target = kael
                       | _ -> false))
                  $"%A{play.Outcome.Rolls}"

              Expect.isFalse (play.Outcome.Events |> List.exists _.IsFightEnded) "the thug fights on"

              // Hit and not dead, the prisoner is Hostile again, and can be struck again.
              let hurt =
                  { world with
                      Characters =
                          world.Characters.Change(kael, Option.map (fun one -> { one with Attitude = Hostile })) }

              let ids, _, _ = Interpret.ordersRequest hurt fight (Interpret.view hurt []) "Bram cuts Kael's throat."

              Expect.contains ids.Targets "kael-dorn" "a second blow"
          }

          test "a burst leaves out a friend whom the player does not aim it at" {
              let cast ids = Cast(SpellId "burning-hands", ids)
              let intent = "Bram casts Burning Hands at Thug and Old Tam"

              for input in
                  [ "Bram casts burning hands at the thug."
                    "Bram casts burning hands at the thug beside Old Tam."
                    "Bram casts burning hands at the thug before he reaches Old Tam."
                    "Bram casts burning hands at the thug and Mira strikes." ] do
                  Expect.equal (check input (act intent (cast [ thug; tam; mira ]))) (cast [ thug ]) input

              for input in
                  [ "Bram casts burning hands at the thug and Old Tam."
                    "Bram casts burning hands at the thug, even if it burns Tam." ] do
                  Expect.equal (check input (act intent (cast [ thug; tam ]))) (cast [ thug; tam ]) input
          }

          test "a burst at the guards strikes every guard in the answer" {
              let guards =
                  { world with
                      Characters =
                          world.Characters
                              .Change(tam, Option.map (fun one -> { one with Name = "Harbour Guard" }))
                              .Change(thug, Option.map (fun one -> { one with Name = "Gate Guard" })) }

              let cast = Cast(SpellId "burning-hands", [ thug; tam ])
              let order = act "Bram casts Burning Hands at the guards" cast

              Expect.equal
                  (RightTarget.settle guards [] "Bram casts burning hands at the guards." [ order ]).Head.Kind
                  cast
                  "both"
          }

          test "a blow at a friend of a foe's name stays, when the words say the friend" {
              let named =
                  { world with
                      Characters = world.Characters.Change(tam, Option.map (fun one -> { one with Name = "Thug" })) }

              let at input =
                  (RightTarget.settle named [] input [ act "Bram strikes Thug" (Attack(tam, None)) ]).Head.Kind

              Expect.equal (at "Bram strikes the friendly thug.") (Attack(tam, None)) "said so"
              Expect.equal (at "Bram strikes the thug.") (Attack(thug, None)) "the foe"
          }

          testTask "a Flurry of Blows at one who is beaten is asked about too" {
              let action = act "Bram strikes with a flurry" (UseFeature(FeatureId "flurry-of-blows", Some kael))

              for word, isKept in [ "YES", true; "NO", false ] do
                  let server = new BlowTests.Server("NOBODY", "UNARMED", "SOMEONE", word, "Kael Dorn")
                  let engine = Shared.create (new System.Net.Http.HttpClient(server)) Llm.defaults

                  let! (settled: PlannedAction, _: Llm.CallRecord list) =
                      SideQuestions.askAtSpent engine world "Bram lets fly a flurry." action CancellationToken.None

                  Expect.equal settled.Kind.IsUseFeature isKept word
          }

          test "a first name in small letters names somebody, a kind of creature does not" {
              let named name =
                  { world.Characters[kael] with
                      Name = name }

              for input in [ "bram stabs kael"; "Bram strikes kael down."; "bram cuts the throat of kael" ] do
                  Expect.isTrue (RightTarget.givesName input (named "Kael Dorn")) input

              for input, name in
                  [ "Bram defends the boy.", "Lost Boy"
                    "Bram strikes the nearest gull.", "The Gulls"
                    "Bram pushes back against the shadow.", "Broken-Back"
                    "The scavengers have seen Bram.", "Dockside Scavengers"
                    "Bram opens the water-stained ledger.", "Stained Doublet"
                    "Bram watches for more crabs.", "Black Crabs"
                    "Bram will strike him.", "Will Harrow"
                    "Bram strikes the last wrecker.", "Young Wrecker" ] do
                  Expect.isFalse (RightTarget.givesName input (named name)) input
          } ]
