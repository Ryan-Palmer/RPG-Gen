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
let private made', _ = apply world [ npcAs (Some Pronouns.He) "Rook" (Some "bandit") ]
let private beaten = Evolve.fold made' [ FoesPaid [ rook ] ]

let private bound = Evolve.fold beaten [ BoundSet(rook, true) ]
let private person (world: World) = world.Characters[rook]
let private passing hours = TimeAdvanced(hours * 60)

let private answered ops = Decide.applyInOrder (ctx [ 10; 10 ]) bound ops

let private asked (world: World) played said ops =
    Prisoners.asked world world world played said said ops |> List.map _.Id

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

          test "a blow at them starts no fight, unless an enemy stands by" {
              let blow =
                  { Actor = heroes[1]
                    Intent = "strike Rook"
                    Kind = Attack(rook, None) }

              let foes world = Combat.partyAttacks 1UL 1 world [ blow ] |> Combat.startingFoes world |> List.map fst
              Expect.isEmpty (foes bound) "he can only take it"
              Expect.equal (foes beaten) [ rook ] "free, he fights"
              let after = (Mechanics.run (Rng.fixedRolls [ 20; 4 ]) bound [ blow ]).World
              Expect.equal (person after).Attitude Indifferent "nor does he turn on them"
              Expect.isLessThan (person after).Hp.Current (person bound).Hp.Current "the blow lands"
              Expect.isEmpty (CastSpell.provoked bound (person bound)) "nor by a spell"

              let other, _ = apply bound [ npcAs (Some Pronouns.He) "Gorm" (Some "bandit") ]
              let watched = Evolve.fold other [ AttitudeChanged(CharacterId "gorm", Hostile) ]
              Expect.contains (foes watched) (CharacterId "gorm") "his friend does fight"
          }

          testList
              "to tie somebody at the party's mercy needs no roll"
              [ let act intent kind =
                    { Actor = heroes.Head
                      Intent = intent
                      Kind = kind }

                let hands against = Contest(SkillCheck SleightOfHand, against, SkillCheck Athletics)
                let settled world act = (Mechanics.settleTrivial world act).Kind.IsNoRoll

                /// Beaten and hurt, and he has yielded.
                let yielded =
                    Evolve.fold beaten [ Damaged(rook, 5, Slashing, "a blow", { (person beaten).Hp with Current = 4 }) ]

                test "beaten and yielded, whatever body's roll was asked for" {
                    let check = Check("a knot", SkillCheck SleightOfHand, Medium, Normal, None)

                    for kind in [ hands rook; Contest(SkillCheck Athletics, rook, SkillCheck Athletics); check ] do
                        Expect.isTrue (settled yielded (act "ties Rook's hands behind his back" kind)) $"{kind}"

                    Expect.isTrue (settled yielded (act "bind him hand and foot" (hands rook))) "bound"
                }

                test "one who lies unconscious, enemy or not" {
                    let out = Evolve.fold made' [ ConditionAdded(rook, Unconscious, None) ]
                    Expect.isTrue (settled out (act "ties up Rook" (hands rook))) "no roll"
                }

                test "whoever still fights, runs or never fought rolls as before" {
                    let hostile = Evolve.fold yielded [ AttitudeChanged(rook, Hostile) ]
                    Expect.isFalse (settled hostile (act "ties Rook's hands" (hands rook))) "an enemy"
                    Expect.isFalse (settled made' (act "ties Rook's hands" (hands rook))) "nobody has beaten him"
                    let gone = Evolve.fold yielded [ CharacterMoved(rook, cave) ]
                    Expect.isFalse (settled gone (act "ties Rook's hands" (hands rook))) "he is elsewhere"
                    let caughtUp = Evolve.fold yielded [ TagSet(EntityRef.Character rook, "fled") ]

                    Expect.isFalse
                        (settled caughtUp (act "ties Rook's hands" (hands rook)))
                        "he ran, and they came after him"
                }

                test "another act rolls as before" {
                    let threat = Contest(SkillCheck Intimidation, rook, SkillCheck Insight)
                    Expect.isFalse (settled yielded (act "threatens to tie Rook up" threat)) "a threat"
                    Expect.isFalse (settled yielded (act "shoves Rook off the ledge" (hands rook))) "a shove"
                    Expect.isFalse (settled yielded (act "unties Rook's boots with one hand" (hands rook))) "an untying"
                    let climb = Check("a climb", SkillCheck Athletics, Medium, Normal, None)

                    Expect.isFalse
                        (settled yielded (act "ties a rope to the rock and climbs" climb))
                        "a rope for a climb"

                    Expect.isFalse (settled yielded (act "ties a rope and climbs down past Rook" climb)) "past him"
                    Expect.isFalse (settled yielded (act "shoves Rook, tied as he is" (hands rook))) "a shove still"
                } ]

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

                test "with somebody of ours on watch they are still there" {
                    let watch attitude (world: World) =
                        Evolve.fold world [ CharacterMoved(tam, foot); AttitudeChanged(tam, attitude) ]

                    let _, _, after = back 9 (watch Friendly (withWay left))
                    Expect.isTrue (World.isBound after (person after)) "a friend"
                    let _, _, after = back 9 (watch Indifferent (withWay left))
                    Expect.isFalse (World.isBound after (person after)) "a man who does not care"
                    let asleep = Evolve.fold (watch Friendly (withWay left)) [ ConditionAdded(tam, Unconscious, None) ]
                    let _, _, after = back 9 asleep
                    Expect.isFalse (World.isBound after (person after)) "a friend who cannot act"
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

                test "words that tie or free somebody, and name nobody, mean everybody held or beaten here" {
                    let gorm = CharacterId "gorm"
                    let made, _ = apply beaten [ npcAs (Some Pronouns.He) "Gorm" (Some "bandit") ]
                    let two = Evolve.fold made [ FoesPaid [ gorm ] ]
                    let held = Evolve.fold two [ BoundSet(rook, true); BoundSet(gorm, true) ]

                    let isBoth world line =
                        Expect.equal (asked world [] line [] |> Set.ofList) (set [ gorm; rook ]) line

                    for line in [ "We tie them both up."; "We bind the bandits' hands." ] do
                        isBoth two line

                    for line in
                        [ "We untie them."; "We let the prisoners go."; "We cut their ropes."; "We untie the bandit." ] do
                        isBoth held line

                    Expect.equal (asked held [] "We untie Rook." []) [ rook ] "named: he alone"
                    Expect.isEmpty (asked held [] "We talk to them about the weather." []) "no tying, no freeing"
                    let withTam = Evolve.fold two [ CharacterMoved(tam, foot) ]
                    Expect.isEmpty (asked withTam [] "We tie Tam up." []) "it is somebody else whom they tie"
                }

                test "each of five is asked about" {
                    let names = [ "Gorm"; "Hask"; "Wat"; "Zeb" ]

                    let made, _ =
                        apply beaten (names |> List.map (fun name -> npcAs (Some Pronouns.He) name (Some "bandit")))

                    let ids = names |> List.map (_.ToLowerInvariant() >> CharacterId)
                    Expect.hasLength (asked (Evolve.fold made [ FoesPaid ids ]) [] "We tie them all up." []) 5 "all"
                }

                test "nobody on a page that does not speak of them" {
                    Expect.isEmpty (asked beaten [] "We sing." []) "beaten"
                    Expect.isEmpty (asked bound [] "We sing." []) "a prisoner"
                    Expect.equal (asked bound [] "We walk on." [ MoveParty cave ]) [ rook ] "but when the party goes"
                }

                test "one left where the answer takes the party, when the words say so" {
                    let gone, _ = apply (Evolve.fold bound [ WaitSet(rook, Some foot) ]) [ MoveParty cave ]
                    let back, _ = apply gone [ MoveParty foot ]

                    let askedOf line = Prisoners.asked gone gone back [] line line [ MoveParty foot ] |> List.map _.Id

                    for line in
                        [ "We climb down to the Cliff Foot and untie Rook."; "Back down, and we let the prisoner go." ] do
                        Expect.equal (askedOf line) [ rook ] line

                    Expect.isEmpty (askedOf "We climb down to the Cliff Foot.") "nobody speaks of him"
                    Expect.isEmpty (asked gone [] "We think of Rook." []) "nor when they stay away"

                    let after = Prisoners.events gone back "" true rook (Some Prisoners.State.Free) |> Evolve.fold back

                    Expect.isFalse (World.isBound after (person after)) "free"
                    Expect.equal (person after).Location foot "where he was"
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
                    let events = Prisoners.events before after "We give him to Old Tam." false rook state
                    Evolve.fold after events

                let gone, _ = apply bound [ MoveParty cave ]

                test "tied up, or not sure" {
                    let after = made beaten beaten (Some Prisoners.State.With)
                    Expect.isTrue (World.isBound after (person after)) "bound"
                    Expect.isEmpty (Prisoners.events beaten beaten "" false rook None) "not sure: nothing"
                    Expect.isEmpty (Prisoners.events bound bound "" false rook None) "not sure of a prisoner: one still"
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

                    Expect.isEmpty
                        (Prisoners.events bound freed "" false rook (Some Prisoners.State.Free))
                        "nothing more"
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

          testList
              "where the words left them, on a page that also travels"
              [ let left, _ = apply bound [ MoveParty cave ]
                let isThere ops input beat = Escorted.leftThere bound left false ops input beat rook

                test "there" {
                    for input in
                        [ "We take Rook to the Ledge Cave and let him go."
                          "We take Rook up to the Ledge Cave. Bram cuts the ropes."
                          "We climb to the Ledge Cave and cut Rook loose."
                          "At the Ledge Cave we let Rook go."
                          "We let Rook go at the Ledge Cave."
                          "We walk to the Ledge Cave with Rook and set him free there." ] do
                        Expect.isTrue (isThere [] input "") input
                }

                test "here" {
                    for input in
                        [ "We cut Rook loose and climb to the Ledge Cave."
                          "We let Rook go and sleep in the Ledge Cave."
                          "We cut Rook loose and climb to the Ledge Cave, and Rook runs off."
                          "We hand Rook over, walk to the Ledge Cave and speak of Rook no more."
                          "We let Rook go. Then we walk to the Ledge Cave."
                          "We climb to the Ledge Cave and leave Rook behind."
                          "We go up to the Ledge Cave, and leave Rook free at Cliff Foot." ] do
                        Expect.isFalse (isThere [] input "") input
                }

                test "the line does not say, and the beat does" {
                    let input = "We free him and go up."
                    Expect.isTrue (isThere [] input "In the Ledge Cave they cut Rook loose.") "there"
                    Expect.isFalse (isThere [] input "They cut Rook loose and climb to the Ledge Cave.") "here"
                }

                test "neither says: the order of the answer's own ops, or else where the page began" {
                    let frees, goes = RemoveCondition(rook, Restrained), MoveParty cave
                    Expect.isTrue (isThere [ goes; frees ] "We free him." "He is free.") "there"
                    Expect.isFalse (isThere [ frees; goes ] "We free him." "He is free.") "here"
                    Expect.isFalse (isThere [ goes ] "We free him." "He is free.") "not known"
                }

                test "freed, handed over or left there, they stay there" {
                    let ending state =
                        let events = Prisoners.events bound left "" true rook (Some state)
                        Evolve.fold left events, events

                    for state in [ Prisoners.State.Free; Prisoners.State.Handed; Prisoners.State.Left ] do
                        let after, _ = ending state
                        Expect.equal (person after).Location cave $"{state}"

                    // A journey's page may end before it is there: he is theirs till then.
                    for state in [ Prisoners.State.Free; Prisoners.State.Handed; Prisoners.State.Left ] do
                        Expect.isEmpty (Prisoners.beforeRoad left (snd (ending state))) $"{state}: not on the road"
                } ]

          test "tied and left, he stays, though the party is there for some pages more" {
              let page number input events =
                  { ArcTests.blank with
                      Number = number
                      Input = input
                      Events = events }

              let line = "We tie Rook to the post and leave him there."
              let ropes = Prisoners.events beaten beaten line false rook (Some Prisoners.State.Left)
              let pages = [ page 1 line ropes; page 2 "We look round." []; page 3 "We rest a little." [] ]
              let tied = Evolve.fold beaten ropes
              let waits input = Evolve.fold tied (Escorted.waiting pages tied input [])
              let left, _ = apply (waits "We go up to the Ledge Cave.") [ MoveParty cave ]
              Expect.equal (person left).Location foot "left"
              let taken, _ = apply (waits "We take Rook with us to the Ledge Cave.") [ MoveParty cave ]
              Expect.equal (person taken).Location cave "until they fetch him"
          }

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
