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
                  ValueCp = None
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
                    Ops = [ torches; ChangeGold(mira, -50) ] }

            Resolve.attempt (ResolveTests.context ()) world mechanics [ page ] "Done." answer

        let priced narration = (attempt "" narration).Dropped

        Expect.isEmpty (priced "\"Five silver for the lot,\" says the smith.") "the agreed price"
        Expect.equal (priced "The smith nods.") [ "pricefixed", ChangeGold(mira, -50) ] "none agreed"

        Expect.isTrue
            (attempt "Five silver, and no lower." "The smith nods.").SumChanged
            "the reply names the old price"

        Expect.isFalse (attempt "Keep them dry." "The smith nods.").SumChanged "it names none"
    }
