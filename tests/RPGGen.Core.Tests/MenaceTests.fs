/// The plan's danger can be fought (docs/design/real-dangers.md): its stat block, when it turns on the heroes, and the danger it is
/// from then on. On the fixture story (Mira, a rogue, and Bram, a fighter, at Cliff Foot) with the arc of `ArcTests`.
module RPGGen.Core.Tests.MenaceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"

/// Act 1 belongs to Oriel, whom only act 2's turning point needs.
let private planned =
    let arc = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"
    Evolve.fold world [ ArcDrafted arc; ActDetailed(1, [], []) ]

let private arc = planned.Arc.Value
let private oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel")

let private needed = arc.Beats |> List.find (fun beat -> List.contains oriel.Key beat.Needs)

let private fighter = [ "bandit-captain"; "tough"; "scout"; "bandit" ]
let private judged = MenaceJudged(oriel.Key, fighter, true)

/// Oriel made where the party is, and bound.
let private madeIn (world: World) =
    let events = CastMade.made 3UL world [ oriel ]
    let after = Evolve.fold world events
    Evolve.fold after (StoryArc.bind after 1 events)

let private orielIn (world: World) = world.Characters.Values |> Seq.find (fun person -> person.Name = "Oriel")

let private told = BeatReached(needed.Key, 4)

let private risen =
    let ready = Evolve.fold (madeIn (Evolve.fold planned [ judged ])) [ told ]
    Evolve.fold ready (Menaces.rising ready 4)

/// This level for both heroes.
let private atLevel level (world: World) =
    { world with
        Characters =
            world.Characters
            |> Map.map (fun id person -> if List.contains id world.Party then { person with Level = level } else person) }

