/// A ready-made opening, for the server's "new story" default and for evals, until the Phase 2 wizard.
module RPGGen.Engine.Samples

open RPGGen.Core

let compass: Setup.OpeningSpec =
    { Bible =
        { Title = "The Silver Compass"
          Genre = "low fantasy on a cold northern coast"
          Tone = "warm and wry, with real danger"
          Magic = "rare, old and feared; folk charms work, spells are whispered about"
          Limits = "no gods walk the earth; no flying ships; the dead stay dead"
          ArtStyle =
            "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate" }
      StartName = "Cliff Foot"
      StartDescription =
        "A shingle beach under a slick black cliff. A ledge and a dark cave mouth sit forty feet up. An old ferry landing lies along the shore path; pine woods crowd the top of the beach."
      StartVisual = "grey shingle beach under a towering black cliff, cave mouth high up, pine woods, cold sea"
      Party =
        [ { Name = "Mira"
            Concept = "a quick, wary halfling rogue who owes the thieves' guild of Saltmarsh"
            Visual = "small halfling woman, short copper-red hair, freckles, green hooded cloak, brown leather jerkin, dagger at her belt"
            Description = "soaked to the skin and grumbling about it"
            Class = "rogue"
            Abilities = { Str = 8; Dex = 16; Con = 12; Int = 13; Wis = 12; Cha = 14 }
            Skills = [ Acrobatics; Athletics; Stealth; Perception ]
            Expertise = [ Stealth; Perception ]
            Gear =
              [ { Name = "Shortsword"; Kind = Weapon "shortsword"; Equip = true }
                { Name = "Dagger"; Kind = Weapon "dagger"; Equip = false }
                { Name = "Leather Armor"; Kind = Armor "leather-armor"; Equip = true }
                { Name = "Thieves' Tools"; Kind = Gear; Equip = false }
                { Name = "Rope"; Kind = Gear; Equip = false } ]
            GoldGp = 8 }
          { Name = "Bram"
            Concept = "a steady old soldier, a human fighter who left the king's wars to find his lost brother"
            Visual = "tall broad man in his forties, close-cropped grey beard, scar across his left eyebrow, dented steel breastplate over a blue tunic, round wooden shield"
            Description = "patient, watching the treeline"
            Class = "fighter"
            Abilities = { Str = 16; Dex = 12; Con = 14; Int = 10; Wis = 11; Cha = 10 }
            Skills = [ Athletics; Perception ]
            Expertise = []
            Gear =
              [ { Name = "Longsword"; Kind = Weapon "longsword"; Equip = true }
                { Name = "Breastplate"; Kind = Armor "breastplate"; Equip = true }
                { Name = "Shield"; Kind = Armor "shield"; Equip = true }
                { Name = "Lantern"; Kind = Gear; Equip = false } ]
            GoldGp = 12 } ]
      Weather = "cold rain off the sea"
      StartMinutes = 17 * 60 + 40 }

/// The smoke-test script (recorded as the `compass` cassette; changing it needs a re-record).
let smokeScript =
    [ "Mira looks around the beach for a way up to the cave, and Bram keeps an eye on the woods."
      "Mira climbs the slick cliff to the ledge while Bram holds the rope below."
      "Bram climbs up after her using the rope."
      "We go into the cave with Bram's lantern lit and search it."
      "Mira tries to pick the lock of anything locked she finds." ]
