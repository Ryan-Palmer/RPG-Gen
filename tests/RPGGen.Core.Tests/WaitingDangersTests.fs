/// A danger that neither comes nor goes (#383, docs/design/waiting-dangers.md): when it is asked about, what each ending
/// does, and what stays in the notebook, on the fixture story with its wolf.
module RPGGen.Core.Tests.WaitingDangersTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private wolfId = CharacterId "wolf"
let private hero = world.Party.Head

let private page number : Page =
    { NotebookTests.blank with
        Number = number
        Narration = $"Page {number}." }

let private pages = [ page 0; page 1; page 2 ]

let private act: PlannedAction =
    { Actor = hero
      Intent = "listens at the cave"
      Kind = Attack(wolfId, None) }

let private asked pages world rolls = WaitingDangers.asked pages world [ act ] rolls |> List.length

let private hound: NewCharacter =
    { Name = "Grey Hound"
      Pronouns = None
      Concept = "a lean hound"
      Visual = "a grey hound"
      Description = "It growls."
      StatBlock = Some "wolf"
      Attitude = Hostile
      Place = Place "ledge-cave"
      Carrying = [] }

let private answer ending ops : Resolution =
    { Ending = Some ending
      Beat = "They listen."
      Reply = None
      Time = Moments 5
      Ops = ops
      Illustration = { Shot = ""; Mood = "" }
      Summary = "They listened." }

let private kept how =
    { On = 2
      Place = world.PartyLocation
      How = how
      What = "It stays below." }

[<Tests>]
let tests =
    testList
        "waiting dangers (#383)"
        [ test "asked only about an act that came out, off a fight, and not again at once" {
              Expect.equal (asked pages world [ Unrolled hero ]) 1 "no roll needed"

              Expect.equal
                  (asked pages world [ Refused(hero, AttackChoice.nobodyReason "a swing") ])
                  1
                  "a blow at nobody"

              Expect.equal (asked pages world [ Refused(hero, "you cannot") ]) 0 "refused"
              Expect.equal (asked pages world []) 0 "no dice, nothing came out"
              Expect.equal (asked [ page 0 ] world [ Unrolled hero ]) 0 "only one page so far"

              let fought = [ page 0; { page 1 with Round = Some 1 }; page 2 ]
              Expect.equal (asked fought world [ Unrolled hero ]) 0 "a fight lately"

              let settledOn number =
                  Evolve.fold
                      world
                      [ DangerSettled
                            { kept SettledHow.Waiting with
                                On = number } ]

              Expect.equal (asked pages (settledOn 1) [ Unrolled hero ]) 0 "settled on one of the two pages"
              Expect.equal (asked pages (settledOn 0) [ Unrolled hero ]) 1 "settled before them"
          }

          test "code makes whoever comes out, here, once, and hurts no hero" {
              let hurt = Damage(hero, "the dark", Nuisance, Piercing)

              let done' =
                  WaitingDangers.carriedOut
                      world
                      (answer (InTheOpen(hound, "A grey hound steps out.")) [ CreateCharacter hound; hurt ])

              Expect.equal done'.Ops [ CreateCharacter { hound with Place = Place "here" } ] "one hound, no harm"
              Expect.stringContains done'.Beat "A grey hound steps out." "in the beat"
              Expect.stringContains done'.Summary "A grey hound steps out." "in the summary"
          }

          test "an answer with no ending is left alone" {
              let plain =
                  { answer (Waits "") [] with
                      Ending = None }

              Expect.equal (WaitingDangers.carriedOut world plain) plain "unchanged"
          }

          test "one the rules did not let in still waits; one who came out is shown" {
              let how events =
                  WaitingDangers.settled 3 world events (InTheOpen(hound, "A hound."))
                  |> List.pick (function
                      | DangerSettled settled -> Some settled.How
                      | _ -> None)

              Expect.equal (how []) SettledHow.Waiting "refused"

              let made =
                  { world.Characters[wolfId] with
                      Id = CharacterId "hound"
                      Location = world.PartyLocation }

              Expect.equal (how [ CharacterCreated made ]) SettledHow.Shown "made here"
          }

          test "a known foe is not made twice, and goes when the danger goes" {
              let foe =
                  Evolve.fold world [ AttitudeChanged(wolfId, Hostile); CharacterMoved(wolfId, world.PartyLocation) ]

              Expect.equal (WaitingDangers.withheld foe) [ "InTheOpen" ] "nobody new"

              let gone = Evolve.fold foe (WaitingDangers.settled 3 foe [] (Gone "It ran."))
              Expect.notEqual gone.Characters[wolfId].Location foe.PartyLocation "it left"
              Expect.isFalse (Dangers.mayThreaten gone.Characters[wolfId]) "for good"
              Expect.equal (gone.Notebook.Settled |> Option.map _.How) (Some SettledHow.Left) "kept"
          }

          test "a page that settles a danger closes the scene" {
              let notebook =
                  { DmNotebook.Empty with
                      Scene =
                          Some
                              { Question = "What is below?"
                                Endings = []
                                Began = 0 } }

              let after events =
                  Notebook.advance
                      [ { NotebookTests.blank with
                            Events = setupEvents
                            Plotted = Some notebook }
                        { page 1 with Events = events } ]
                      Notebook.noAnswers

              Expect.isSome (after []).Scene "it runs on"

              let closed = after [ DangerSettled { kept SettledHow.Waiting with On = 1 } ]
              Expect.isNone closed.Scene "closed"
              Expect.equal closed.Pending [ SceneOver "What is below?" ] "and said to be over"
          } ]
