/// The fake engine's trader (#328), for the trade screen and Playwright: a turn whose words name Hesper brings her and
/// her shop to where the party is. Core makes the person and stocks the shop.
module RPGGen.Server.FakeTrader

open System
open RPGGen.Core

let private hesper = CharacterId "hesper-pell"

/// Her own things: the only ones of their kind.
let private own =
    [ "The Pilot's Glass", 3000, "One lens is cracked. The pilot who pawned it said he had seen enough."
      "A Stubborn Compass", 1200, "It points a little west of north, always, and nobody has gone to see why." ]
    |> List.map (fun (name, worth, description) ->
        { Id = ItemId(Slug.ofName name)
          Name = name
          Kind = Treasure worth
          Description = description
          Holder = HeldBy hesper
          Quantity = 1
          Tags = Set.empty })

/// The events the player's words ask for: none for any other turn, or when she is already in the story.
let events (world: World) (input: string) : Event list =
    if
        world.Characters.ContainsKey hesper
        || not (input.Contains("hesper", StringComparison.OrdinalIgnoreCase))
    then
        []
    else
        let arriving =
            Decide.newNpc
                world
                { Name = "Hesper Pell"
                  Pronouns = Some Pronouns.She
                  Concept = "a chandler who sells to anyone with gold"
                  Visual = "a woman in a white cap with a magnifying lens on a cord"
                  Description = "a chandler with a white cap and a sharp eye"
                  StatBlock = None
                  Attitude = Indifferent
                  Place = Place "here"
                  Carrying = [] }
                world.PartyLocation
                hesper

        let person = (Evolve.fold world arriving).Characters[hesper]
        // The same shop every time.
        let shop = Trade.openShop (Rng.seeded 328UL) world person

        arriving
        @ (own |> List.map ItemCreated)
        @ [ ShopSet(
                hesper,
                { shop with
                    Goods = own |> List.map _.Id }
            ) ]
