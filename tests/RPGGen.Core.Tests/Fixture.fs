/// A small story used across the tests: Mira (halfling rogue) and Bram (human fighter) at the cliff foot,
/// with a cave above, Old Tam the ferryman, and a wolf.
module RPGGen.Core.Tests.Fixture

open RPGGen.Core

let bible: WorldBible =
    { Title = "The Silver Compass"
      Genre = "low fantasy"
      Tone = "warm, perilous"
      Magic = "rare and feared"
      Limits = "no gods walk the earth"
      ArtStyle = "engraving" }

let mira: Setup.PcSpec =
    { Name = "Mira"
      Concept = "halfling rogue"
      Visual = "small halfling woman, copper-red hair, green hooded cloak"
      Description = "quick and wary"
      Class = "rogue"
      Abilities = { Str = 8; Dex = 16; Con = 12; Int = 13; Wis = 12; Cha = 14 }
      Skills = [ Acrobatics; Athletics; Stealth; Perception ]
      Expertise = [ Stealth; Perception ]
      Gear =
        [ { Name = "Shortsword"; Kind = Weapon "shortsword"; Equip = true }
          { Name = "Leather Armor"; Kind = Armor "leather-armor"; Equip = true }
          { Name = "Rope"; Kind = Gear; Equip = false } ]
      GoldGp = 8 }

let bram: Setup.PcSpec =
    { Name = "Bram"
      Concept = "human fighter"
      Visual = "tall grey-bearded man, steel breastplate, round shield"
      Description = "steady"
      Class = "fighter"
      Abilities = { Str = 16; Dex = 12; Con = 14; Int = 10; Wis = 11; Cha = 10 }
      Skills = [ Athletics; Perception ]
      Expertise = []
      Gear =
        [ { Name = "Longsword"; Kind = Weapon "longsword"; Equip = true }
          { Name = "Chain Mail"; Kind = Armor "chain-mail"; Equip = true }
          { Name = "Shield"; Kind = Armor "shield"; Equip = true } ]
      GoldGp = 4 }

let opening: Setup.OpeningSpec =
    { Bible = bible
      StartName = "Cliff Foot"
      StartDescription = "a shingle beach under a slick cliff"
      StartVisual = "grey cliff, shingle, cold sea"
      Party = [ mira; bram ]
      Weather = "cold rain"
      StartMinutes = 17 * 60 + 40 }

let ok =
    function
    | Ok v -> v
    | Error e -> failwithf "%A" e

let openingEvents = Setup.opening opening |> ok

let ctx rolls : Decide.Ctx =
    { Rng = Rng.fixedRolls rolls
      AttackedThisPage = Set.empty }

let apply (w: World) ops =
    let w', events, rejected = Decide.applyOps (ctx [ 4 ]) w ops

    match rejected with
    | [] -> w', events
    | r -> failwithf "rejected: %A" r

let npc name statBlock : Op =
    CreateCharacter
        { Name = name
          Concept = name
          Visual = name
          Description = name
          StatBlock = statBlock
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

/// Opening + a cave connected above + Old Tam + a wolf.
let world, setupEvents =
    let w0 = Evolve.fold Evolve.empty openingEvents

    let w, events =
        apply
            w0
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "dark cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the slick rock"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              npc "Old Tam" None
              npc "Wolf" (Some "wolf") ]

    w, openingEvents @ events

let mira' (w: World) = w.Characters[CharacterId "mira"]
let bram' (w: World) = w.Characters[CharacterId "bram"]
let wolf (w: World) = w.Characters[CharacterId "wolf"]
