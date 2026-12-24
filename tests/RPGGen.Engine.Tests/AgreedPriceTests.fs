/// A price agreed on the last page reaches the rule that sets SRD prices (#324; the rule itself: Core's RulingsTests).
module RPGGen.Engine.Tests.AgreedPriceTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

[<Tests>]
let tests =
    test "an agreed price stands in the resolve step; without one the list price is charged (#324)" {
        let mira = CharacterId "mira"

        let torches =
            CreateItem
                { Name = "Torch"
                  Description = ""
                  Category = ItemCategory.Gear
                  SrdKey = Some "torch"
                  Worth = None
                  Destination = Destination "mira"
                  Quantity = 6 }

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let priced (narration: string) =
            let page = { blank 1 with Narration = narration }

            let answer =
                { ResolveTests.resolution with
                    Ops = [ torches; ChangeGold(mira, -5) ] }

            (Resolve.attempt (ResolveTests.context ()) world mechanics [ page ] "Done." answer).Dropped

        Expect.isEmpty (priced "\"Five gold for the lot,\" says the smith.") "the agreed price"
        Expect.equal (priced "The smith nods.") [ "pricefixed", ChangeGold(mira, -5) ] "none agreed"
    }

[<Tests>]
let sale =
    test "a sale above the list price is brought down in the resolve step, and the page is told the sum (#329)" {
        let mira, tam = CharacterId "mira", CharacterId "old-tam"

        let dagger =
            world.Items.Values
            |> Seq.find (fun item -> item.Holder = HeldBy mira && (Srd.listed item.Name).IsSome)

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let answer =
            { ResolveTests.resolution with
                Ops = [ TransferItem(dagger.Id, Destination "old-tam"); ChangeGold(mira, 90) ] }

        let attempt =
            Resolve.attempt
                (ResolveTests.context ())
                world
                mechanics
                []
                $"Mira sells the {dagger.Name} to Old Tam."
                answer

        let price = Promises.price dagger |> Option.get
        Expect.equal attempt.Dropped [ "pricefixed", ChangeGold(mira, 90) ] "as the Resolver wrote it"
        Expect.contains attempt.Resolution.Ops (ChangeGold(mira, price)) "the list price"
        Expect.isEmpty attempt.Rejected "nothing refused"

        for text in [ attempt.Resolution.Beat; attempt.Resolution.Summary ] do
            Expect.stringContains text $"The sale brings {price} gold in all" "told"

        Expect.isTrue (world.Characters.ContainsKey tam) "the buyer is here"
    }

[<Tests>]
let shopkeeper =
    test "a sale in words to a shopkeeper brings the counter's price, and the shop keeps the thing (#328)" {
        let mira, tam = CharacterId "mira", CharacterId "old-tam"

        let shop: Shop =
            { Stock = Map.empty
              Goods = []
              Till = 60
              Mood = Plain
              Haggled = None }

        let world = Evolve.fold world [ ShopSet(tam, shop) ]

        let dagger =
            world.Items.Values
            |> Seq.find (fun item -> item.Holder = HeldBy mira && (Srd.listed item.Name).IsSome)

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let answer =
            { ResolveTests.resolution with
                Ops = [ TransferItem(dagger.Id, Destination "old-tam"); ChangeGold(mira, 90); ChangeGold(tam, -90) ] }

        let attempt =
            Resolve.attempt
                (ResolveTests.context ())
                world
                mechanics
                []
                $"Mira sells the {dagger.Name} to Old Tam."
                answer

        let price = Srd.listed dagger.Name |> Option.get |> Srd.salePrice dagger.Quantity
        Expect.contains attempt.Resolution.Ops (ChangeGold(mira, price)) "half the list price"
        Expect.isEmpty attempt.Rejected "nothing refused, though his own purse is empty"
        Expect.equal attempt.World.Characters[tam].Purse world.Characters[tam].Purse "the till pays, not his purse"
        Expect.equal attempt.World.Shops[tam].Till (60 - price) "out of the till"
        Expect.equal attempt.World.Shops[tam].Goods [ dagger.Id ] "on the shelf"
        Expect.equal (Evolve.fold world attempt.Events) attempt.World "the events tell all of it"
    }
