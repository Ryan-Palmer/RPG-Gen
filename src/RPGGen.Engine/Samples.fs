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
            Pronouns = Some Pronouns.She
            Concept = "a quick, wary halfling rogue who owes the thieves' guild of Saltmarsh"
            Visual =
              "small halfling woman, short copper-red hair, freckles, green hooded cloak, brown leather jerkin, dagger at her belt"
            Description = "soaked to the skin and grumbling about it"
            Class = "rogue"
            Abilities =
              { Str = 8
                Dex = 16
                Con = 12
                Int = 13
                Wis = 12
                Cha = 14 }
            Skills = [ Acrobatics; Athletics; Stealth; Perception ]
            Expertise = [ Stealth; Perception ]
            Gear =
              [ { Name = "Shortsword"
                  Kind = Weapon "shortsword"
                  Count = 1
                  Equip = true }
                { Name = "Dagger"
                  Kind = Weapon "dagger"
                  Count = 1
                  Equip = false }
                { Name = "Leather Armor"
                  Kind = Armor "leather-armor"
                  Count = 1
                  Equip = true }
                { Name = "Thieves' Tools"
                  Kind = Gear
                  Count = 1
                  Equip = false }
                { Name = "Rope"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 8 }
          { Name = "Bram"
            Pronouns = Some Pronouns.He
            Concept = "a steady old soldier, a human fighter who left the king's wars to find his lost brother"
            Visual =
              "tall broad man in his forties, close-cropped grey beard, scar across his left eyebrow, dented steel breastplate over a blue tunic, round wooden shield"
            Description = "patient, watching the treeline"
            Class = "fighter"
            Abilities =
              { Str = 16
                Dex = 12
                Con = 14
                Int = 10
                Wis = 11
                Cha = 10 }
            Skills = [ Athletics; Perception ]
            Expertise = []
            Gear =
              [ { Name = "Longsword"
                  Kind = Weapon "longsword"
                  Count = 1
                  Equip = true }
                { Name = "Breastplate"
                  Kind = Armor "breastplate"
                  Count = 1
                  Equip = true }
                { Name = "Shield"
                  Kind = Armor "shield"
                  Count = 1
                  Equip = true }
                { Name = "Lantern"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 12 } ]
      Weather = "cold rain off the sea"
      StartMinutes = 17 * 60 + 40
      Brief = None
      Given = []
      Nearby = [] }

let drownedBell: Setup.OpeningSpec =
    { Bible =
        { Title = "The Drowned Bell"
          Genre = "canal-city intrigue in a decaying merchant republic"
          Tone = "foggy, sly and melancholy, with sudden knives"
          Magic = "scholarly and licensed; unlicensed casting is a crime; relics of the drowned saints are real"
          Limits = "no resurrection; no teleportation; the Doge's law reaches every canal"
          ArtStyle =
            "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate" }
      StartName = "Saint Orla's Steps"
      StartDescription =
        "Worn marble steps run down into black canal water beside a shuttered chapel. Gondolas knock at their moorings. Across the water stands the customs house; an alley leads off toward the fish market."
      StartVisual = "marble steps into a misty canal, shuttered chapel, moored gondolas, customs house across the water"
      Party =
        [ { Name = "Ysolde"
            Pronouns = Some Pronouns.She
            Concept = "a human cleric of the drowned saints, sent to recover a stolen chapel bell"
            Visual =
              "tall woman with close-cropped black hair, sea-grey robes over a chain shirt, a silver anchor pendant, a mace at her hip"
            Description = "calm, watching the water"
            Class = "cleric"
            Abilities =
              { Str = 13
                Dex = 10
                Con = 14
                Int = 11
                Wis = 16
                Cha = 12 }
            Skills = [ Insight; Religion ]
            Expertise = []
            Gear =
              [ { Name = "Mace"
                  Kind = Weapon "mace"
                  Count = 1
                  Equip = true }
                { Name = "Chain Shirt"
                  Kind = Armor "chain-shirt"
                  Count = 1
                  Equip = true }
                { Name = "Shield"
                  Kind = Armor "shield"
                  Count = 1
                  Equip = true }
                { Name = "Holy Symbol"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 7 }
          { Name = "Fenn"
            Pronouns = Some Pronouns.He
            Concept = "an elf wizard expelled from the Academy for unlicensed research, owes money to everyone"
            Visual =
              "slender elf with long silver-blond hair in a messy braid, ink-stained fingers, patched blue coat, a leather satchel of books"
            Description = "restless, counting debts in his head"
            Class = "wizard"
            Abilities =
              { Str = 8
                Dex = 14
                Con = 12
                Int = 16
                Wis = 12
                Cha = 13 }
            Skills = [ Arcana; Investigation ]
            Expertise = []
            Gear =
              [ { Name = "Quarterstaff"
                  Kind = Weapon "quarterstaff"
                  Count = 1
                  Equip = true }
                { Name = "Dagger"
                  Kind = Weapon "dagger"
                  Count = 1
                  Equip = false }
                { Name = "Spellbook"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 5 } ]
      Weather = "thick fog and a low drizzle"
      StartMinutes = 6 * 60 + 15
      Brief = None
      Given = []
      Nearby = [] }

let greyhollow: Setup.OpeningSpec =
    { Bible =
        { Title = "Under Greyhollow"
          Genre = "dungeon delve beneath a ruined dwarf-hold"
          Tone = "tense and grimly funny"
          Magic = "old runes still hold power; the dead may walk where the runes are broken"
          Limits = "no gods answer below ground; no daylight past the gate"
          ArtStyle =
            "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate" }
      StartName = "The Broken Gate"
      StartDescription =
        "A great stone gate carved with runes stands half fallen at the mouth of the mountain. Beyond it a stair descends into the dark. Bones and rusted helmets lie among the rubble; cold air breathes up from below."
      StartVisual =
        "colossal carved stone gate half collapsed into a mountainside, stair descending into darkness, rubble and old bones"
      Party =
        [ { Name = "Hilde"
            Pronouns = Some Pronouns.She
            Concept = "a dwarf paladin returning to reclaim her grandmother's hold"
            Visual =
              "stocky dwarf woman with long auburn hair in two thick braids, battered plate-and-mail, a warhammer, a round shield bearing an anvil"
            Description = "grim, touching the runes as she passes"
            Class = "paladin"
            Abilities =
              { Str = 16
                Dex = 10
                Con = 15
                Int = 10
                Wis = 12
                Cha = 14 }
            Skills = [ Athletics; Intimidation ]
            Expertise = []
            Gear =
              [ { Name = "Warhammer"
                  Kind = Weapon "warhammer"
                  Count = 1
                  Equip = true }
                { Name = "Chain Mail"
                  Kind = Armor "chain-mail"
                  Count = 1
                  Equip = true }
                { Name = "Shield"
                  Kind = Armor "shield"
                  Count = 1
                  Equip = true }
                { Name = "Torch"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 9 }
          { Name = "Pip"
            Pronouns = Some Pronouns.He
            Concept = "a cheerful human ranger who maps every tunnel and trusts nothing that grins"
            Visual =
              "wiry young man with a shock of brown hair, green hooded jerkin, longbow across his back, a short sword, a map case"
            Description = "sketching the gate on a scrap of map"
            Class = "ranger"
            Abilities =
              { Str = 12
                Dex = 16
                Con = 13
                Int = 11
                Wis = 14
                Cha = 10 }
            Skills = [ Perception; Stealth; Survival ]
            Expertise = []
            Gear =
              [ { Name = "Longbow"
                  Kind = Weapon "longbow"
                  Count = 1
                  Equip = true }
                { Name = "Shortsword"
                  Kind = Weapon "shortsword"
                  Count = 1
                  Equip = false }
                { Name = "Leather Armor"
                  Kind = Armor "leather-armor"
                  Count = 1
                  Equip = true }
                { Name = "Map Case"
                  Kind = Gear
                  Count = 1
                  Equip = false } ]
            GoldGp = 6 } ]
      Weather = "a thin, cold wind off the peaks"
      StartMinutes = 15 * 60
      Brief = None
      Given = []
      Nearby = [] }

let openings = Map [ "compass", compass; "bell", drownedBell; "greyhollow", greyhollow ]

/// The compass beach with one hero alone, who is they (#311): nobody else for a "they" to mean.
let lone: Setup.OpeningSpec =
    { compass with
        Party =
            [ { compass.Party.Head with
                  Name = "Wren"
                  Pronouns = Some Pronouns.They
                  Concept = "a quick, wary human rogue who owes the thieves' guild of Saltmarsh"
                  Visual =
                      "lean and freckled, short copper-red hair, green hooded cloak, brown leather jerkin, dagger at the belt" } ] }

let private place name description visual there back : Setup.NearbyPlace =
    { Name = name
      Description = description
      Visual = visual
      WayThere = there
      WayBack = back }

let private beachPlaces =
    [ place
          "Cliff Ledge"
          "A narrow shelf of wet rock forty feet up the cliff, at the mouth of a dark cave."
          "narrow wet ledge high on a black cliff, dark cave mouth, sea far below"
          "a climb up the slick black cliff"
          "the climb down to the beach"
      place
          "Old Ferry Landing"
          "A rotting timber jetty and an empty ferryman's hut at the water's edge."
          "rotting timber jetty on a grey sea, small empty hut, frayed mooring ropes"
          "the shore path"
          "the shore path back to the cliff"
      place
          "Pine Woods"
          "Close-set black pines above the beach, dim and dripping."
          "dense dark pines in the rain, roots and needles, little light"
          "the slope at the top of the beach"
          "the slope down to the beach" ]

let private canalPlaces =
    [ place
          "Customs House"
          "A tall stone hall on the far bank of the canal, where every cargo is weighed and taxed."
          "tall stone customs hall on a misty canal, water gate, barred windows"
          "a gondola across the canal"
          "a gondola back across the canal"
      place
          "Fish Market"
          "An arcade of wet stone slabs and awnings, where the night's catch is sold."
          "arcaded fish market in fog, wet stone slabs, baskets and awnings"
          "the alley toward the market"
          "the alley back to the steps"
      place
          "Shuttered Chapel"
          "A small chapel beside the steps, its doors shut and its windows boarded."
          "small canal-side chapel, boarded windows, heavy closed doors"
          "the chapel doors beside the steps"
          "out through the chapel doors" ]

let private gatePlaces =
    [ place
          "The Stair Down"
          "A worn dwarf stair that goes down from the gate into the dark."
          "wide worn stone stair descending into darkness, carved walls"
          "the stair beyond the gate"
          "the stair up to the gate" ]

/// The openings as a new story begins them: with the places that their descriptions tell of (#484). The frozen sets and
/// the cassettes keep the bare ones above.
let ready =
    Map
        [ "compass", { compass with Nearby = beachPlaces }
          "bell",
          { drownedBell with
              Nearby = canalPlaces }
          "greyhollow", { greyhollow with Nearby = gatePlaces } ]

/// Every opening a scenario may name.
let scenarioOpenings =
    Lands.openings
    |> Map.fold (fun all key spec -> Map.add key spec all) ready
    |> Map.add "lone" { lone with Nearby = beachPlaces }

/// The smoke-test script (recorded as the `compass` cassette; changing it needs a re-record).
let smokeScript =
    [ "Mira looks around the beach for a way up to the cave, and Bram keeps an eye on the woods."
      "Mira climbs the slick cliff to the ledge while Bram holds the rope below."
      "Bram climbs up after her using the rope."
      "We go into the cave with Bram's lantern lit and search it."
      "Mira tries to pick the lock of anything locked she finds." ]

/// The `skirmish` cassette (#99): the compass opening with two Hostile wolves on the beach (setup ops decided onto
/// page 0 with fixed dice, as the eval scenarios do), then a fight played to its end and one page after it.
let skirmishSetup: Op list =
    let wolf (name: string) (concept: string) (visual: string) =
        CreateCharacter
            { Name = name
              Pronouns = Some Pronouns.It
              Concept = concept
              Visual = visual
              Description = ""
              StatBlock = Some "wolf"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    [ wolf "Grey Wolf" "a lean, hungry wolf" "lean grey wolf with bared teeth"
      wolf "Scarred Wolf" "a wolf with a torn ear" "big dark wolf with a torn ear and a scarred muzzle" ]

/// The dice of the `skirmish` cassette: a fight of at least two rounds (with 42 the party wins in the first since #398).
let skirmishSeed = 43UL

/// "We keep fighting." gives nobody anything to do (#297): the replay asks about it, and plays it with code's defaults.
let skirmishScript =
    [ "Bram swings his longsword at the grey wolf."
      "We keep fighting."
      "Mira stabs at the scarred wolf with her shortsword."
      "We each strike at the nearest foe."
      "We each strike at the nearest foe."
      "We each strike at the nearest foe."
      "We search the beach for whatever the wolves were after." ]

/// The opening page with setup ops decided onto its events (fixed dice); an op the rules refuse is an error.
let withSetup (setup: Op list) (opening: Page) =
    if setup.IsEmpty then
        Ok opening
    else
        let world = Evolve.fold Evolve.empty opening.Events

        let context: Decide.Context =
            { Rng = Rng.seeded 7UL
              AttackedThisPage = Set.empty
              Denials = None
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        match Decide.applyOps context world setup with
        | _, events, [] ->
            Ok
                { opening with
                    Events = opening.Events @ events }
        | _, _, rejected ->
            Error $"setup rejected: %A{rejected |> List.map (fun rejection -> rejection.Op, rejection.Errors)}"
