/// Sticky DCs (#135): the same thing keeps its DC.
module RPGGen.Core.Tests.ObstaclesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"
let private wolfId = CharacterId "wolf"
let private chestId = ItemId "iron-chest"
let private cliffFoot = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private theChest = ObstacleId "iron-chest"
let private theTam = ObstacleId "old-tam"
let private theCave = ObstacleId "ledge-cave"
let private theBeach = ObstacleId "cliff-foot"

/// The fixture (Old Tam and a wolf at the cliff foot, the cave above) with an iron chest on the shingle.
let private scene =
    apply
        world
        [ CreateItem
              { Name = "Iron Chest"
                Description = "a rusted sea chest"
                Category = ItemCategory.Gear
                SrdKey = None
                Worth = None
                Destination = Destination "here"
                Quantity = 1 } ]
    |> fst

let private check actor intent kind difficulty against : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Check("because", kind, difficulty, Normal, against) }

let private picks difficulty =
    check miraId "Mira picks the lock of the iron chest" (SkillCheck SleightOfHand) difficulty (Some theChest)

let private difficultyOf (action: PlannedAction) =
    match action.Kind with
    | Check(_, _, difficulty, _, against) -> difficulty, against
    | other -> failtestf "not a check: %A" other

let private dcOf (outcome: Mechanics.Outcome) =
    outcome.Rolls
    |> List.choose (function
        | Checked(_, _, dc, _, _) -> Some dc
        | _ -> None)

let private run current actions = Mechanics.run (Rng.fixedRolls [ 10 ]) current actions

let private chestLock difficulty =
    DcSet
        { Against = Thing chestId
          Check = SkillCheck SleightOfHand
          Difficulty = difficulty }

