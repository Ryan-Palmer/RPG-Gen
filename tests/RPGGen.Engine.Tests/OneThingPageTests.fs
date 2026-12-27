/// #545 in the resolve step: what the page keeps of a thing written twice.
module RPGGen.Engine.Tests.OneThingPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

[<Tests>]
let tests =
    test "a crate that a new porter carries is on the page once, in his hands, and no op is refused or dropped (#545)" {
        let porter =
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

        let crate =
            CreateItem
                { Name = "Heavy Crate"
                  Description = "A large, wooden crate."
                  Category = ItemCategory.Gear
                  SrdKey = None
                  Worth = None
                  Destination = Destination "here"
                  Quantity = 1 }

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let answer =
            { ResolveTests.resolution with
                Reply = None
                Ops = [ crate; porter ] }

        let attempt = Resolve.attempt (ResolveTests.context ()) world mechanics [] [] "We wait." answer

        let crates =
            attempt.World.Items.Values
            |> Seq.filter (fun item -> Slug.ofName item.Name = "heavy-crate")
            |> Seq.map _.Holder
            |> Seq.toList

        Expect.equal crates [ HeldBy(CharacterId "porter") ] "one crate"
        Expect.equal attempt.Resolution.Ops [ crate; porter ] "the ops stand as written"
        Expect.isEmpty attempt.Rejected "nothing to repair"
        Expect.isEmpty attempt.Dropped "nothing dropped"

        Expect.equal
            (Evolve.fold world attempt.Events).Items
            attempt.World.Items
            "the events that are stored give the same things"
    }
