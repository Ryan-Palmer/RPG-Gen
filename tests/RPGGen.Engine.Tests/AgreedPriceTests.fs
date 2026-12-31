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

        let attempt says (narration: string) =
            let page = { blank 1 with Narration = narration }

            let answer =
                { ResolveTests.resolution with
                    Reply =
                        Some
                            { Who = ReplierId "old-tam"
                              Says = says }
                    Ops = [ torches; ChangeGold(mira, -5) ] }

            Resolve.attempt (ResolveTests.context ()) world mechanics [ page ] [] "Done." answer

        let priced narration = (attempt "" narration).Dropped

        Expect.isEmpty (priced "\"Five gold for the lot,\" says the smith.") "the agreed price"
        Expect.equal (priced "The smith nods.") [ "pricefixed", ChangeGold(mira, -5) ] "none agreed"

        Expect.isTrue (attempt "Five gold, and no lower." "The smith nods.").SumChanged "the reply names the old price"

        Expect.isFalse (attempt "Keep them dry." "The smith nods.").SumChanged "it names none"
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
                Reply =
                    Some
                        { Who = ReplierId "old-tam"
                          Says = "Ninety gold, and a bargain." }
                Ops = [ TransferItem(dagger.Id, Destination "old-tam"); ChangeGold(mira, 90) ] }

        let attempt =
            Resolve.attempt
                (ResolveTests.context ())
                world
                mechanics
                []
                []
                $"Mira sells the {dagger.Name} to Old Tam."
                answer

        let price = Promises.price dagger |> Option.get
        Expect.equal attempt.Dropped [ "pricefixed", ChangeGold(mira, 90) ] "as the Resolver wrote it"
        Expect.contains attempt.Resolution.Ops (ChangeGold(mira, price)) "the list price"
        Expect.isEmpty attempt.Rejected "nothing refused"

        for text in [ attempt.Resolution.Beat; attempt.Resolution.Summary ] do
            Expect.stringContains text $"The sale brings {price} gold in all" "told"

        Expect.isTrue attempt.SumChanged "so the reply that names the old sum is not told"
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

[<Tests>]
let shopReply =
    test "a reply over a shop's counter is told unless the sale was changed under it (#379, #328)" {
        let mira, tam = CharacterId "mira", CharacterId "old-tam"

        let dagger =
            world.Items.Values
            |> Seq.find (fun item -> item.Holder = HeldBy mira && (Srd.listed item.Name).IsSome)

        let price = Srd.listed dagger.Name |> Option.get |> Srd.salePrice dagger.Quantity

        let changed till says gold =
            let shop: Shop =
                { Stock = Map.empty
                  Goods = []
                  Till = till
                  Mood = Plain
                  Haggled = None }

            let world = Evolve.fold world [ ShopSet(tam, shop) ]

            let mechanics: Mechanics.Outcome =
                { World = world
                  Rolls = []
                  Events = []
                  Attacked = Set.empty
                  Rested = false
                  Played = [] }

            let answer =
                { ResolveTests.resolution with
                    Reply =
                        Some
                            { Who = ReplierId "old-tam"
                              Says = says }
                    Ops = [ TransferItem(dagger.Id, Destination "old-tam"); ChangeGold(mira, gold) ] }

            let input = $"Mira sells the {dagger.Name} to Old Tam."
            (Resolve.attempt (ResolveTests.context ()) world mechanics [] [] input answer).SumChanged

        Expect.isFalse (changed 60 $"{price} gold, and we are done." price) "the honest price is told"
        Expect.isTrue (changed 60 "Ninety gold, and a bargain." 90) "the sum was brought down"

        for says in [ "Ninety crowns for it."; "Ninety pieces of gold."; "Two thousand gold!"; "90 for it, no more." ] do
            Expect.isTrue (changed 60 says 90) $"a sum however it is said: {says}"

        Expect.isFalse (changed 60 "A fine edge on it." 90) "it names no sum"
        Expect.isTrue (changed 0 "I'll take it." price) "nothing was bought"
    }

[<Tests>]
let looseTalk =
    test "a reply lets a hero's thing go only when it names the thing, not by loose words (#379, #284, #457)" {
        let mira = CharacterId "mira"

        let dagger =
            world.Items.Values
            |> Seq.find (fun item -> item.Holder = HeldBy mira && (Srd.listed item.Name).IsSome)

        let other = world.Party |> List.find ((<>) mira)

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let holder says target =
            let answer =
                { ResolveTests.resolution with
                    Beat = "Old Tam shrugs."
                    Reply =
                        Some
                            { Who = ReplierId "old-tam"
                              Says = says }
                    Ops = [ TransferItem(dagger.Id, Destination target) ] }

            let attempt =
                Resolve.attempt
                    (ResolveTests.context ())
                    world
                    mechanics
                    []
                    []
                    "Mira asks Old Tam about the tide."
                    answer

            attempt.World.Items[dagger.Id].Holder

        for target in [ "old-tam"; Id.character other ] do
            for says in [ "I have told you everything I know."; "All I have is this net."; "Steel will not help you." ] do
                Expect.equal (holder says target) (HeldBy mira) $"{says} ({target})"

        Expect.equal (holder "I will keep that dagger until noon." "old-tam") (HeldBy(CharacterId "old-tam")) "named"
    }

[<Tests>]
let longerName =
    test "a ware by a longer name at too dear a sum is the shop's own, once the price is put right" {
        let mira, tam = CharacterId "mira", CharacterId "old-tam"

        let world =
            Evolve.fold
                world
                [ GoldChanged(mira, 60)
                  ShopSet(
                      tam,
                      { Stock = Map [ "dagger", 6; "torch", 1 ]
                        Goods = []
                        Till = 100
                        Mood = Plain
                        Haggled = None }
                  ) ]

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let bought (narration: string) name sum =
            let answer =
                { ResolveTests.resolution with
                    Ops =
                        [ ChangeGold(mira, -sum)
                          CreateItem
                              { Name = name
                                Description = "A well-balanced blade."
                                Category = ItemCategory.Weapon
                                SrdKey = Some "dagger"
                                Worth = Some sum
                                Destination = Destination "mira"
                                Quantity = 1 } ] }

            let page = { blank 1 with Narration = narration }

            let attempt =
                Resolve.attempt
                    (ResolveTests.context ())
                    world
                    mechanics
                    [ page ]
                    []
                    "Mira buys one of the daggers."
                    answer

            let shop = attempt.World.Shops[tam]

            let names =
                attempt.World.Items.Values
                |> Seq.filter (fun item -> item.Holder = HeldBy mira && not (world.Items.ContainsKey item.Id))
                |> Seq.map _.Name
                |> List.ofSeq

            shop.Stock.TryFind "dagger",
            shop.Till,
            names,
            attempt.World.Characters[mira].Purse - world.Characters[mira].Purse

        for name, sum in [ "Dagger", 2; "Steel Dagger", 2; "Steel Dagger", 5 ] do
            Expect.equal (bought "" name sum) (Some 5, 102, [ "Dagger" ], -2) $"{name} for {sum}"

        Expect.equal
            (bought "\"Forty gold for the ornate one,\" says the smith." "Ornate Dagger" 40)
            (Some 6, 100, [ "Ornate Dagger" ], -40)
            "one that he offered at its own price is another thing"
    }
