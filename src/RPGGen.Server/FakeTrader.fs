/// The fake engine's trader (#328), for the trade screen and Playwright: a turn whose words name Hesper brings her and
/// her shop to where the party is. Core makes the person and stocks the shop. Words that name Osric bring an armourer whose
/// shop comes to light in the page's last steps, as in a real story.
module RPGGen.Server.FakeTrader

open System
open RPGGen.Core
open RPGGen.Engine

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

let private osric = CharacterId "osric-vane"

let private names (name: string) (input: string) = input.Contains(name, StringComparison.OrdinalIgnoreCase)

/// The fake engine's answer to what a person sells: only the armourer keeps a shop.
let sells: ShopStep.Ask =
    fun _ question _ _ ->
        let answer = if names "armourer" question then "SMITH" else "NOTHING"
        System.Threading.Tasks.Task.FromResult(Some(Map [ answer, 1.0 ]))

/// The events the player's words ask for: none for any other turn, or when the trader is already in the story.
let events (world: World) (input: string) : Event list =
    if names "osric" input && not (world.Characters.ContainsKey osric) then
        Decide.newNpc
            world
            { Name = "Osric Vane"
              Pronouns = Some Pronouns.He
              Concept = "an armourer with a cart of blades"
              Visual = "a broad man in a scorched apron"
              Description = "a broad man in a scorched apron, polishing a helmet"
              StatBlock = None
              Attitude = Indifferent
              Place = Place "here"
              Carrying = [] }
            world.PartyLocation
            osric
    elif world.Characters.ContainsKey hesper || not (names "hesper" input) then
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
        let shop = Trade.openShop (Rng.seeded 328UL) world General person

        arriving
        @ (own |> List.map ItemCreated)
        @ [ ShopSet(
                hesper,
                { shop with
                    Goods = own |> List.map _.Id }
            ) ]
