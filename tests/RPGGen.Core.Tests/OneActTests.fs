/// The blow that the player asked for beside a check that is only the way into it (#562).
module RPGGen.Core.Tests.OneActTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private check ability obstacle = Check("a try", ability, Difficulty.Easy, Normal, obstacle)

let private body = check (SkillCheck Acrobatics) None
let private medicine = check (SkillCheck Medicine) None
let private rises = act miraId "Mira scrambles to her feet and strikes the wolf" body

let private binds = act miraId "Mira presses on her wound and strikes the wolf" medicine

let private blow = act miraId "Mira strikes the wolf with her blade" (Attack(wolfId, None))

let private shouts =
    act miraId "Mira shouts a threat at the wolf and strikes" (NoRoll "\"Come on, then!\"")

let private give condition who (current: World) = Evolve.fold current [ ConditionAdded(who, condition, None) ]

let private fighting (current: World) =
    Evolve.fold
        current
        [ AttitudeChanged(wolfId, Hostile)
          FightBegan
              { Round = 2
                Order =
                  [ { Id = miraId
                      Side = PartySide
                      Initiative = 15
                      Zone = None }
                    { Id = wolfId
                      Side = FoeSide
                      Initiative = 10
                      Zone = Some Close } ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private keeps current orders reason = Expect.equal (OneAct.keepBlows current orders) orders reason

[<Tests>]
let tests =
    testList
        "the blow is the act (#562)"
        [ test "a footing or a wound seen to gives way to the blow it leads into" {
              Expect.equal (OneAct.keepBlows world [ rises; blow ]) [ blow ] "getting up"
              Expect.equal (OneAct.keepBlows world [ binds; blow ]) [ blow ] "her own wound"

              let other = act bramId "Bram watches" (check (SkillCheck Perception) None)
              Expect.equal (OneAct.keepBlows world [ rises; other; blow ]) [ other; blow ] "Bram keeps his act"
          }

          test "an act of its own stays" {
              keeps world [ rises ] "no blow beside it"
              keeps world [ blow; rises ] "the blow comes first already"
              keeps world [ act miraId "Mira leaps onto the cart" body; blow ] "a deed with no blow in its words"

              keeps
                  world
                  [ act miraId "Mira steadies herself and prepares to strike with her blade" body; blow ]
                  "she only gets ready"

              keeps
                  world
                  [ act miraId "Mira finds her balance and backs away with her shield up" body; blow ]
                  "a small word is no blow"

              keeps world [ act miraId "Mira dodges the claws and the wolf" body; blow ] "no verb after the and"

              keeps
                  world
                  [ act miraId "Mira backs away from the wolf and circles the wolf" body; blow ]
                  "the foe's name is no blow"

              keeps
                  world
                  [ { rises with
                        Kind = check (SkillCheck Perception) None }
                    blow ]
                  "a look"

              keeps
                  world
                  [ { rises with
                        Kind = check (SkillCheck Acrobatics) (Some(ObstacleId "wolf")) }
                    blow ]
                  "a try against somebody"

              keeps
                  world
                  [ { rises with
                        Kind = Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics) }
                    blow ]
                  "a shove"

              keeps world [ rises; { blow with Actor = bramId } ] "another hero's blow"
          }

          test "the state can ask for the check, or leave nobody to strike" {
              keeps (give Grappled miraId world) [ rises; blow ] "she is held"

              let dying =
                  Evolve.fold
                      world
                      (Harm.damage world.Characters[bramId] world.Characters[bramId].Hp.Current Slashing "a claw")

              if dying.Characters[bramId].Life = Down then
                  keeps dying [ binds; blow ] "Bram is dying"
              else
                  failtest "Bram should be dying"

              let gone =
                  { world with
                      Characters = world.Characters.Remove wolfId }

              keeps gone [ rises; blow ] "no wolf"
          }

          test "in a round a prone hero stands up and strikes" {
              let play =
                  Combat.playRoundWith None 11UL 5 (world |> give Prone miraId |> fighting) [] [] [ rises; blow ]
                  |> Option.defaultWith (fun () -> failtest "a round is played")

              let mine =
                  play.Outcome.Rolls
                  |> List.filter (function
                      | Attacked(who, _, _, _, _, _, _, _)
                      | Checked(who, _, _, _, _)
                      | Refused(who, _) -> who = miraId
                      | _ -> false)

              match mine with
              | [ Attacked _ ] -> ()
              | other -> failtestf "one attack, no check and no refusal: %A" other

              Expect.contains play.Outcome.Events (ConditionRemoved(miraId, Prone)) "she stood up"

              Expect.equal
                  (play.Orders |> List.filter (fun order -> order.Actor = miraId))
                  [ blow ]
                  "the page keeps the act that was played"
          } ]

let private keepsWords current orders reason = Expect.equal (OneAct.withoutTalk current orders) orders reason

[<Tests>]
let talkTests =
    testList
        "a few words take no turn"
        [ test "a shout gives way to the hero's own act after it" {
              Expect.equal (OneAct.withoutTalk world [ shouts; blow ]) [ blow ] "a blow"
              Expect.equal (OneAct.withoutTalk world [ shouts; shouts; blow ]) [ blow ] "two shouts"
              let guards = act miraId "Mira keeps her shield up" (Dodge "she only defends")
              Expect.equal (OneAct.withoutTalk world [ shouts; guards ]) [ guards ] "a guard"
              Expect.equal (OneAct.withoutTalk world [ shouts; rises ]) [ rises ] "a check"
          }

          test "talk that is the act stays the act" {
              keepsWords world [ shouts ] "words alone"
              let demands = act miraId "Mira orders the wolf to yield" (check (SkillCheck Intimidation) None)
              keepsWords world [ demands; blow ] "a demand with a roll"
              keepsWords world [ shouts; { blow with Actor = bramId } ] "another hero's blow"

              keepsWords
                  world
                  [ shouts
                    { shouts with
                        Intent = "Mira calls to Bram" } ]
                  "more words"

              keepsWords world [ shouts; act miraId "Mira throws fire" (Impossible "no such spell") ] "a forbidden act"
              keepsWords world [ blow; shouts ] "after the blow, as before"
              keepsWords world [ shouts; act miraId "Mira hits Bram" (Attack(bramId, None)) ] "a blow at a companion"
              keepsWords world [ shouts; act miraId "Mira sits down to rest" (TakeRest ShortRest) ] "a rest"
              let dead = Evolve.fold world [ LifeChanged(wolfId, Dead) ]
              keepsWords dead [ shouts; blow ] "nobody there to strike"
          }

          test "in the round the blow is struck, and nothing is refused" {
              let play = Combat.playRoundWith None 4UL 4 (fighting world) [] [] [ shouts; blow ]
              let rolls = play.Value.Outcome.Turns |> List.filter (fst >> (=) miraId) |> List.collect snd
              Expect.exists rolls _.IsAttacked "she strikes"
              Expect.isFalse (rolls |> List.exists _.IsRefused) "no order of hers is refused"
              Expect.contains play.Value.Orders shouts "the storyteller still reads the shout"

              let after = Combat.playRoundWith None 4UL 4 (fighting world) [] [] [ blow; shouts ]
              let rolls = after.Value.Outcome.Turns |> List.filter (fst >> (=) miraId) |> List.collect snd
              Expect.exists rolls _.IsRefused "words after the blow, as before"
          } ]
