/// Somebody the party has tied up (docs/design/bound.md): what the state does, who is asked about, and what an answer makes.
module RPGGen.Core.Tests.BoundTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private rook = CharacterId "rook"
let private tam = CharacterId "old-tam"
let private foot = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private heroes = [ CharacterId "mira"; CharacterId "bram" ]

/// A bandit whom the party has beaten, and who has yielded.
let private beaten =
    let made, _ = apply world [ npcAs (Some Pronouns.He) "Rook" (Some "bandit") ]
    Evolve.fold made [ FoesPaid [ rook ] ]

let private bound = Evolve.fold beaten [ BoundSet(rook, true) ]
let private person (world: World) = world.Characters[rook]
let private passing hours = TimeAdvanced(hours * 60)

let private answered ops = Decide.applyInOrder (ctx [ 10; 10 ]) bound ops

let private asked (world: World) played said ops = Prisoners.asked world world played said said ops |> List.map _.Id

[<Tests>]
let tests =
    testList
        "somebody the party has tied up"
        [ test "the ropes have no clock, and end with the condition" {
              Expect.isTrue (World.isBound bound (person bound)) "tied up"
              let later = Evolve.fold bound (Clock.advanceTime bound (24 * 60))
              Expect.isTrue (World.isBound later (person later)) "a day later still"
              let freed, _ = apply bound [ RemoveCondition(rook, Restrained) ]
              Expect.isFalse (freed.Bound.ContainsKey rook) "the state goes with it"
              let loose = Evolve.fold bound [ BoundSet(rook, false) ]
              Expect.isFalse ((person loose).Conditions.ContainsKey Restrained) "and the condition with the state"
          }

          test "a net that the answer throws on them gives the ropes no clock" {
              let events = Clock.addCondition bound (person bound) Restrained (Some 10)
              let after = Evolve.fold bound events
              Expect.equal ((person after).Conditions[Restrained]) None "no clock"
          }

          test "they turn on nobody and walk nowhere, and no repair is asked" {
              for op in [ SetAttitude(rook, Hostile); MoveCharacter(rook, Place "ledge-cave") ] do
                  let applied = answered [ op ]
                  Expect.isEmpty applied.Events "nothing happens"
                  Expect.isEmpty applied.Rejected "and nothing is repaired"
                  Expect.hasLength applied.Idle 1 "left out"
          }

          test "they go where the party goes, whoever moves them" {
              let goes = MoveParty cave

              for ops in
                  [ [ goes ]
                    [ goes; MoveCharacter(rook, Place "ledge-cave") ]
                    [ MoveCharacter(rook, Place "ledge-cave"); goes ] ] do
                  let applied = answered ops
                  Expect.isEmpty applied.Rejected "taken"
                  Expect.equal (person applied.World).Location cave "with the party"
                  Expect.isTrue (World.isBound applied.World (person applied.World)) "still tied up"
          }

          test "the end of the spell that held them first leaves the ropes on" {
              let hold = { Bearer = rook; Effect = Restrained }

              let spell =
                  { Spell = "entangle"
                    Until = None
                    EndsAfterRound = None
                    Holds = [ hold ] }

              let held =
                  { beaten with
                      Characters =
                          beaten.Characters.Add(
                              heroes.Head,
                              { mira' beaten with
                                  Concentration = Some spell }
                          ) }

              let after = Evolve.fold held [ BoundSet(rook, true) ]
              Expect.isEmpty (mira' after).Concentration.Value.Holds "the spell holds nobody"
          }

          test "told to wait they stay" {
              let waiting = Evolve.fold bound [ WaitSet(rook, Some foot) ]
              let after, _ = apply waiting [ MoveParty cave ]
              Expect.equal (person after).Location foot "left behind"
              Expect.isTrue (World.isBound after (person after)) "still tied up"
          }

          test "they do not join, and their belongings are for the taking" {
              Expect.contains (Companions.askProblems bound (person bound)) "Rook is tied up" "not asked to join"

              let snatch =
                  { Actor = heroes.Head
                    Intent = "take his scimitar"
                    Kind = Contest(SkillCheck SleightOfHand, rook, SkillCheck Perception) }

              Expect.isTrue (Mechanics.isDisarming bound snatch) "no roll"

              Expect.isTrue
                  (Mechanics.isDisarming
                      bound
                      { snatch with
                          Intent = "take everything he carries" })
                  "nor for all of it"
          }

          testList
              "left alone"
              [ let left = Evolve.fold bound [ WaitSet(rook, Some foot); PartyMoved(cave, heroes) ]

                let back hours (world: World) =
                    let later = Evolve.fold world [ passing hours ]
                    let events = Escorted.moves [] later foot
                    later, events, Evolve.fold later events

                /// Another way out of the cliff foot than the one the party comes back by.
                let withWay world =
                    let made =
                        LocationCreated
                            { world.Locations[cave] with
                                Id = LocationId "dunes"
                                Name = "The Dunes"
                                Exits = [] }

                    let way =
                        ExitAdded(
                            foot,
                            { To = LocationId "dunes"
                              Label = "along the shore"
                              Tags = Set.empty }
                        )

                    Evolve.fold world [ made; way ]

                test "for an hour they are still there" {
                    let _, _, after = back 1 (withWay left)
                    Expect.equal (person after).Location foot "there"
                    Expect.isTrue (World.isBound after (person after)) "tied up"
                }

                test "for eight hours they are gone, and the page says so" {
                    let before, events, after = back 8 (withWay left)
                    Expect.equal (person after).Location (LocationId "dunes") "by the other way"
                    Expect.isFalse (World.isBound after (person after)) "free"

                    Expect.equal
                        (Prisoners.goneTold before events)
                        [ "Rook is gone from Cliff Foot, where the party left them tied up: only the cut ropes lie there." ]
                        "told"
                }

                test "with no other way to go they are still there" {
                    let before, events, after = back 48 left
                    Expect.isTrue (World.isBound after (person after)) "tied up"
                    Expect.isEmpty (Prisoners.goneTold before events) "nothing to tell"
                }

                test "the time counts from when the party left, not from the ropes" {
                    let long =
                        Evolve.fold (withWay bound) [ passing 20; WaitSet(rook, Some foot); PartyMoved(cave, heroes) ]

                    let _, _, after = back 1 long
                    Expect.isTrue (World.isBound after (person after)) "an hour alone"
                } ]

          testList
              "who is asked about"
              [ test "one who is beaten, named or the only one meant" {
                    Expect.equal (asked beaten [] "We tie Rook up." []) [ rook ] "named"
                    Expect.equal (asked beaten [] "We tie him up." []) [ rook ] "nobody else can be meant"
                }

                test "nobody on a page that does not speak of them" {
                    Expect.isEmpty (asked beaten [] "We sing." []) "beaten"
                    Expect.isEmpty (asked bound [] "We sing." []) "a prisoner"
                    Expect.equal (asked bound [] "We walk on." [ MoveParty cave ]) [ rook ] "but when the party goes"
                }

                test "nobody who stands free, and nobody in a fight" {
                    Expect.isEmpty (asked world [] "We tie Old Tam up." []) "not at the party's mercy"
                    let hostile = Evolve.fold beaten [ AttitudeChanged(rook, Hostile) ]
                    Expect.isEmpty (asked hostile [] "We tie Rook up." []) "on his feet again and hostile"
                }

                test "one whom a hero has just mastered, and not after a lost roll" {
                    let kind = Contest(SkillCheck Athletics, tam, SkillCheck Athletics)

                    let action =
                        { Actor = heroes.Head
                          Intent = "tie the ferryman up"
                          Kind = kind }

                    let roll won = Contested(heroes.Head, Unchecked.defaultof<_>, tam, Unchecked.defaultof<_>, won)
                    Expect.equal (asked world [ action, [ roll true ] ] "tie him up" []) [ tam ] "won"
                    Expect.isEmpty (asked world [ action, [ roll false ] ] "tie him up" []) "lost"
                } ]

          testList
              "what an answer makes"
              [ let made before after state =
                    let events = Prisoners.events before after "We give him to Old Tam." rook state
                    Evolve.fold after events

                let gone, _ = apply bound [ MoveParty cave ]

                test "tied up, or not sure" {
                    let after = made beaten beaten (Some Prisoners.State.With)
                    Expect.isTrue (World.isBound after (person after)) "bound"
                    Expect.isEmpty (Prisoners.events beaten beaten "" rook None) "not sure: nothing"
                    Expect.isEmpty (Prisoners.events bound bound "" rook None) "not sure of a prisoner: one still"
                }

                test "one tied up on a page that then leaves comes along" {
                    let left, _ = apply beaten [ MoveParty cave ]
                    let after = made beaten left (Some Prisoners.State.With)
                    Expect.equal (person after).Location cave "with the party"
                }

                test "left, though the party's move took them along" {
                    let after = made bound gone (Some Prisoners.State.Left)
                    Expect.equal (person after).Location foot "back where they were"
                    Expect.isTrue (World.isBound after (person after)) "tied up"
                    Expect.equal (after.Waiting.TryFind rook) (Some foot) "until the party is back"
                }

                test "tied up and left on one page" {
                    let left, _ = apply beaten [ MoveParty cave ]
                    let after = made beaten left (Some Prisoners.State.Left)
                    Expect.equal (person after).Location foot "where they were tied"
                    Expect.isTrue (World.isBound after (person after)) "tied up"
                    Expect.equal (after.Waiting.TryFind rook) (Some foot) "waits"
                }

                test "taken along after waiting" {
                    let waiting = Evolve.fold bound [ WaitSet(rook, Some foot) ]
                    let left, _ = apply waiting [ MoveParty cave ]
                    let after = made waiting left (Some Prisoners.State.With)
                    Expect.equal (person after).Location cave "with the party"
                    Expect.isFalse (after.Waiting.ContainsKey rook) "waits no more"
                }

                test "the feet loosed only: still a prisoner" {
                    let loosed, _ = apply bound [ RemoveCondition(rook, Restrained) ]
                    let after = made bound loosed (Some Prisoners.State.With)
                    Expect.isTrue (World.isBound after (person after)) "bound again"
                }

                test "no tag holds one who is free" {
                    let tagged = Evolve.fold bound [ TagSet(EntityRef.Character rook, "tied-up") ]
                    let after = made tagged tagged (Some Prisoners.State.Free)
                    Expect.isFalse (Dangers.isHeld (person after)) "free"
                }

                test "freed on the page that leaves" {
                    let after = made bound gone (Some Prisoners.State.Free)
                    Expect.equal (person after).Location foot "where they were let go"
                    Expect.isFalse (World.isBound after (person after)) "free"
                }

                test "freed by the answer's own op already" {
                    let freed, _ = apply bound [ RemoveCondition(rook, Restrained) ]
                    Expect.isEmpty (Prisoners.events bound freed "" rook (Some Prisoners.State.Free)) "nothing more"
                }

                test "handed over where the party has come to, if somebody is there" {
                    let nobody = made bound gone (Some Prisoners.State.Handed)
                    Expect.equal (person nobody).Location foot "nobody there to take them"
                    let watched = Evolve.fold gone [ CharacterMoved(tam, cave) ]
                    let after = made bound watched (Some Prisoners.State.Handed)
                    Expect.equal (person after).Location cave "there"
                    Expect.isFalse (World.isBound after (person after)) "not the party's prisoner"
                    Expect.isTrue ((person after).Tags.Contains "prisoner") "somebody's still"
                } ]

          test "both orders must agree and be sure" {
              let odds pairs = Some(Map pairs)
              let listed = Prisoners.states false
              let order first = [ listed, odds [ "A", first; "C", 1.0 - first ] ]
              let turned first = [ List.rev listed, odds [ "C", first; "A", 1.0 - first ] ]
              Expect.equal (Prisoners.verdict (order 0.95 @ turned 0.95)) (Some Prisoners.State.With) "sure"
              Expect.isNone (Prisoners.verdict (order 0.95 @ turned 0.8)) "one is not"
              Expect.isNone (Prisoners.verdict (order 0.95 @ turned 0.02)) "they differ"
              Expect.isNone (Prisoners.verdict (order 0.95 @ [ listed, None ])) "no odds"
          } ]