[<Tests>]
let tests =
    testList
        "the plan's danger can be fought"
        [ test "the owner of the act in play is asked about once, and nobody in a campaign file's story" {
              let names world = Menaces.unjudged world |> List.map _.Name
              Expect.equal (names planned) [ "Oriel" ] "the owner, not Old Tam"
              Expect.isEmpty (names (Evolve.fold planned [ judged ])) "once"
              Expect.isEmpty (names world) "no arc"

              let replaced =
                  Evolve.fold
                      planned
                      [ judged; ArcEdited(ReplaceCast(oriel.Key, "Sabine", "a clerk", None), ActBreak 1) ]

              Expect.equal (names replaced) [ "Sabine" ] "somebody else has the part"
          }

          test "made with the strongest block that the party can bear" {
              let block world = (orielIn (madeIn (Evolve.fold world [ judged ]))).StatBlock

              Expect.equal (orielIn (madeIn planned)).StatBlock (Some "commoner") "nobody was asked"
              Expect.equal (block planned) (Some "tough") "two heroes of level 1: 100 XP"
              Expect.equal (block (atLevel 4 planned)) (Some "bandit-captain") "of level 4"

              let casters =
                  { planned with
                      Characters =
                          planned.Characters
                          |> Map.map (fun _ person ->
                              { person with
                                  Class = person.Class |> Option.map (fun _ -> "wizard") }) }

              Expect.equal (block casters) (Some "tough") "two wizards: they have their spells"

              let alone =
                  { planned with
                      Party = List.truncate 1 planned.Party }

              Expect.equal (Menaces.limit alone) 25 "a hero alone: half"
              Expect.equal (block alone) (Some "bandit") "so a weaker one comes"

              let clerk = Evolve.fold planned [ MenaceJudged(oriel.Key, [], false) ]
              Expect.equal (orielIn (madeIn clerk)).StatBlock (Some "commoner") "a clerk is nobody to fight"
          }

          test "a specter and an armour weigh more than their XP" {
              let first blocks world =
                  Menaces.blockFor
                      world
                      { Blocks = blocks
                        Attacks = true
                        Risen = None }

              Expect.equal (Menaces.limit planned) 100 "two heroes"

              let bandits count =
                  List.replicate
                      count
                      { orielIn (madeIn planned) with
                          StatBlock = Some "bandit" }

              Expect.equal (List.map (bandits >> Menaces.weighed) [ 1; 2; 4 ]) [ 25; 75; 200 ] "more turns weigh more"
              Expect.equal (first [ "shadow"; "zombie" ] planned) (Some "zombie") "a shadow of 100 XP weighs 150"

              Expect.equal
                  (first [ "ghoul"; "goblin-boss" ] (atLevel 2 planned))
                  (Some "goblin-boss")
                  "a ghoul of 200 weighs 300"

              for block in [ "ghoul"; "giant-spider"; "giant-octopus"; "animated-armor" ] do
                  Expect.isNone (first [ block ] (atLevel 2 planned)) $"{block}: weighs half as much again"
                  Expect.equal (first [ block ] (atLevel 3 planned)) (Some block) $"{block}: from level 3"


              Expect.equal
                  (first [ "giant-spider"; "wolf" ] (atLevel 2 planned))
                  (Some "wolf")
                  "a spider holds them in its web"

              Expect.isNone (first [ "ogre" ] planned) "none is light enough"
          }

          test "somebody made before is fitted, and again when the party has grown, but not once hurt" {
              let early = madeIn planned

              let fit world =
                  Menaces.unfitted world
                  |> List.collect (fun (person, key) -> CastMade.fitted world person key)
                  |> Evolve.fold world

              let before = orielIn early
              let now = fit (Evolve.fold early [ judged ])
              let after = orielIn now
              Expect.equal after.StatBlock (Some "tough") "the block"
              Expect.equal after.Hp.Current 32 "its hit points"
              Expect.equal after.Id before.Id "the same person"
              Expect.equal (after.Visual, after.Location) (before.Visual, before.Location) "looks and place stay"
              Expect.isEmpty (Invariants.check early now) "a sound world"

              Expect.isFalse
                  (after.Equipped |> Set.exists (fun id -> now.Items[id].Tags.Contains "destroyed"))
                  "the commoner's club is gone from the hand"

              Expect.isEmpty (Menaces.unfitted now) "once"
              Expect.equal (orielIn (fit (atLevel 4 now))).StatBlock (Some "bandit-captain") "the party has grown"

              let hurt =
                  { now with
                      Characters =
                          now.Characters.Add(
                              after.Id,
                              { after with
                                  Hp = { after.Hp with Current = 5 } }
                          ) }

              Expect.isEmpty (Menaces.unfitted (atLevel 4 hurt)) "in the middle of it"
          }

          test "a small creature of the plan grows with the party, up to what it can bear; people do not (evening 8)" {
              let crab = MenaceJudged(CastKey "k2", [ "giant-crab"; "dire-wolf"; "wolf"; "giant-rat" ], true)

              let fit world =
                  Menaces.unfitted world
                  |> List.collect (fun (person, key) -> CastMade.fitted world person key)
                  |> Evolve.fold world

              let small = fit (Evolve.fold (madeIn planned) [ crab ])
              let first = orielIn small
              Expect.equal (first.StatBlock, first.Hp.Max) (Some "giant-crab", 39) "three times the block at level 1"
              Expect.isEmpty (Menaces.unfitted small) "once"

              let great = fit (atLevel 2 small)
              let second = orielIn great
              Expect.equal (second.Hp.Current, second.Hp.Max) (39, 39) "at level 2 as many hit points"
              Expect.equal second.Attacks[0].Damage (Dice.d 2 6 |> Dice.plus 1) "and twice the dice"
              Expect.equal (Encounter.xp second) 150 "it pays as it fights"
              Expect.isLessThanOrEqual (Menaces.weighed [ second ]) (Menaces.limit great) "within the bound"
              Expect.isEmpty (Menaces.unfitted great) "once"
              Expect.isEmpty (Invariants.check small great) "a sound world"

              Expect.equal (Menaces.growth (atLevel 5 great) "bandit") (1, 1) "nobody is a bandit of six men's strength"
              Expect.equal (Menaces.growth (atLevel 5 great) "wolf") (6, 2) "never more than that"
              Expect.equal (Menaces.growth planned "ogre") (1, 1) "what is strong already stays"
          }

          test "every creature of the plan is fitted once at each level, within the bound" {
              let ladders =
                  [ for kind in Creatures.kinds do
                        for creature in Creatures.within kind do
                            Creatures.ladder (Some kind) creature ]
                  |> List.distinct

              for blocks in ladders do
                  for level in 1..5 do
                      let world =
                          Evolve.fold (atLevel level (madeIn planned)) [ MenaceJudged(CastKey "k2", blocks, true) ]

                      let fitted =
                          Menaces.unfitted world
                          |> List.collect (fun (person, key) -> CastMade.fitted world person key)
                          |> Evolve.fold world

                      let what = $"{blocks.Head} at level {level}"
                      Expect.isEmpty (Menaces.unfitted fitted) what
                      let weight, limit = Menaces.weighed [ orielIn fitted ], Menaces.limit fitted
                      Expect.isLessThanOrEqual weight limit what
          }

          test "it turns on the heroes once the last event that needs it is told, and once only" {
              let ready = madeIn (Evolve.fold planned [ judged ])
              Expect.isEmpty (Menaces.rising ready 3) "its event waits"
              let reached = Evolve.fold ready [ told ]
              let id = (orielIn ready).Id

              Expect.equal (Menaces.rising reached 4) [ MenaceRisen(oriel.Key, 4); AttitudeChanged(id, Hostile) ] "told"

              Expect.equal
                  (Menaces.rising (Evolve.fold reached [ AttitudeChanged(id, Hostile) ]) 4)
                  [ MenaceRisen(oriel.Key, 4) ]
                  "a page has made her an enemy already"

              Expect.isTrue (Menaces.hasRisen risen id) "a foe from now on"
              Expect.isEmpty (Menaces.rising risen 5) "once"

              let calmed = Evolve.fold risen [ AttitudeChanged(id, Indifferent) ]
              Expect.isEmpty (Menaces.rising calmed 9) "nor after it gave way"

              for name, change in
                  [ "a friend", [ AttitudeChanged(id, Friendly) ]
                    "one who would not attack", [ MenaceJudged(oriel.Key, fighter, false) ]
                    "one with no block",
                    [ MenaceJudged(oriel.Key, [], true)
                      MenaceFitted
                          { orielIn ready with
                              StatBlock = Some "commoner" } ] ] do
                  Expect.isEmpty (Menaces.rising (Evolve.fold reached change) 4) name

              let lost = Evolve.fold ready [ BeatGone(needed.Key, 4) ]
              Expect.isEmpty (Menaces.rising lost 4) "its event was never told"
          }

          test "one whom its last event was told without is made there, but not beside another foe" {
              let without = Evolve.fold planned [ judged; told ]
              let names page world = Menaces.unmade world page |> List.map _.Name
              Expect.equal (names 4 without) [ "Oriel" ] "the page that told it"
              Expect.isEmpty (names 5 without) "a later page"
              Expect.isEmpty (names 4 (Evolve.fold planned [ judged ])) "the event waits"

              Expect.isEmpty
                  (names 4 (Evolve.fold planned [ MenaceJudged(oriel.Key, fighter, false); told ]))
                  "one who would not attack"

              Expect.isEmpty (names 4 (Evolve.fold (madeIn (Evolve.fold planned [ judged ])) [ told ])) "she is there"

              Expect.isEmpty
                  (names 4 (Evolve.fold without [ AttitudeChanged(CharacterId "wolf", Hostile) ]))
                  "a wolf is the danger"

              Expect.isEmpty
                  (names 4 (Evolve.fold without [ PlaceJudged(world.PartyLocation, true) ]))
                  "not in a safe place"

              let ready = madeIn without
              Expect.equal (Menaces.rising ready 4).Length 2 "then she turns"
          }

          test
              "one or two of its own stand on the road: a band's by their word, a beast's or the dead's kind, and nobody of one who is alone or at peace" {
              /// The plan's owner is this one, with these blocks.
              let owned name role blocks attacks =
                  Evolve.fold
                      planned
                      [ ArcEdited(ReplaceCast(oriel.Key, name, role, None), ActBreak 1)
                        MenaceJudged(oriel.Key, blocks, attacks) ]

              let threat = Road.threatOn (Rng.seeded 5UL) (Some StoryDifficulty.Hard)
              let shown world = threat world |> List.map (fun foe -> foe.Name, foe.StatBlock)
              let band = "The Toll-Takers", "a gang of robbers who hold the bridge"

              Expect.equal
                  (shown (owned (fst band) (snd band) [] true))
                  [ "Tall Toll-Taker", Some "bandit"; "Scarred Toll-Taker", Some "bandit" ]
                  "two of the band"

              Expect.equal
                  (shown (owned "Old Grey" "a wolf of great size" [ "dire-wolf"; "wolf" ] true))
                  [ "Grey Wolf", Some "wolf" ]
                  "one wolf is as much as the limit bears"

              Expect.equal
                  (shown (owned "The Drowned" "a corpse that walks" [ "ghoul"; "zombie" ] true))
                  [ "Pale Corpse", Some "zombie" ]
                  "the dead"

              let road = Road.foes |> List.map (fun (key, _, _, _) -> Some key)

              for name, world in
                  [ "one person", owned "Voss" "a hard captain" fighter true
                    "a band that would not attack", owned (fst band) (snd band) [] false
                    "nobody was asked", planned ] do
                  Expect.all
                      (threat world)
                      (fun foe -> List.contains foe.StatBlock road && not (foe.Name.Contains "Toll"))
                      name

              let calmed = Evolve.fold risen [ AttitudeChanged((orielIn risen).Id, Indifferent) ]
              Expect.isNone (Menaces.abroad calmed) "it gave way"
          }

          test
              "one whom the party has beaten, spared or bound is dealt with: it does not turn, is not armed anew, and has nobody on the road" {
              let ready = madeIn (Evolve.fold planned [ judged ])
              let id = (orielIn ready).Id

              for name, dealt in
                  [ "spared and paid for", [ FoesPaid [ id ] ]
                    "a prisoner", [ TagSet(Character id, "captured") ]
                    "in ropes", [ ConditionAdded(id, Restrained, None); BoundSet(id, true) ]
                    "handed over", [ FoesPaid [ id ]; CharacterMoved(id, LocationId "ledge-cave") ] ] do
                  let after = Evolve.fold ready (dealt @ [ told ])
                  Expect.isEmpty (Menaces.rising after 4) $"{name}: it does not turn"
                  Expect.isEmpty (Menaces.unfitted (atLevel 4 after)) $"{name}: no new arms"
                  Expect.isNone (Menaces.abroad after) $"{name}: nobody on the road"
          }

          test "a prisoner who is still an enemy is not armed anew, and a companion has nobody on the road" {
              let id = (orielIn risen).Id
              let caught = Evolve.fold risen [ TagSet(Character id, "captured") ]
              Expect.isEmpty (Menaces.unfitted (atLevel 4 caught)) "no new arms"

              let joined =
                  Evolve.fold
                      (madeIn (Evolve.fold planned [ judged ]))
                      [ CompanionJoined
                            { orielIn risen with
                                Attitude = Friendly
                                Joined = Some(GameTime 0) } ]

              Expect.isNone (Menaces.abroad joined) "she walks with them"
          }

          test "two dangers of one event turn one after the other: together they are no fair fight" {
              let beast =
                  { oriel with
                      Key = CastKey "k90"
                      Kind = CastCreature
                      Name = "Bell Hound"
                      Role = "a hound that guards the bell" }

              let both =
                  Evolve.fold
                      { planned with
                          Arc =
                              Some
                                  { arc with
                                      Cast = arc.Cast @ [ beast ]
                                      Beats =
                                          arc.Beats
                                          |> List.map (fun beat ->
                                              if beat.Key = needed.Key then
                                                  { beat with
                                                      Needs = beat.Needs @ [ beast.Key ] }
                                              else
                                                  beat) } }
                      [ judged; MenaceJudged(beast.Key, [ "wolf" ], true) ]

              let events = CastMade.made 3UL both [ oriel; beast ]
              let made = Evolve.fold both events
              let ready = Evolve.fold made (StoryArc.bind made 1 events @ [ told ])

              let turned (events: Event list) =
                  events
                  |> List.choose (function
                      | MenaceRisen(who, _) -> Some who
                      | _ -> None)

              let first = Menaces.rising ready 4
              Expect.equal (turned first) [ oriel.Key ] "one"
              let after = Evolve.fold ready first
              Expect.isEmpty (Menaces.rising after 5) "while she stands there"

              let beaten =
                  Evolve.fold
                      after
                      [ AttitudeChanged((orielIn after).Id, Indifferent); FoesPaid [ (orielIn after).Id ] ]

              Expect.equal (turned (Menaces.rising beaten 9)) [ beast.Key ] "then the other"
          }

          test "whoever waits for the party to come back with a job done does not turn on it meanwhile" {
              let ready = Evolve.fold (madeIn (Evolve.fold planned [ judged ])) [ told ]
              let id = (orielIn ready).Id
              let quest = QuestId "bring-the-ledger"

              let job status =
                  { ready with
                      Quests =
                          ready.Quests.Add(
                              quest,
                              { Id = quest
                                Title = "Bring the ledger"
                                Goal = "bring it to Oriel"
                                Notes = []
                                Status = status }
                          )
                      Hooks =
                          [ { Key = HookKey "h1"
                              Title = "Bring the ledger"
                              Goal = "bring it to Oriel"
                              Holder = ContactPerson id
                              Pay = Unpaid
                              Taken = Some(quest, 2)
                              Place = None } ] }

              Expect.isEmpty (Menaces.rising (job Active) 4) "the job is open"
              Expect.isNonEmpty (Menaces.rising (job (Completed "paid")) 4) "it is paid"
          }

          test "then the rule of every foe is about it" {
              let page =
                  { NotebookTests.blank with
                      Number = 4
                      Narration = "Oriel steps in front of them." }

              let ready = Evolve.fold planned [ judged ]
              let made = CastMade.made 3UL ready [ oriel ]

              let pagesWith later =
                  [ { NotebookTests.blank with
                        Events = setupEvents }
                    { page with
                        Events =
                            [ ArcDrafted arc; ActDetailed(1, [], []); judged ]
                            @ made
                            @ StoryArc.bind (Evolve.fold ready made) 1 made
                            @ later } ]

              let question = pagesWith >> Dangers.question

              let id = (orielIn risen).Id

              match question [ told; MenaceRisen(oriel.Key, 4); AttitudeChanged(id, Hostile) ] with
              | Some(Dangers.Threatens foe) -> Expect.equal foe.Id id "Oriel"
              | other -> failtest $"{other}"

              let turned later =
                  let pages = pagesWith later
                  Dangers.turned pages (Evolve.ofPages pages) |> Option.map _.Id

              Expect.equal
                  (turned [ told; MenaceRisen(oriel.Key, 4); AttitudeChanged(id, Hostile) ])
                  (Some id)
                  "the next page is to show it"

              Expect.isNone (turned [ told; AttitudeChanged(id, Hostile) ]) "not one who only bears them ill will"

              // One of the story's own people whom a page made an enemy before their part was told is still no danger.
              Expect.isNone (question [ AttitudeChanged(id, Hostile) ]) "their part is written"
          } ]
