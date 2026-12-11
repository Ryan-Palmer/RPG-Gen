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
        [ test "what is here: things lying here and visible exits; no people or creatures" {
              let ids = Obstacles.here scene |> List.map _.Id
              Expect.equal ids [ theChest; theCave ] "things, exits"
              Expect.isFalse (ids |> List.contains theTam) "not Old Tam"
              Expect.isFalse (ids |> List.contains (ObstacleId "wolf")) "not the wolf"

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
              Expect.equal
                  (Obstacles.offered scene (picks Medium) |> List.map _.Id)
                  [ theChest; theCave ]
                  "a skill check: what is here"

              let forces = check bramId "Bram forces it" (AbilityCheck Strength) Medium None
              Expect.equal (Obstacles.offered scene forces).Length 2 "an ability check too"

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
              Expect.equal (Obstacles.tie offered "old-tam") None "a person is never offered"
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

          test "code refuses a tie to anything not here, to a person and on a save" {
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

              Expect.equal (difficultyOf person.Head) (Medium, None) "a person"
              Expect.isEmpty (run scene person).World.Dcs "and nothing stored for them"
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
