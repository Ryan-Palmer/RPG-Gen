/// What a fight leaves behind (docs/design/after-fight-read.md): the fallen and their things, those who live, and what is paid for them.
module RPGGen.Core.Tests.AfterFightTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, private bramId = CharacterId "mira", CharacterId "bram"
let private firstId, private secondId = CharacterId "corbin", CharacterId "marl"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

/// Two bandits, each with a scimitar, a light crossbow and leather armour.
let private met = fst (apply world [ npc "Corbin" (Some "bandit"); npc "Marl" (Some "bandit") ])

let private dead =
    fun (foe: Character) ->
        { foe with
            Life = Dead
            Hp = { foe.Hp with Current = 0 } }

let private fallen = met |> update firstId dead |> update secondId dead

let private settledOn (current: World) said ops =
    let applied =
        Decide.applyInOrder
            { ctx [ 4 ] with
                Denials =
                    Some
                        { Denials.ofPage current [] with
                            Said = said } }
            current
            ops

    Expect.isEmpty applied.Rejected "nothing to repair"
    applied.World

let private weapon name key destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Weapon
          SrdKey = Some key
          Worth = None
          Destination = Destination destination
          Quantity = 1 }

let private crossbow = weapon "Light Crossbow" "light-crossbow"

/// Who has a light crossbow, in order of their ids.
let private crossbows (current: World) =
    current.Items.Values
    |> Seq.filter (fun item -> item.Name = "Light Crossbow")
    |> Seq.map _.Holder
    |> Seq.sort
    |> Seq.toList

let private fought = [ firstId; secondId ]

