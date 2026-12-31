/// What the resolve step mends in an answer's events before the page keeps them: a thing written twice (#545) and a weapon
/// thrown with no fight on (#554).
module RPGGen.Engine.Tests.OneThingPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private porter =
    CreateCharacter
        { Name = "Porter"
          Pronouns = Some Pronouns.He
          Concept = "a porter"
          Visual = "a broad man"
          Description = "sweating"
          StatBlock = None
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [ "heavy-crate" ] }

let private crate =
    CreateItem
        { Name = "Heavy Crate"
          Description = "A large, wooden crate."
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination "here"
          Quantity = 1 }

let private sword =
    world.Items.Values
    |> Seq.find (fun item -> item.Name = "Shortsword" && item.Holder = HeldBy(CharacterId "mira"))

let private toGround = TransferItem(sword.Id, Destination "here")

let private judged actions beat ops =
    let mechanics: Mechanics.Outcome =
        { World = world
          Rolls = []
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = [] }

    let answer =
        { ResolveTests.resolution with
            Beat = beat
            Reply = None
            Ops = ops }

    let attempt = Resolve.attempt (ResolveTests.context ()) world mechanics [] actions "We wait." answer

    Expect.equal attempt.Resolution.Ops (AnswerSlips.mend world ops) "the ops stand as written, but for an id as a name"
    Expect.isEmpty attempt.Rejected "nothing to repair"
    Expect.isEmpty attempt.Dropped "nothing dropped"

    let stored = Evolve.fold world attempt.Events
    Expect.equal stored.Items attempt.World.Items "the events that are stored give the same things"
    Expect.equal stored.Lying attempt.World.Lying "and the same weapons on the ground"
    attempt

let private crates (attempt: Resolve.Attempt) =
    attempt.World.Items.Values
    |> Seq.filter (fun item -> Slug.ofName item.Name = "heavy-crate")
    |> Seq.map _.Holder
    |> Seq.toList

let private throws: PlannedAction =
    { Actor = CharacterId "mira"
      Intent = "Mira hurls her shortsword at the thing in the dark"
      Kind = Impossible "nobody is there" }

let private flies = "Mira's shortsword flies into the dark and clatters on the stones."

let private flung (attempt: Resolve.Attempt) = attempt.Events |> List.filter _.IsWeaponThrown

[<Tests>]
let tests =
    testList
        "what the resolve step mends in an answer's events"
        [ test "a crate that a new porter carries is on the page once, in his hands (#545)" {
              let attempt = judged [] ResolveTests.resolution.Beat [ crate; porter ]
              Expect.equal (crates attempt) [ HeldBy(CharacterId "porter") ] "one crate"
              Expect.isEmpty (flung attempt) "nothing was thrown"
          }

          test "a weapon that a hero throws with no fight on lies there, and is in hand on the next page (#554)" {
              let attempt = judged [ throws ] flies [ toGround ]
              Expect.equal attempt.World.Items[sword.Id].Holder (InLocation world.PartyLocation) "on the ground"
              Expect.equal (flung attempt) [ WeaponThrown sword.Id ] "marked once"

              let next = Evolve.fold attempt.World (Throws.returned attempt.World)
              Expect.equal next.Items[sword.Id].Holder sword.Holder "in hand again"
          }

          test "one that is only laid down is not marked, and stays there (#554)" {
              let lays =
                  { throws with
                      Intent = "Mira lays her shortsword on the altar" }

              let attempt = judged [ lays ] "Mira's shortsword lies on the altar." [ toGround ]
              Expect.isEmpty (flung attempt) "no mark"
              Expect.isEmpty (Throws.returned attempt.World) "it stays"
          }

          test "both in one answer: neither mend undoes the other" {
              let attempt = judged [ throws ] flies [ crate; toGround; porter ]
              Expect.equal (crates attempt) [ HeldBy(CharacterId "porter") ] "one crate"
              Expect.equal (flung attempt) [ WeaponThrown sword.Id ] "and the throw is marked"
          } ]
