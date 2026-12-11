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

/// The fixture (Old Tam and a wolf at the cliff foot, the cave above) with an iron chest on the shingle.
let private scene =
    apply
        world
        [ CreateItem
              { Name = "Iron Chest"
                Description = "a rusted sea chest"
                Category = ItemCategory.Gear
                SrdKey = None
                ValueCp = None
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
        [ test "what is here: people not of the party and not dead, things lying here, visible exits" {
              let ids = Obstacles.here scene |> List.map _.Id
              Expect.equal ids [ theTam; ObstacleId "wolf"; theChest; theCave ] "people, things, exits"

              let dead =
                  { scene with
                      Characters = scene.Characters.Change(wolfId, Option.map (fun wolf -> { wolf with Life = Dead })) }

              Expect.isFalse (Obstacles.here dead |> List.exists (fun found -> found.Id = ObstacleId "wolf")) "the dead"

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

          test "only what the player's words name is offered; most lines offer nothing" {
              Expect.equal (Obstacles.offered scene "Mira picks the lock of the iron chest.") [ theChest ] "a thing"
              Expect.equal (Obstacles.offered scene "Bram asks Old Tam about the tide.") [ theTam ] "a person"
              Expect.equal (Obstacles.offered scene "Mira climbs toward the cave.") [ theCave ] "the place it leads to"
              Expect.equal (Obstacles.offered scene "Mira tests the slick rock for handholds.") [ theCave ] "the label"
              Expect.equal (Obstacles.offered scene "Mira looks out to sea.") [] "nothing named"
              Expect.equal (Obstacles.offered scene "Bram goes up and has a look.") [] "going words name no exit"
              Expect.equal (Obstacles.offered scene "Mira searches the shingle.") [] "the place itself is no obstacle"
          }

          test "what already holds a DC here is offered whatever the words name" {
              let climbs =
                  check miraId "Mira climbs the slick rock to the cave" (SkillCheck Athletics) Hard (Some theCave)

              let set = (run scene [ climbs ]).World
              Expect.equal (Obstacles.offered set "Bram climbs up after her using the rope.") [ theCave ] "the way up"

              Expect.equal
                  (Obstacles.offered set "Bram asks Old Tam for help.")
                  [ theTam; theCave ]
                  "with what is named"

              let follows =
                  check bramId "Bram hauls himself up the slick rock" (SkillCheck Athletics) Medium (Some theCave)

              let settled, kept, changed = Obstacles.settle set "Bram climbs up after her using the rope." [ follows ]
              Expect.equal (difficultyOf settled.Head) (Hard, Some theCave) "Mira's DC stands for Bram"
              Expect.equal (kept, changed) (1, 1) "kept"

              // Elsewhere the way is not there to be offered.
              let away, _ = apply set [ MoveParty cave ]
              let back = Obstacles.offered away "Bram looks about."
              Expect.equal back [ ObstacleId "cliff-foot" ] "the same way, from its other end"
          }

          test "against stays only on a skill or ability check for something here that the words name" {
              let settled actions = Obstacles.settle scene "Mira tries the iron chest." actions

              let kept, _, _ = settled [ picks Medium ]
              Expect.equal (difficultyOf kept.Head) (Medium, Some theChest) "named: kept"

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

              // Two actions: each must name its own thing in its intent.
              let two, _, _ =
                  settled [ picks Medium; check bramId "Bram keeps watch" (SkillCheck Perception) Easy (Some theChest) ]

              Expect.equal (two |> List.map (difficultyOf >> snd)) [ Some theChest; None ] "the unnamed one is dropped"
          }

          test "the first roll against a thing sets the DC, and a later check of that kind reuses it" {
              let first = run scene [ picks Hard ]
              Expect.equal (dcOf first) [ 20 ] "rolled as asked"
              Expect.equal first.Events [ chestLock Hard ] "and stored"
              Expect.equal first.World.Dcs.Length 1 "one DC"

              // The Interpreter now says Easy: the stored Hard stands, before and at the roll.
              let settled, kept, changed =
                  Obstacles.settle first.World "Mira tries the iron chest again." [ picks Easy ]

              Expect.equal (difficultyOf settled.Head) (Hard, Some theChest) "settled to the stored difficulty"
              Expect.equal (kept, changed) (1, 1) "kept, and it differed"

              let second = run first.World [ picks Easy ]
              Expect.equal (dcOf second) [ 20 ] "the roll uses it even unsettled"
              Expect.isEmpty second.Events "nothing new is stored"

              let _, keptSame, changedSame = Obstacles.settle first.World "Mira tries the iron chest." [ picks Hard ]
              Expect.equal (keptSame, changedSame) (1, 0) "kept, the same"
          }

          test "a stored DC is not opened by a later very easy" {
              let first = run scene [ picks Medium ]
              let settled, _, _ = Obstacles.settle first.World "Mira tries the iron chest." [ picks VeryEasy ]
              let trivial = settled |> List.map (Mechanics.settleTrivial first.World)
              Expect.equal (difficultyOf trivial.Head) (Medium, Some theChest) "still a Medium check"
          }

          test "at Gentle the store keeps the Interpreter's pick, so each retry rolls one rung easier, not one more" {
              let gentle = Some StoryDifficulty.Gentle

              // As the Engine does it: settle, bias the action, roll at the story's difficulty.
              let turn current (input: string) actions =
                  let settled, _, _ = Obstacles.settle current input actions

                  settled
                  |> List.map (Mechanics.biasDc gentle current)
                  |> Mechanics.runWith gentle (Rng.fixedRolls [ 10 ]) current

              let first = turn scene "Mira tries the iron chest." [ picks Hard ]
              Expect.equal (dcOf first) [ 15 ] "Hard picked, rolled one rung easier"
              Expect.equal first.Events [ chestLock Hard ] "the pick is stored, not the rolled DC"

              let second = turn first.World "Mira tries the iron chest again." [ picks Hard ]
              Expect.equal (dcOf second) [ 15 ] "the retry rolls at the same DC"

              let third = turn second.World "Mira tries the iron chest once more." [ picks Easy ]
              Expect.equal (dcOf third) [ 15 ] "a lower pick on a retry still meets the stored Hard, biased once"
              Expect.equal third.World.Dcs.Length 1 "still one DC"

              let plain = check miraId "Mira climbs" (SkillCheck Athletics) Hard None |> Mechanics.biasDc gentle scene

              Expect.equal (difficultyOf plain) (Medium, None) "a check against nothing is biased on the action"
          }

          test "a check on a DC that stands is not a roll-check candidate" {
              let first = run scene [ picks Easy ]
              let retry, _, _ = Obstacles.settle first.World "Mira tries the iron chest again." [ picks Easy ]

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

          test "two members trying the same thing on one page roll against one DC" {
              let bramPicks =
                  check bramId "Bram tries the iron chest's lock" (SkillCheck SleightOfHand) Easy (Some theChest)

              let settled, kept, changed = Obstacles.settle scene "They both try the chest." [ picks Hard; bramPicks ]
              Expect.equal (settled |> List.map (difficultyOf >> fst)) [ Hard; Hard ] "the first one's difficulty"
              Expect.equal (kept, changed) (1, 1) "the second kept it"
              Expect.equal (dcOf (run scene settled)) [ 20; 20 ] "both rolls"
          }

          test "a very easy check sets nothing; a check with nothing against it stores nothing" {
              let settled, _, _ =
                  Obstacles.settle
                      scene
                      "They both try the chest."
                      [ picks VeryEasy
                        check bramId "Bram tries the iron chest's lock" (SkillCheck SleightOfHand) Hard (Some theChest) ]

              Expect.equal (settled |> List.map (difficultyOf >> fst)) [ VeryEasy; Hard ] "no DC from a very easy"

              let plain = run scene [ check miraId "Mira climbs" (SkillCheck Athletics) Medium None ]
              Expect.isEmpty plain.Events "no event, as before #135"
              Expect.isEmpty plain.World.Dcs "no DC"
          }

          test "a change to the thing forgets its DCs; anything else keeps them" {
              let talks = check bramId "Bram pleads with Old Tam" (SkillCheck Persuasion) Medium (Some theTam)

              let climbs =
                  check miraId "Mira climbs the slick rock to the cave" (SkillCheck Athletics) Hard (Some theCave)

              let set = (run scene [ picks Hard; talks; climbs ]).World
              Expect.equal set.Dcs.Length 3 "three DCs"

              let forgets events = Obstacles.forgotten set events

              Expect.equal (forgets [ AttitudeChanged(tamId, Hostile) ]) [ DcsForgotten(Person tamId) ] "attitude"

              Expect.equal
                  (forgets [ ConditionAdded(tamId, Frightened, None) ])
                  [ DcsForgotten(Person tamId) ]
                  "condition"

              Expect.equal
                  (forgets [ TagSet(Item chestId, "open") ])
                  [ DcsForgotten(Thing chestId) ]
                  "a tag on the thing"

              Expect.equal (forgets [ ItemTransferred(chestId, HeldBy bramId) ]) [ DcsForgotten(Thing chestId) ] "taken"

              Expect.equal
                  (forgets [ TagSet(Location cliffFoot, "flooded") ])
                  [ DcsForgotten(Obstacles.way cliffFoot cave) ]
                  "a tag on either end of the way"

              Expect.equal
                  (forgets [ DescriptionUpdated(Character tamId, "wary now") ])
                  [ DcsForgotten(Person tamId) ]
                  "a new description"

              Expect.isEmpty
                  (forgets
                      [ TimeAdvanced 10
                        AttitudeChanged(wolfId, Hostile)
                        FactSet("tide", "rising")
                        Damaged(miraId, 2, Bludgeoning, "a slip", (mira' set).Hp) ])
                  "nothing that touches them"

              let after = Evolve.fold set (forgets [ AttitudeChanged(tamId, Hostile); TagSet(Item chestId, "open") ])
              Expect.equal (after.Dcs |> List.map _.Against) [ Obstacles.way cliffFoot cave ] "only the way is left"
          }

          test "a DC set again replaces the old one for that thing and kind" {
              let folded = Evolve.fold scene [ chestLock Hard; chestLock Medium ]
              Expect.equal (folded.Dcs |> List.map _.Difficulty) [ Medium ] "one DC, the newer"
          } ]