let private fightOver (current: World) foes =
    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order =
                  [ for id in miraId :: bramId :: foes do
                        { Id = id
                          Side = (if List.contains id foes then FoeSide else PartySide)
                          Initiative = 10
                          Zone = None } ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private xpOf events =
    events
    |> List.sumBy (function
        | XpGained(who, amount) when who = miraId -> amount
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "what a fight leaves behind"
        [ test "of two fallen with a crossbow each, one gives up theirs" {
              Expect.equal
                  (crossbows (settledOn fallen "Mira takes a crossbow from the bodies." [ crossbow "mira" ]))
                  (List.sort [ HeldBy secondId; HeldBy miraId ])
                  "no third one"

              Expect.equal
                  (crossbows (settledOn fallen "We take both crossbows." [ crossbow "mira"; crossbow "bram" ]))
                  (List.sort [ HeldBy bramId; HeldBy miraId ])
                  "one for each"

              Expect.equal
                  (crossbows (settledOn fallen "We search the bodies." [ crossbow "mira"; crossbow "bram" ]))
                  (List.sort [ HeldBy bramId; HeldBy miraId ])
                  "one for each, unasked"
          }

          test "a crossbow of the living stays theirs, and one lying there counts with those of the dead" {
              let mine (current: World) =
                  current.Items.Values |> Seq.filter (fun item -> item.Name = "Light Crossbow") |> Seq.length

              let oneLives = met |> update firstId dead
              let after = settledOn oneLives "Mira takes a crossbow." [ crossbow "mira" ]
              Expect.equal (mine after) 3 "which is meant is not known: as the answer wrote it"

              let theirs = World.itemsHeldBy secondId fallen |> List.find (fun item -> item.Name = "Light Crossbow")

              let dropped =
                  { fallen with
                      Items =
                          fallen.Items.Add(
                              theirs.Id,
                              { theirs with
                                  Holder = InLocation fallen.PartyLocation }
                          ) }

              let after = settledOn dropped "Mira takes a crossbow." [ crossbow "mira" ]
              Expect.equal (mine after) 2 "no third one"
          }

          test
              "a crossbow that may be another one stays as the answer wrote it, and whom the words name gives up theirs" {
              let count (current: World) = (crossbows current).Length

              let up = MoveParty(LocationId "ledge-cave")

              Expect.equal
                  (count (settledOn fallen "We climb up and open the chest there." [ up; crossbow "mira" ]))
                  3
                  "found in the cave"

              for said in [ "Mira finds another crossbow in a rack."; "Old Tam gives Mira a crossbow." ] do
                  Expect.equal (count (settledOn fallen said [ crossbow "mira" ])) 3 said

              Expect.equal
                  (crossbows (settledOn fallen "Mira takes Marl's crossbow." [ crossbow "mira" ]))
                  (List.sort [ HeldBy firstId; HeldBy miraId ])
                  "Marl's, not Corbin's"
          }

          test "a search is told what the body still has, and nothing else is" {
              let told said beat = Fallen.left fallen fallen said beat

              let all =
                  [ "Corbin's leather armor, light crossbow and scimitar are still there to be taken."
                    "Marl's leather armor, light crossbow and scimitar are still there to be taken." ]

              Expect.equal (told "Mira searches the bodies." "She finds nothing of value.") all "both"
              Expect.equal (told "Mira searches Marl." "She finds nothing of value.") [ all[1] ] "the one named"
              Expect.isEmpty (told "Mira searches the bodies." "Two scimitars lie by them.") "the page has told of arms"
              Expect.isEmpty (told "Mira does not search the bodies." "They walk on.") "no search"
              Expect.isEmpty (told "Mira searches the cave." "It is dry.") "somewhere else"
              Expect.isEmpty (told "Mira searches the cave for signs of Marl." "It is dry.") "that is what for"
              Expect.equal (told "Mira searches for coins on Marl." "None.") [ all[1] ] "on him"

              Expect.equal (told "Mira searches the bodies." "Nothing, in the fading light.") all "no crossbow"

              for said in
                  [ "We go through the door and leave the dead behind."
                    "Mira searches her own pockets."
                    "We search the remains of the camp."
                    "We search the hut, but leave the dead in peace." ] do
                  Expect.isEmpty (told said "It rains.") said

              Expect.isEmpty (told "Mira shares out the loot." "Each has some.") "no search"
              Expect.isEmpty (Fallen.left met met "Mira searches Marl." "He scowls.") "he lives"

              let hidden =
                  { fallen with
                      Items =
                          fallen.Items
                          |> Map.map (fun _ item ->
                              if item.Holder = HeldBy secondId then
                                  { item with
                                      Tags = item.Tags.Add "hidden" }
                              else
                                  item) }

              Expect.isEmpty (Fallen.left hidden hidden "Mira searches Marl." "Nothing.") "never a hidden thing"
          }

          test "one spared is paid for once, and one killed after it is not paid again" {
              let spared =
                  met
                  |> update firstId (fun foe ->
                      { foe with
                          Attitude = Indifferent
                          Hp = { foe.Hp with Current = 1 }
                          Conditions = foe.Conditions.Add(Unconscious, None) })

              let first = Xp.endOfFight (fightOver spared [ firstId ]) (fightOver spared [ firstId ]).Combat.Value
              Expect.isGreaterThan (xpOf first) 0 "paid"
              let later = Evolve.fold spared first |> update firstId dead
              let again = fightOver later [ firstId ]
              Expect.equal (xpOf (Xp.endOfFight again again.Combat.Value)) 0 "not twice"
          }

          test "captors are paid for only once they are beaten" {
              let down id =
                  [ LifeChanged(id, Down)
                    ConditionAdded(id, Unconscious, None)
                    DeathSaveRolled(id, DeathSaves.stable) ]

              let guarded = fst (apply world [ npc "Guard" (Some "guard") ])
              let guardId = CharacterId "guard"

              let lost =
                  Evolve.fold guarded (AttitudeChanged(guardId, Hostile) :: List.collect down [ miraId; bramId ])

              let aftermath = Expect.wantSome (Aftermath.after (fun _ -> true) 7UL 3 lost) "an aftermath"
              let taken = Evolve.fold lost aftermath.Events
              Expect.isTrue aftermath.Kind.IsCaptured "captured"
              Expect.equal taken.Characters[guardId].Attitude Indifferent "no longer fighting"
              Expect.equal (xpOf aftermath.Events + xpOf (Rulings.overcomeXp lost taken [])) 0 "nothing for that"
              Expect.isFalse (taken.PaidFoes.Contains guardId) "still to be paid for"

              let beaten = fightOver (update guardId dead taken) [ guardId ]
              Expect.isGreaterThan (xpOf (Xp.endOfFight beaten beaten.Combat.Value)) 0 "beaten later"
          }

          test "one who fled is paid for once, and what they hold stays theirs where they went" {
              let away = LocationId "ledge-cave"
              let sword = World.itemsHeldBy bramId met |> List.find _.Kind.IsWeapon |> _.Id
              let robbed = Evolve.fold met [ ItemTransferred(sword, HeldBy firstId); CharacterMoved(firstId, away) ]
              let current = fightOver robbed []

              let fight =
                  { current.Combat.Value with
                      Fled = Some [ firstId ] }

              let first = Xp.endOfFight current fight
              Expect.isGreaterThan (xpOf first) 0 "paid"
              Expect.equal robbed.Items[sword].Holder (HeldBy firstId) "still theirs"

              let caught =
                  Evolve.fold current (first @ [ PartyMoved(away, [ miraId; bramId ]) ]) |> update firstId dead

              let again = fightOver caught [ firstId ]
              Expect.equal (xpOf (Xp.endOfFight again again.Combat.Value)) 0 "not twice"
              Expect.isTrue (World.present caught |> List.exists (fun one -> one.Id = firstId)) "found there"
              let back = settledOn caught "Bram takes back his longsword." [ TransferItem(sword, Destination "bram") ]
              Expect.equal back.Items[sword].Holder (HeldBy bramId) "had back"
          }

          test "bodies and what is on them are there when the party comes back" {
              let away = settledOn fallen "We climb up to the cave." [ MoveParty(LocationId "ledge-cave") ]
              let back = settledOn away "We go back down." [ MoveParty fallen.PartyLocation ]

              for foe in fought do
                  Expect.equal back.Characters[foe].Location back.PartyLocation "there"

                  Expect.equal
                      (World.itemsHeldBy foe back |> List.map _.Id)
                      (World.itemsHeldBy foe fallen |> List.map _.Id)
                      "with their things"
          }

          test "somebody who lies knocked out keeps nothing from open hands" {
              let out =
                  met
                  |> update firstId (fun foe ->
                      { foe with
                          Attitude = Indifferent
                          Hp = { foe.Hp with Current = 1 }
                          Conditions = foe.Conditions.Add(Unconscious, None) })

              let out =
                  { out with
                      PaidFoes = Set.singleton firstId }

              for intent in
                  [ "takes his scimitar"; "takes his blade and his purse"; "ties his hands and takes his purse" ] do
                  let order: PlannedAction =
                      { Actor = miraId
                        Intent = intent
                        Kind = Contest(SkillCheck SleightOfHand, firstId, SkillCheck Perception) }

                  Expect.isTrue (Mechanics.settleTrivial out order).Kind.IsNoRoll intent

              let locked: PlannedAction =
                  { Actor = miraId
                    Intent = "takes her picks and opens the locked box chained to his belt"
                    Kind = Contest(SkillCheck SleightOfHand, firstId, SkillCheck Perception) }

              Expect.isFalse (Mechanics.settleTrivial out locked).Kind.IsNoRoll "a lock is a lock"
          }

          test "a prisoner goes where the answer takes them, whichever op is first" {
              let out =
                  met
                  |> update firstId (fun foe ->
                      { foe with
                          Attitude = Indifferent
                          Conditions = foe.Conditions.Add(Unconscious, None) })

              let cave = LocationId "ledge-cave"
              let party = MoveParty cave
              let him = MoveCharacter(firstId, Place "ledge-cave")

              for ops in [ [ party; him ]; [ him; party ] ] do
                  Expect.equal
                      (settledOn out "We drag Corbin up to the cave." ops).Characters[firstId].Location
                      cave
                      "with them"
          } ]