[<Tests>]
let tests =
    testList
        "sticky DCs (#135)"
        [ test "what is here: things, visible exits, the place itself, and the people and creatures" {
              let found = Obstacles.here scene
              let ids = found |> List.map _.Id
              Expect.equal ids[0..2] [ theChest; theCave; theBeach ] "things, exits, the place"

              Expect.containsAll
                  ids
                  [ theTam; ObstacleId "wolf"; ObstacleId "mira"; ObstacleId "bram" ]
                  "people and creatures, the party too"

              Expect.equal
                  (found |> List.filter (fun candidate -> Obstacles.keepsDc candidate.Obstacle) |> List.map _.Id)
                  [ theChest; theCave; theBeach ]
                  "only things, ways and the place keep a DC"

              let carried, _ = apply scene [ TransferItem(chestId, Destination "mira") ]
              Expect.isFalse (Obstacles.here carried |> List.exists (fun found -> found.Id = theChest)) "carried"

              let hide (place: Location) =
                  { place with
                      Exits =
                          place.Exits
                          |> List.map (fun exit ->
                              { exit with
                                  Tags = exit.Tags.Add "hidden" }) }

              let hidden =
                  { scene with
                      Locations = scene.Locations.Change(cliffFoot, Option.map hide) }

              Expect.isFalse (Obstacles.here hidden |> List.exists (fun found -> found.Id = theCave)) "a hidden exit"
          }

          test "an exit is one obstacle from both sides" {
              Expect.equal (Obstacles.way cliffFoot cave) (Obstacles.way cave cliffFoot) "id order"

              let fromBeach = Obstacles.here scene |> List.find (fun found -> found.Id = theCave)
              let inCave, _ = apply scene [ MoveParty cave ]
              let fromCave = Obstacles.here inCave |> List.find (fun found -> found.Id = ObstacleId "cliff-foot")
              Expect.equal fromBeach.Obstacle fromCave.Obstacle "the same way"
          }

          test "the target question is asked for skill and ability checks only, and offers everything here" {
              let offered = Obstacles.offered scene (picks Medium) |> List.map _.Id
              Expect.containsAll offered [ theChest; theCave; theBeach; theTam; ObstacleId "bram" ] "everything here"
              Expect.isFalse (offered |> List.contains (ObstacleId "mira")) "but the actor"

              let forces = check bramId "Bram forces it" (AbilityCheck Strength) Medium None
              Expect.isNonEmpty (Obstacles.offered scene forces) "an ability check too"

              let save = check miraId "Mira dodges" (SavingThrow Dexterity) Medium None
              Expect.isEmpty (Obstacles.offered scene save) "no question for a save"

              let talks: PlannedAction =
                  { Actor = miraId
                    Intent = "Mira chats"
                    Kind = NoRoll "talk" }

              Expect.isEmpty (Obstacles.offered scene talks) "no question without a check"

              let label = (Obstacles.here scene |> List.find (fun found -> found.Id = theCave)).Label
              Expect.stringStarts label "the way to" "an exit is shown as the way to its place"
          }

          test "the answer ties only to an offered id; none and anything else tie to nothing" {
              let offered = Obstacles.here scene
              Expect.equal (Obstacles.tie offered "iron-chest") (Some theChest) "an offered thing"
              Expect.equal (Obstacles.tie offered Obstacles.noTarget) None "none"
              Expect.equal (Obstacles.tie offered "old-tam") (Some theTam) "a person"
              Expect.equal (Obstacles.tie offered "vault") None "not here"
          }

          test "a DC set on a way stands for the next member, from either end" {
              let climbs =
                  check miraId "Mira climbs the slick rock to the cave" (SkillCheck Athletics) Hard (Some theCave)

              let set = (run scene [ climbs ]).World

              let follows =
                  check bramId "Bram hauls himself up after her" (SkillCheck Athletics) Medium (Some theCave)

              let settled, kept, changed = Obstacles.settle set [ follows ]
              Expect.equal (difficultyOf settled.Head) (Hard, Some theCave) "Mira's DC stands for Bram"
              Expect.equal (kept, changed) (1, 1) "kept"

              let away, _ = apply set [ MoveParty cave ]

              let down =
                  check bramId "Bram climbs back down" (SkillCheck Athletics) Easy (Some(ObstacleId "cliff-foot"))

              let back, _, _ = Obstacles.settle away [ down ]
              Expect.equal (difficultyOf back.Head |> fst) Hard "the same way, from its other end"
          }

          test "code refuses a tie to anything not here and on a save; a person's tie stays but stores nothing" {
              let settled actions = Obstacles.settle scene actions

              let kept, _, _ = settled [ picks Medium ]
              Expect.equal (difficultyOf kept.Head) (Medium, Some theChest) "here: kept"

              let save, _, _ =
                  settled
                      [ check miraId "Mira dodges the chest's needle" (SavingThrow Dexterity) Medium (Some theChest) ]

              Expect.equal (difficultyOf save.Head) (Medium, None) "a save has no obstacle"

              let absent, _, _ =
                  settled
                      [ check
                            miraId
                            "Mira picks the vault door"
                            (SkillCheck SleightOfHand)
                            Medium
                            (Some(ObstacleId "vault")) ]

              Expect.equal (difficultyOf absent.Head) (Medium, None) "not here"

              let person, _, _ =
                  settled [ check bramId "Bram pleads with Old Tam" (SkillCheck Persuasion) Medium (Some theTam) ]

              Expect.equal (difficultyOf person.Head) (Medium, Some theTam) "a person: the tie stays, for the measure"
              Expect.isEmpty (run scene person).World.Dcs "and nothing stored for them"

              let again, kept, _ =
                  settled [ check bramId "Bram pleads again" (SkillCheck Persuasion) Easy (Some theTam) ]

              Expect.equal (difficultyOf again.Head) (Easy, Some theTam) "a fresh DC every time"
              Expect.equal kept 0 "nothing kept"
              Expect.isFalse (Obstacles.holdsDc scene again.Head) "holds no DC"
          }

          test "the place itself keeps a DC per skill, and a change to it forgets it" {
              let searches = check miraId "Mira searches the shingle" (SkillCheck Investigation) Hard (Some theBeach)

              let first = run scene [ searches ]
              Expect.equal first.World.Dcs.Head.Against (Scene cliffFoot) "stored on the place"

              let again = check bramId "Bram searches the shingle too" (SkillCheck Investigation) Easy (Some theBeach)
              let settled, kept, _ = Obstacles.settle first.World [ again ]
              Expect.equal (difficultyOf settled.Head |> fst) Hard "kept"
              Expect.equal kept 1 "one kept"

              Expect.equal
                  (Obstacles.forgotten first.World [ TagSet(Location cliffFoot, "flooded") ])
                  [ DcsForgotten(Scene cliffFoot) ]
                  "a tag on the place"
          }

          test "the first roll against a thing sets the DC, and a later check of that kind reuses it" {
              let first = run scene [ picks Hard ]
              Expect.equal (dcOf first) [ 20 ] "rolled as asked"
              Expect.equal first.Events [ chestLock Hard ] "and stored"
              Expect.equal first.World.Dcs.Length 1 "one DC"

              // The Interpreter now says Easy: the stored Hard stands, before and at the roll.
              let settled, kept, changed = Obstacles.settle first.World [ picks Easy ]

              Expect.equal (difficultyOf settled.Head) (Hard, Some theChest) "settled to the stored difficulty"
              Expect.equal (kept, changed) (1, 1) "kept, and it differed"

              let second = run first.World [ picks Easy ]
              Expect.equal (dcOf second) [ 20 ] "the roll uses it even unsettled"
              Expect.isEmpty second.Events "nothing new is stored"

              let _, keptSame, changedSame = Obstacles.settle first.World [ picks Hard ]
              Expect.equal (keptSame, changedSame) (1, 0) "kept, the same"
          }

          test "nobody rolls to take a thing off a foe who is beaten and hurt (#584)" {
              let hurt =
                  Evolve.fold
                      scene
                      [ FoesPaid [ tamId ]
                        AttitudeChanged(tamId, Indifferent)
                        Damaged(tamId, 3, Slashing, "a blow", { Current = 1; Max = 4; Temp = 0 }) ]

              let armed =
                  fst (
                      apply
                          hurt
                          [ CreateItem
                                { Name = "Curved Scimitar"
                                  Description = "a blade"
                                  Category = ItemCategory.Weapon
                                  SrdKey = Some "scimitar"
                                  Worth = None
                                  Destination = Destination "old-tam"
                                  Quantity = 1 } ]
                  )

              let tam = Some(ObstacleId "old-tam")

              let rolls (world: World) intent kind against =
                  (Mechanics.settleTrivial world (check miraId intent kind Medium against)).Kind.IsNoRoll |> not

              let takes = "Mira takes the scimitar"
              let byHand = SkillCheck SleightOfHand

              for words in
                  [ "Mira takes the scimitar off him"
                    "disarms the robber of his scimitar"
                    "twists his Scimitar free"
                    "relieves him of the scimitar" ] do
                  Expect.isFalse (rolls armed words byHand tam) words

              let contest opponent =
                  { check miraId takes byHand Medium None with
                      Kind = Contest(byHand, opponent, SkillCheck Athletics) }

              Expect.isTrue (Mechanics.settleTrivial armed (contest tamId)).Kind.IsNoRoll "a contest with him"
              Expect.isTrue (Mechanics.settleTrivial armed (contest bramId)).Kind.IsContest "with somebody else"
              Expect.isTrue (rolls armed "wrenches the scimitar from the second bandit" byHand None) "from nobody known"
              Expect.isTrue (rolls armed takes byHand (Some(ObstacleId "bram"))) "from somebody else"
              Expect.isTrue (rolls armed "Mira takes the curved bow" byHand tam) "only a word of its name"
              Expect.isTrue (rolls armed "slips poison onto the scimitar" byHand tam) "no taking"
              Expect.isTrue (rolls armed "pins him before he takes up the scimitar" (SkillCheck Athletics) tam) "a hold"
              Expect.isTrue (rolls armed "Mira takes the crown" byHand tam) "he has none"
              Expect.isTrue (rolls armed "Mira studies the scimitar" (SkillCheck Perception) tam) "a look"
              let later event = Evolve.fold armed [ event ]

              for name, world in
                  [ "healed", later (Damaged(tamId, 0, Slashing, "", { Current = 4; Max = 4; Temp = 0 }))
                    "hostile again", later (AttitudeChanged(tamId, Hostile))
                    "won over", later (AttitudeChanged(tamId, Friendly))
                    "not beaten", { armed with PaidFoes = Set.empty } ] do
                  Expect.isTrue (rolls world takes byHand tam) name
          }

          test "a won roll against a locked thing leaves it open: a lock picked, or something out of it (#584)" {
              let coin name destination =
                  CreateItem
                      { Name = name
                        Description = name
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let locked =
                  fst (
                      apply
                          scene
                          [ coin "Opal" (Id.item chestId)
                            coin "Pebble" "here"
                            SetTag(EntityRef.Item chestId, "locked") ]
                  )

              let openedBy intent later (world: World) kind against won moved =
                  let roll =
                      Checked(
                          miraId,
                          kind,
                          15,
                          { Faces = [ 12 ]
                            Kept = 12
                            Modifier = 3
                            Total = 15
                            Advantage = Normal },
                          won
                      )

                  let events = (moved |> List.map (fun item -> ItemTransferred(ItemId item, HeldBy miraId))) @ later

                  Obstacles.opened
                      world
                      [ check miraId intent kind Medium against, [ roll ] ]
                      events
                      (Evolve.fold world events)

              let openedWith = openedBy "picks the lock"
              let opened = openedWith []
              let picks = SkillCheck SleightOfHand
              let relocked = [ TagSet(EntityRef.Item chestId, "locked") ]
              Expect.isEmpty (openedWith relocked locked picks (Some theChest) true [ "opal" ]) "and locked again"
              let unlocked = [ TagRemoved(EntityRef.Item chestId, "locked") ]
              Expect.equal (opened locked picks (Some theChest) true [ "opal" ]) unlocked "picked"
              Expect.equal (opened locked (AbilityCheck Strength) (Some theChest) true [ "opal" ]) unlocked "forced"
              Expect.equal (opened locked picks (Some theChest) true []) unlocked "picked, and nothing taken yet"
              let openedAs intent later = openedBy intent later locked picks (Some theChest) true []
              Expect.isEmpty (openedAs "disarms the trap in the lock" []) "a trap disarmed"
              Expect.equal (openedAs "disarms the trap and picks the lock" []) unlocked "the trap, then the lock"
              Expect.isEmpty (openedAs "checks the lock on the chest" []) "a look at the lock"
              Expect.isEmpty (openedAs "jams the lock" []) "a lock jammed"

              Expect.isEmpty
                  (openedAs "slips a note under the lid of the locked chest" [])
                  "a trick that is no lock-picking"

              Expect.isEmpty (openedWith relocked locked picks (Some theChest) true []) "picked, and locked again"
              let pocketed = [ ItemTransferred(chestId, HeldBy miraId) ]

              Expect.equal
                  (openedAs "picks the lock and carries the chest off" pocketed)
                  unlocked
                  "picked, then carried off"

              Expect.isEmpty (openedAs "palms the locked chest" pocketed) "the whole box palmed"
              let heaves = AbilityCheck Strength
              Expect.isEmpty (opened locked heaves (Some theChest) true []) "heaved onto a cart"

              for forcing in [ "forces the lock"; "pries up the lid"; "smashes the chest"; "wrenches it open" ] do
                  Expect.equal
                      (openedBy forcing [] locked heaves (Some theChest) true [])
                      unlocked
                      $"{forcing}, and nothing taken yet"

              Expect.isEmpty (openedBy "holds the lid shut" [] locked heaves (Some theChest) true []) "held shut"
              Expect.isEmpty (openedBy "forces the lock" [] locked heaves (Some theChest) false []) "forced, and lost"
              Expect.isEmpty (opened locked (SkillCheck Investigation) (Some theChest) true []) "looked over"
              Expect.isEmpty (opened locked picks (Some theChest) false []) "the lock held"
              Expect.isEmpty (opened locked heaves (Some theChest) true [ "pebble" ]) "something else"
              Expect.isEmpty (opened locked picks (Some theChest) false [ "opal" ]) "lost"
              Expect.isEmpty (opened locked picks None true [ "opal" ]) "against nothing known"
              let hidden = Evolve.fold locked [ TagSet(EntityRef.Item chestId, "hidden") ]
              Expect.isEmpty (opened hidden picks (Some theChest) true [ "opal" ]) "a hidden thing"
              let already = Evolve.fold locked [ TagRemoved(EntityRef.Item chestId, "locked") ]
              Expect.isEmpty (opened already picks (Some theChest) true [ "opal" ]) "not locked"
          }

          test "a stored DC is not opened by a later very easy" {
              let first = run scene [ picks Medium ]
              let settled, _, _ = Obstacles.settle first.World [ picks VeryEasy ]
              let trivial = settled |> List.map (Mechanics.settleTrivial first.World)
              Expect.equal (difficultyOf trivial.Head) (Medium, Some theChest) "still a Medium check"
          }

          test "at Gentle the store keeps the Interpreter's pick, so each retry rolls one rung easier, not one more" {
              let gentle = Some StoryDifficulty.Gentle

              // As the Engine does it: settle, bias the action, roll at the story's difficulty.
              let turn current actions =
                  let settled, _, _ = Obstacles.settle current actions

                  settled
                  |> List.map (Mechanics.biasDc gentle current)
                  |> Mechanics.runWith gentle (Rng.fixedRolls [ 10 ]) current

              let first = turn scene [ picks Hard ]
              Expect.equal (dcOf first) [ 15 ] "Hard picked, rolled one rung easier"
              Expect.equal first.Events [ chestLock Hard ] "the pick is stored, not the rolled DC"

              let second = turn first.World [ picks Hard ]
              Expect.equal (dcOf second) [ 15 ] "the retry rolls at the same DC"

              let third = turn second.World [ picks Easy ]
              Expect.equal (dcOf third) [ 15 ] "a lower pick on a retry still meets the stored Hard, biased once"
              Expect.equal third.World.Dcs.Length 1 "still one DC"

              let plain = check miraId "Mira climbs" (SkillCheck Athletics) Hard None |> Mechanics.biasDc gentle scene

              Expect.equal (difficultyOf plain) (Medium, None) "a check against nothing is biased on the action"
          }

          test "a check on a DC that stands is not a roll-check candidate" {
              let first = run scene [ picks Easy ]
              let retry, _, _ = Obstacles.settle first.World [ picks Easy ]

              Expect.isTrue
                  (Mechanics.rollCheckCandidate first.World retry.Head)
                  "an Easy check, as the roll check sees it"

              Expect.isTrue (Obstacles.holdsDc first.World retry.Head) "but its DC stands, so it rolls"
              Expect.isFalse (Obstacles.holdsDc scene (picks Easy)) "a first try may still need no roll"

              let forces = check bramId "Bram forces the iron chest" (AbilityCheck Strength) Easy (Some theChest)
              Expect.isFalse (Obstacles.holdsDc first.World forces) "another approach holds none"

              Expect.isFalse
                  (Obstacles.holdsDc first.World (check miraId "Mira climbs" (SkillCheck Athletics) Easy None))
                  ""
          }

          test "another approach has its own DC: forcing is not picking" {
              let first = run scene [ picks Hard ]

              let forces =
                  check bramId "Bram forces the iron chest open" (AbilityCheck Strength) Medium (Some theChest)

              let second = run first.World [ forces ]
              Expect.equal (dcOf second) [ 15 ] "its own difficulty"
              Expect.equal second.World.Dcs.Length 2 "two DCs on the chest"
          }

          test
              "DCs are per thing and skill (Ryan, 11 Dec): picking the lock and forcing it with Athletics keep their own" {
              let shoves =
                  check bramId "Bram shoves the iron chest's lid" (SkillCheck Athletics) Medium (Some theChest)

              let set = (run scene [ picks Hard; shoves ]).World

              Expect.equal
                  (set.Dcs |> List.map (fun held -> held.Check, held.Difficulty))
                  [ SkillCheck SleightOfHand, Hard; SkillCheck Athletics, Medium ]
                  "two DCs on one chest"

              let retries, _, _ = Obstacles.settle set [ picks Easy; shoves ]

              Expect.equal
                  (retries |> List.map (difficultyOf >> fst))
                  [ Hard; Medium ]
                  "each retry keeps its own skill's"
          }

          test "two members trying the same thing on one page roll against one DC" {
              let bramPicks =
                  check bramId "Bram tries the iron chest's lock" (SkillCheck SleightOfHand) Easy (Some theChest)

              let settled, kept, changed = Obstacles.settle scene [ picks Hard; bramPicks ]
              Expect.equal (settled |> List.map (difficultyOf >> fst)) [ Hard; Hard ] "the first one's difficulty"
              Expect.equal (kept, changed) (1, 1) "the second kept it"
              Expect.equal (dcOf (run scene settled)) [ 20; 20 ] "both rolls"
          }

          test "a very easy check sets nothing; a check with nothing against it stores nothing" {
              let settled, _, _ =
                  Obstacles.settle
                      scene
                      [ picks VeryEasy
                        check bramId "Bram tries the iron chest's lock" (SkillCheck SleightOfHand) Hard (Some theChest) ]

              Expect.equal (settled |> List.map (difficultyOf >> fst)) [ VeryEasy; Hard ] "no DC from a very easy"

              let plain = run scene [ check miraId "Mira climbs" (SkillCheck Athletics) Medium None ]
              Expect.isEmpty plain.Events "no event, as before #135"
              Expect.isEmpty plain.World.Dcs "no DC"
          }

          test "a change to the thing forgets its DCs; anything else keeps them" {
              let climbs =
                  check miraId "Mira climbs the slick rock to the cave" (SkillCheck Athletics) Hard (Some theCave)

              let set = (run scene [ picks Hard; climbs ]).World
              Expect.equal set.Dcs.Length 2 "two DCs"

              let forgets events = Obstacles.forgotten set events

              Expect.equal
                  (forgets [ TagSet(Item chestId, "open") ])
                  [ DcsForgotten(Thing chestId) ]
                  "a tag on the thing"

              Expect.equal (forgets [ ItemTransferred(chestId, HeldBy bramId) ]) [ DcsForgotten(Thing chestId) ] "taken"

              Expect.equal
                  (forgets [ DescriptionUpdated(Item chestId, "dented now") ])
                  [ DcsForgotten(Thing chestId) ]
                  "a new description"

              Expect.equal
                  (forgets [ TagSet(Location cliffFoot, "flooded") ])
                  [ DcsForgotten(Obstacles.way cliffFoot cave) ]
                  "a tag on either end of the way"

              Expect.isEmpty
                  (forgets
                      [ TimeAdvanced 10
                        AttitudeChanged(tamId, Hostile)
                        AttitudeChanged(wolfId, Hostile)
                        FactSet("tide", "rising")
                        Damaged(miraId, 2, Bludgeoning, "a slip", (mira' set).Hp) ])
                  "nothing that touches them"

              let after = Evolve.fold set (forgets [ TagSet(Item chestId, "open") ])
              Expect.equal (after.Dcs |> List.map _.Against) [ Obstacles.way cliffFoot cave ] "only the way is left"
          }

          test "a DC set again replaces the old one for that thing and kind" {
              let folded = Evolve.fold scene [ chestLock Hard; chestLock Medium ]
              Expect.equal (folded.Dcs |> List.map _.Difficulty) [ Medium ] "one DC, the newer"
          } ]
