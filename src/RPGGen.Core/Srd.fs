/// Rules data from the System Reference Document 5.2.1 by Wizards of the Coast LLC
/// (https://www.dndbeyond.com/srd), licensed under CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).
/// Transcribed by hand from the SRD text; tests in Core.Tests check figures against it.
/// Held as F# data rather than JSON files: typed, no IO in Core, and the tests pin every number.
module RPGGen.Core.Srd

type WeaponTraining =
    | SimpleOnly
    | SimpleAndMartial
    /// Monk: Martial weapons with the Light property; Rogue: Finesse or Light.
    | SimpleAndMartialWith of properties: string list

type ArmorTraining =
    | NoArmor
    | LightArmor
    | LightAndShields
    | LightMediumAndShields
    | AllArmorAndShields

type ClassData =
    { Key: string
      Name: string
      HitDie: int
      Saves: Ability list
      SkillCount: int
      SkillChoices: Skill list // all 18 for the bard ("choose any 3")
      Weapons: WeaponTraining
      Armor: ArmorTraining
      StartingGoldGp: int } // option B of the starting equipment

let private allSkills =
    [ Acrobatics
      AnimalHandling
      Arcana
      Athletics
      Deception
      History
      Insight
      Intimidation
      Investigation
      Medicine
      Nature
      Perception
      Performance
      Persuasion
      Religion
      SleightOfHand
      Stealth
      Survival ]

let classes: ClassData list =
    [ { Key = "barbarian"
        Name = "Barbarian"
        HitDie = 12
        Saves = [ Strength; Constitution ]
        SkillCount = 2
        SkillChoices = [ AnimalHandling; Athletics; Intimidation; Nature; Perception; Survival ]
        Weapons = SimpleAndMartial
        Armor = LightMediumAndShields
        StartingGoldGp = 75 }
      { Key = "bard"
        Name = "Bard"
        HitDie = 8
        Saves = [ Dexterity; Charisma ]
        SkillCount = 3
        SkillChoices = allSkills
        Weapons = SimpleOnly
        Armor = LightArmor
        StartingGoldGp = 90 }
      { Key = "cleric"
        Name = "Cleric"
        HitDie = 8
        Saves = [ Wisdom; Charisma ]
        SkillCount = 2
        SkillChoices = [ History; Insight; Medicine; Persuasion; Religion ]
        Weapons = SimpleOnly
        Armor = LightMediumAndShields
        StartingGoldGp = 110 }
      { Key = "druid"
        Name = "Druid"
        HitDie = 8
        Saves = [ Intelligence; Wisdom ]
        SkillCount = 2
        SkillChoices = [ AnimalHandling; Arcana; Insight; Medicine; Nature; Perception; Religion; Survival ]
        Weapons = SimpleOnly
        Armor = LightAndShields
        StartingGoldGp = 50 }
      { Key = "fighter"
        Name = "Fighter"
        HitDie = 10
        Saves = [ Strength; Constitution ]
        SkillCount = 2
        SkillChoices =
          [ Acrobatics
            AnimalHandling
            Athletics
            History
            Insight
            Intimidation
            Persuasion
            Perception
            Survival ]
        Weapons = SimpleAndMartial
        Armor = AllArmorAndShields
        StartingGoldGp = 155 }
      { Key = "monk"
        Name = "Monk"
        HitDie = 8
        Saves = [ Strength; Dexterity ]
        SkillCount = 2
        SkillChoices = [ Acrobatics; Athletics; History; Insight; Religion; Stealth ]
        Weapons = SimpleAndMartialWith [ "light" ]
        Armor = NoArmor
        StartingGoldGp = 50 }
      { Key = "paladin"
        Name = "Paladin"
        HitDie = 10
        Saves = [ Wisdom; Charisma ]
        SkillCount = 2
        SkillChoices = [ Athletics; Insight; Intimidation; Medicine; Persuasion; Religion ]
        Weapons = SimpleAndMartial
        Armor = AllArmorAndShields
        StartingGoldGp = 150 }
      { Key = "ranger"
        Name = "Ranger"
        HitDie = 10
        Saves = [ Strength; Dexterity ]
        SkillCount = 3
        SkillChoices = [ AnimalHandling; Athletics; Insight; Investigation; Nature; Perception; Stealth; Survival ]
        Weapons = SimpleAndMartial
        Armor = LightMediumAndShields
        StartingGoldGp = 150 }
      { Key = "rogue"
        Name = "Rogue"
        HitDie = 8
        Saves = [ Dexterity; Intelligence ]
        SkillCount = 4
        SkillChoices =
          [ Acrobatics
            Athletics
            Deception
            Insight
            Intimidation
            Investigation
            Perception
            Persuasion
            SleightOfHand
            Stealth ]
        Weapons = SimpleAndMartialWith [ "finesse"; "light" ]
        Armor = LightArmor
        StartingGoldGp = 100 }
      { Key = "sorcerer"
        Name = "Sorcerer"
        HitDie = 6
        Saves = [ Constitution; Charisma ]
        SkillCount = 2
        SkillChoices = [ Arcana; Deception; Insight; Intimidation; Persuasion; Religion ]
        Weapons = SimpleOnly
        Armor = NoArmor
        StartingGoldGp = 50 }
      { Key = "warlock"
        Name = "Warlock"
        HitDie = 8
        Saves = [ Wisdom; Charisma ]
        SkillCount = 2
        SkillChoices = [ Arcana; Deception; History; Intimidation; Investigation; Nature; Religion ]
        Weapons = SimpleOnly
        Armor = LightArmor
        StartingGoldGp = 100 }
      { Key = "wizard"
        Name = "Wizard"
        HitDie = 6
        Saves = [ Intelligence; Wisdom ]
        SkillCount = 2
        SkillChoices = [ Arcana; History; Insight; Investigation; Medicine; Nature; Religion ]
        Weapons = SimpleOnly
        Armor = NoArmor
        StartingGoldGp = 55 } ]

let tryClass key = classes |> List.tryFind (fun classData -> classData.Key = key)

// ---------- Weapons ----------

type WeaponData =
    { Key: string
      Name: string
      Martial: bool
      Ranged: bool
      Damage: Dice
      DamageType: DamageType
      Properties: string list } // lower-case SRD properties: finesse, light, heavy, two-handed, thrown, reach...

let private weapon key name martial ranged dice damageType properties =
    { Key = key
      Name = name
      Martial = martial
      Ranged = ranged
      Damage = dice
      DamageType = damageType
      Properties = properties }

let weapons: WeaponData list =
    [ // Simple melee
      weapon "club" "Club" false false (Dice.d 1 4) Bludgeoning [ "light" ]
      weapon "dagger" "Dagger" false false (Dice.d 1 4) Piercing [ "finesse"; "light"; "thrown" ]
      weapon "greatclub" "Greatclub" false false (Dice.d 1 8) Bludgeoning [ "two-handed" ]
      weapon "handaxe" "Handaxe" false false (Dice.d 1 6) Slashing [ "light"; "thrown" ]
      weapon "javelin" "Javelin" false false (Dice.d 1 6) Piercing [ "thrown" ]
      weapon "light-hammer" "Light Hammer" false false (Dice.d 1 4) Bludgeoning [ "light"; "thrown" ]
      weapon "mace" "Mace" false false (Dice.d 1 6) Bludgeoning []
      weapon "quarterstaff" "Quarterstaff" false false (Dice.d 1 6) Bludgeoning [ "versatile" ]
      weapon "sickle" "Sickle" false false (Dice.d 1 4) Slashing [ "light" ]
      weapon "spear" "Spear" false false (Dice.d 1 6) Piercing [ "thrown"; "versatile" ]
      // Simple ranged
      weapon "dart" "Dart" false true (Dice.d 1 4) Piercing [ "finesse"; "thrown" ]
      weapon
          "light-crossbow"
          "Light Crossbow"
          false
          true
          (Dice.d 1 8)
          Piercing
          [ "ammunition"; "loading"; "two-handed" ]
      weapon "shortbow" "Shortbow" false true (Dice.d 1 6) Piercing [ "ammunition"; "two-handed" ]
      weapon "sling" "Sling" false true (Dice.d 1 4) Bludgeoning [ "ammunition" ]
      // Martial melee
      weapon "battleaxe" "Battleaxe" true false (Dice.d 1 8) Slashing [ "versatile" ]
      weapon "flail" "Flail" true false (Dice.d 1 8) Bludgeoning []
      weapon "glaive" "Glaive" true false (Dice.d 1 10) Slashing [ "heavy"; "reach"; "two-handed" ]
      weapon "greataxe" "Greataxe" true false (Dice.d 1 12) Slashing [ "heavy"; "two-handed" ]
      weapon "greatsword" "Greatsword" true false (Dice.d 2 6) Slashing [ "heavy"; "two-handed" ]
      weapon "halberd" "Halberd" true false (Dice.d 1 10) Slashing [ "heavy"; "reach"; "two-handed" ]
      weapon "lance" "Lance" true false (Dice.d 1 10) Piercing [ "heavy"; "reach"; "two-handed" ]
      weapon "longsword" "Longsword" true false (Dice.d 1 8) Slashing [ "versatile" ]
      weapon "maul" "Maul" true false (Dice.d 2 6) Bludgeoning [ "heavy"; "two-handed" ]
      weapon "morningstar" "Morningstar" true false (Dice.d 1 8) Piercing []
      weapon "pike" "Pike" true false (Dice.d 1 10) Piercing [ "heavy"; "reach"; "two-handed" ]
      weapon "rapier" "Rapier" true false (Dice.d 1 8) Piercing [ "finesse" ]
      weapon "scimitar" "Scimitar" true false (Dice.d 1 6) Slashing [ "finesse"; "light" ]
      weapon "shortsword" "Shortsword" true false (Dice.d 1 6) Piercing [ "finesse"; "light" ]
      weapon "trident" "Trident" true false (Dice.d 1 8) Piercing [ "thrown"; "versatile" ]
      weapon "warhammer" "Warhammer" true false (Dice.d 1 8) Bludgeoning [ "versatile" ]
      weapon "war-pick" "War Pick" true false (Dice.d 1 8) Piercing [ "versatile" ]
      weapon "whip" "Whip" true false (Dice.d 1 4) Slashing [ "finesse"; "reach" ]
      // Martial ranged
      weapon "blowgun" "Blowgun" true true { Count = 0; Sides = 1; Bonus = 1 } Piercing [ "ammunition"; "loading" ]
      weapon "hand-crossbow" "Hand Crossbow" true true (Dice.d 1 6) Piercing [ "ammunition"; "light"; "loading" ]
      weapon
          "heavy-crossbow"
          "Heavy Crossbow"
          true
          true
          (Dice.d 1 10)
          Piercing
          [ "ammunition"; "heavy"; "loading"; "two-handed" ]
      weapon "longbow" "Longbow" true true (Dice.d 1 8) Piercing [ "ammunition"; "heavy"; "two-handed" ]
      weapon "musket" "Musket" true true (Dice.d 1 12) Piercing [ "ammunition"; "loading"; "two-handed" ]
      weapon "pistol" "Pistol" true true (Dice.d 1 10) Piercing [ "ammunition"; "loading" ] ]

/// The damage of a weapon held in both hands (the Versatile property's number in brackets): each of the seven Versatile
/// weapons goes up one die size, 1d6 to 1d8 or 1d8 to 1d10 (#360).
let twoHandedDamage (weapon: WeaponData) =
    if weapon.Properties |> List.contains "versatile" then
        { weapon.Damage with
            Sides = weapon.Damage.Sides + 2 }
    else
        weapon.Damage

let tryWeapon key = weapons |> List.tryFind (fun weaponData -> weaponData.Key = key)

/// Unarmed strike: 1 + Strength modifier Bludgeoning damage (SRD).
let unarmedDamage = { Count = 0; Sides = 1; Bonus = 1 }

// ---------- Armour ----------

[<RequireQualifiedAccess>]
type ArmorCategory =
    | Light
    | Medium
    | Heavy
    | Shield

type ArmorData =
    { Key: string
      Name: string
      Category: ArmorCategory
      BaseAc: int // the shield's +2 bonus for shields
      DexCap: int option // None = full Dex; Some 0 = no Dex (heavy)
      StrengthNeeded: int option
      StealthDisadvantage: bool }

let private armorPiece key name category ac dexCap strengthNeeded stealth =
    { Key = key
      Name = name
      Category = category
      BaseAc = ac
      DexCap = dexCap
      StrengthNeeded = strengthNeeded
      StealthDisadvantage = stealth }

let armor: ArmorData list =
    [ armorPiece "padded-armor" "Padded Armor" ArmorCategory.Light 11 None None true
      armorPiece "leather-armor" "Leather Armor" ArmorCategory.Light 11 None None false
      armorPiece "studded-leather-armor" "Studded Leather Armor" ArmorCategory.Light 12 None None false
      armorPiece "hide-armor" "Hide Armor" ArmorCategory.Medium 12 (Some 2) None false
      armorPiece "chain-shirt" "Chain Shirt" ArmorCategory.Medium 13 (Some 2) None false
      armorPiece "scale-mail" "Scale Mail" ArmorCategory.Medium 14 (Some 2) None true
      armorPiece "breastplate" "Breastplate" ArmorCategory.Medium 14 (Some 2) None false
      armorPiece "half-plate-armor" "Half Plate Armor" ArmorCategory.Medium 15 (Some 2) None true
      armorPiece "ring-mail" "Ring Mail" ArmorCategory.Heavy 14 (Some 0) None true
      armorPiece "chain-mail" "Chain Mail" ArmorCategory.Heavy 16 (Some 0) (Some 13) true
      armorPiece "splint-armor" "Splint Armor" ArmorCategory.Heavy 17 (Some 0) (Some 15) true
      armorPiece "plate-armor" "Plate Armor" ArmorCategory.Heavy 18 (Some 0) (Some 15) true
      armorPiece "shield" "Shield" ArmorCategory.Shield 2 None None false ]

let tryArmor key = armor |> List.tryFind (fun armorData -> armorData.Key = key)

// ---------- Advancement and rewards ----------

/// Character Advancement: XP needed for levels 1..20.
let xpForLevel =
    [| 0
       300
       900
       2700
       6500
       14000
       23000
       34000
       48000
       64000
       85000
       100000
       120000
       140000
       165000
       195000
       225000
       265000
       305000
       355000 |]

let levelForXp (xp: int) = xpForLevel |> Array.findIndexBack (fun need -> xp >= need) |> (+) 1

/// XP Budget per Character (Low, Moderate, High) by party level 1..20.
let xpBudget =
    [| 50, 75, 100
       100, 150, 200
       150, 225, 400
       250, 375, 500
       500, 750, 1100
       600, 1000, 1400
       750, 1300, 1700
       1000, 1700, 2100
       1300, 2000, 2600
       1600, 2300, 3100
       1900, 2900, 4100
       2200, 3700, 4700
       2600, 4200, 5400
       2900, 4900, 6200
       3300, 5400, 7800
       3800, 6100, 9800
       4500, 7200, 11700
       5000, 8700, 14200
       5500, 10700, 17200
       6400, 13200, 22000 |]

let xpAward (size: XpAward) (level: int) =
    let low, moderate, high = xpBudget[(max 1 (min 20 level)) - 1]

    match size with
    | Low -> low
    | Moderate -> moderate
    | High -> high

/// Trap damage by level band (SRD example traps: Poisoned Needle as nuisance, Collapsing Roof / Fire-Casting
/// Statue as deadly): levels 1-4, 5-10, 11-16, 17-20.
let hazardDamage (severity: Severity) (level: int) =
    let band =
        if level <= 4 then 0
        elif level <= 10 then 1
        elif level <= 16 then 2
        else 3

    let counts =
        match severity with
        | Nuisance -> [| 1; 2; 4; 10 |]
        | Deadly -> [| 2; 4; 10; 18 |]

    Dice.d counts[band] 10

/// SRD "Falling": 1d6 bludgeoning per 10 feet fallen, at most 20d6. Under 10 feet: no damage (None).
let fallDamage (feet: int) =
    match min 20 (feet / 10) with
    | dice when dice <= 0 -> None
    | dice -> Some(Dice.d dice 6)

/// Potion of Healing 2d4+2, Potion of Greater Healing 4d4+4 (SRD magic items).
let healDice =
    function
    | Light -> Some(Dice.d 2 4 |> Dice.plus 2)
    | Greater -> Some(Dice.d 4 4 |> Dice.plus 4)
    | Full -> None

/// What a healer's ordinary paid care gives back (#250; a house rule, the SRD has none): 1d4, never more than the
/// least a Potion of Healing gives.
let careDice = Dice.d 1 4

// ---------- prices (#133) ----------

/// SRD 5.2.1 prices in copper (1 SP = 10 CP, 1 GP = 100 CP), by lower-case name: the Weapons, Armor, Adventuring
/// Gear and Food, Drink, and Lodging tables (pages 91, 92, 95, 101). Names with a comma in the SRD are written in
/// plain order ("Lantern, Hooded" is "hooded lantern"). Left out: "Varies" entries (ammunition, foci), packs, spell
/// scrolls, lodging and meals.
let prices: (string * int) list =
    let gp count = count * 100
    let sp count = count * 10

    [ // Weapons (p. 91)
      "club", sp 1
      "dagger", gp 2
      "greatclub", sp 2
      "handaxe", gp 5
      "javelin", sp 5
      "light hammer", gp 2
      "mace", gp 5
      "quarterstaff", sp 2
      "sickle", gp 1
      "spear", gp 1
      "dart", 5
      "light crossbow", gp 25
      "shortbow", gp 25
      "sling", sp 1
      "battleaxe", gp 10
      "flail", gp 10
      "glaive", gp 20
      "greataxe", gp 30
      "greatsword", gp 50
      "halberd", gp 20
      "lance", gp 10
      "longsword", gp 15
      "maul", gp 10
      "morningstar", gp 15
      "pike", gp 5
      "rapier", gp 25
      "scimitar", gp 25
      "shortsword", gp 10
      "trident", gp 5
      "warhammer", gp 15
      "war pick", gp 5
      "whip", gp 2
      "blowgun", gp 10
      "hand crossbow", gp 75
      "heavy crossbow", gp 50
      "longbow", gp 50
      "musket", gp 500
      "pistol", gp 250
      // Armor (p. 92)
      "padded armor", gp 5
      "leather armor", gp 10
      "studded leather armor", gp 45
      "hide armor", gp 10
      "chain shirt", gp 50
      "scale mail", gp 50
      "breastplate", gp 400
      "half plate armor", gp 750
      "ring mail", gp 30
      "chain mail", gp 75
      "splint armor", gp 200
      "plate armor", gp 1500
      "shield", gp 10
      // Adventuring Gear (p. 95)
      "acid", gp 25
      "alchemist's fire", gp 50
      "antitoxin", gp 50
      "backpack", gp 2
      "ball bearings", gp 1
      "barrel", gp 2
      "basket", sp 4
      "bedroll", gp 1
      "bell", gp 1
      "blanket", sp 5
      "block and tackle", gp 1
      "book", gp 25
      "glass bottle", gp 2
      "bucket", 5
      "caltrops", gp 1
      "candle", 1
      "crossbow bolt case", gp 1
      "map case", gp 1
      "scroll case", gp 1
      "chain", gp 5
      "chest", gp 5
      "climber's kit", gp 25
      "fine clothes", gp 15
      "traveler's clothes", gp 2
      "component pouch", gp 25
      "costume", gp 5
      "crowbar", gp 2
      "flask", 2
      "grappling hook", gp 2
      "healer's kit", gp 5
      "holy water", gp 25
      "hunting trap", gp 5
      "ink", gp 10
      "ink pen", 2
      "jug", 2
      "ladder", sp 1
      "lamp", sp 5
      "bullseye lantern", gp 10
      "hooded lantern", gp 5
      "lock", gp 10
      "magnifying glass", gp 100
      "manacles", gp 2
      "map", gp 1
      "mirror", gp 5
      "net", gp 1
      "oil", sp 1
      "paper", sp 2
      "parchment", sp 1
      "perfume", gp 5
      "basic poison", gp 100
      "pole", 5
      "iron pot", gp 2
      "potion of healing", gp 50
      "pouch", sp 5
      "quiver", gp 1
      "portable ram", gp 4
      "rations", sp 5
      "robe", gp 1
      "rope", gp 1
      "sack", 1
      "shovel", gp 2
      "signal whistle", 5
      "iron spikes", gp 1
      "spyglass", gp 1000
      "string", sp 1
      "tent", gp 2
      "tinderbox", sp 5
      "torch", 1
      "vial", gp 1
      "waterskin", sp 2
      // Food, Drink, and Lodging (p. 101)
      "ale", 4
      "bread", 2
      "cheese", sp 1
      "wine", sp 2 ]

let private priceTable = Map.ofList prices

/// Gear the SRD prices by the bundle, with the pieces in one (#168): "Spikes, Iron (1 GP) ... come in bundles of ten".
/// Ball Bearings and Caltrops are priced by the pouch or bag, with no count, so a quantity of them counts bags.
let private bundleTable = Map.ofList [ "iron spikes", 10 ]

/// A table's entry for a thing by its name: exact, without a leading article or count, without a bundle word
/// ("Bundle of Torches", "Torch Bundle", "a pack of candles": #186; the Resolver writes the count as the quantity),
/// or singular.
let private lookup (table: Map<string, 'entry>) (name: string) =
    let replace (pattern: string) (text: string) = System.Text.RegularExpressions.Regex.Replace(text, pattern, "")

    let whole = name.Trim().ToLowerInvariant().Replace('’', '\'') |> replace @"^(?:a|an|the|some|\d+)\s+"

    // The whole name first, so a name that holds a bundle word itself still matches.
    let bare =
        whole |> replace @"^(?:bundle|pack|bunch|set)\s+of\s+" |> replace @"\s+(?:bundle|pack|bunch|set)$"

    let forms (plain: string) =
        [ plain
          if plain.EndsWith "es" then
              plain[.. plain.Length - 3]
          if plain.EndsWith "s" then
              plain[.. plain.Length - 2]
          if plain.StartsWith "loaf of " then
              plain.Substring 8
          if plain.StartsWith "mug of " then
              plain.Substring 7
          if plain.StartsWith "bottle of " then
              plain.Substring 10 ]

    let singulars = forms whole @ forms bare

    singulars |> List.tryPick table.TryFind

/// The SRD price of one of a thing (or one bundle of it, `bundleOf`), in copper, by its name: exact, without a leading
/// article or count, or singular ("torches", "flasks of oil" is not matched: only whole names). None for anything the
/// tables do not list.
let priceOf (name: string) = lookup priceTable name

/// The SRD price of a weapon or armour by its key ("chain-mail"): its name's price.
let priceOfKey (key: string) =
    match tryWeapon key, tryArmor key with
    | Some weapon, _ -> priceOf weapon.Name
    | None, Some armour -> priceOf armour.Name
    | None, None -> priceOf (key.Replace('-', ' '))

/// How many pieces the SRD price buys, by name or key (#168): 10 for Iron Spikes, else 1.
let bundleOf (name: string) = lookup bundleTable (name.Replace('-', ' ')) |> Option.defaultValue 1

/// The SRD price of `quantity` pieces of a thing whose one-bundle price is `each`: whole bundles, rounded up (#168).
let lotPrice (bundle: int) (quantity: int) (each: int) = each * ((max 1 quantity + bundle - 1) / bundle)

// ---------- prices in whole gold (#329, docs/design/gold-only.md section 5) ----------

/// What a thing costs: `Gold` buys a lot of so many pieces. Nothing costs less than 1 gold.
type Price = { Gold: int; Lot: int }

/// The prices in gold, by lower-case name. What the SRD prices at 1 GP or more keeps its price; the rest costs 1 gold,
/// alone or for a lot. Agreed with the trade screen (#328). They take the place of the copper `prices`, `bundleOf` and
/// `lotPrice` above when the amounts in play become gold.
let goldPrices: (string * Price) list =
    let each gold = { Gold = gold; Lot = 1 }
    let lot pieces = { Gold = 1; Lot = pieces }

    [ // Weapons (p. 91)
      "club", each 1
      "dagger", each 2
      "greatclub", each 1
      "handaxe", each 5
      "javelin", lot 2
      "light hammer", each 2
      "mace", each 5
      "quarterstaff", each 1
      "sickle", each 1
      "spear", each 1
      "dart", lot 10
      "light crossbow", each 25
      "shortbow", each 25
      "sling", each 1
      "battleaxe", each 10
      "flail", each 10
      "glaive", each 20
      "greataxe", each 30
      "greatsword", each 50
      "halberd", each 20
      "lance", each 10
      "longsword", each 15
      "maul", each 10
      "morningstar", each 15
      "pike", each 5
      "rapier", each 25
      "scimitar", each 25
      "shortsword", each 10
      "trident", each 5
      "warhammer", each 15
      "war pick", each 5
      "whip", each 2
      "blowgun", each 10
      "hand crossbow", each 75
      "heavy crossbow", each 50
      "longbow", each 50
      "musket", each 500
      "pistol", each 250
      // Armor (p. 92)
      "padded armor", each 5
      "leather armor", each 10
      "studded leather armor", each 45
      "hide armor", each 10
      "chain shirt", each 50
      "scale mail", each 50
      "breastplate", each 400
      "half plate armor", each 750
      "ring mail", each 30
      "chain mail", each 75
      "splint armor", each 200
      "plate armor", each 1500
      "shield", each 10
      // Adventuring Gear (p. 95)
      "acid", each 25
      "alchemist's fire", each 50
      "antitoxin", each 50
      "backpack", each 2
      "ball bearings", each 1
      "barrel", each 2
      "basket", each 1
      "bedroll", each 1
      "bell", each 1
      "blanket", each 1
      "block and tackle", each 1
      "book", each 25
      "glass bottle", each 2
      "bucket", each 1
      "caltrops", each 1
      "candle", lot 10
      "crossbow bolt case", each 1
      "map case", each 1
      "scroll case", each 1
      "chain", each 5
      "chest", each 5
      "climber's kit", each 25
      "fine clothes", each 15
      "traveler's clothes", each 2
      "component pouch", each 25
      "costume", each 5
      "crowbar", each 2
      "flask", lot 10
      "grappling hook", each 2
      "healer's kit", each 5
      "holy water", each 25
      "hunting trap", each 5
      "ink", each 10
      "ink pen", each 1
      "jug", each 1
      "ladder", each 1
      "lamp", each 1
      "bullseye lantern", each 10
      "hooded lantern", each 5
      "lock", each 10
      "magnifying glass", each 100
      "manacles", each 2
      "map", each 1
      "mirror", each 5
      "net", each 1
      "oil", lot 10
      "paper", lot 5
      "parchment", lot 10
      "perfume", each 5
      "basic poison", each 100
      "pole", each 1
      "iron pot", each 2
      "potion of healing", each 50
      "pouch", each 1
      "quiver", each 1
      "portable ram", each 4
      "rations", lot 2
      "robe", each 1
      "rope", each 1
      "sack", lot 10
      "shovel", each 2
      "signal whistle", each 1
      "iron spikes", lot 10
      "spyglass", each 1000
      "string", lot 10
      "tent", each 2
      "tinderbox", each 1
      "torch", lot 10
      "vial", each 1
      "waterskin", each 1
      // Food, Drink, and Lodging (p. 101)
      "ale", lot 10
      "bread", lot 10
      "cheese", lot 10
      "wine", lot 5
      // The starting kits' own things (SRD 5.2.1 packs, tools, foci and ammunition; a spellbook as a book)
      "arrow", lot 20
      "crossbow bolt", lot 20
      "sling bullet", lot 20
      "burglar's pack", each 16
      "dungeoneer's pack", each 12
      "entertainer's pack", each 40
      "explorer's pack", each 10
      "priest's pack", each 33
      "scholar's pack", each 40
      "herbalism kit", each 5
      "thieves' tools", each 25
      "flute", each 2
      "lute", each 35
      "holy symbol", each 5
      "crystal", each 10
      "orb", each 20
      "sprig of mistletoe", each 1
      "spellbook", each 25
      "book of occult lore", each 25 ]

let private goldTable = Map.ofList goldPrices

/// A thing's price by its name, read as `priceOf` reads it. None for anything the table does not list.
let listed (name: string) = lookup goldTable name

/// The price of a weapon or armour by its key ("chain-mail"): its name's price.
let listedKey (key: string) =
    match tryWeapon key, tryArmor key with
    | Some weapon, _ -> listed weapon.Name
    | None, Some armour -> listed armour.Name
    | None, None -> listed (key.Replace('-', ' '))

/// What `quantity` pieces cost: whole lots, rounded up.
let buyPrice (quantity: int) (price: Price) = price.Gold * ((max 1 quantity + price.Lot - 1) / price.Lot)

/// What a trader gives for `quantity` pieces of gear: half its price for each whole lot, rounded down, and at least 1 gold
/// for each. A broken lot brings nothing, so buying and selling again never makes a profit.
let salePrice (quantity: int) (price: Price) = quantity / price.Lot * max 1 (price.Gold / 2)

// ---------- travel (#1) ----------

/// Minutes per mile at a travel pace (SRD 5.2.1 Travel Pace: Slow 2, Normal 3, Fast 4 miles an hour); difficult
/// terrain halves the speed, so doubles this.
let minutesPerMile (pace: Pace) (terrain: Terrain) =
    let open' =
        match pace with
        | Pace.Slow -> 30
        | Pace.Normal -> 20
        | Pace.Fast -> 15

    match terrain with
    | Terrain.Open -> open'
    | Terrain.Rough -> open' * 2

/// Hours of marching in a day (SRD 5.2.1: the pace's miles per day assume 8 hours of travel).
let marchingHoursPerDay = 8

/// Minutes a journey of `miles` takes: the marching time, plus the rest of the day (16 hours) after each full day of
/// marching that the journey goes on past. Nothing else happens in those nights: a rest is its own page.
let travelMinutes (miles: int) (pace: Pace) (terrain: Terrain) =
    let marching = max 0 miles * minutesPerMile pace terrain
    let day = marchingHoursPerDay * 60
    let nights = if marching = 0 then 0 else (marching - 1) / day
    marching + nights * (24 * 60 - day)

// ---------- NPC stat blocks ----------

/// A stat block's Multiattack action (SRD 5.2.1), as data.
type Multiattack =
    /// "one Bite attack and one Claw attack": these lines, in this order.
    | Sequence of lines: string list
    /// "two attacks, using Scimitar and Pistol in any combination": `count` attacks, each with any of `lines`.
    | AnyOf of count: int * lines: string list

/// How a foe fights and when it breaks (#100, foe AI in code; docs/combat-rounds.md §6). Our data, not the SRD's.
type Temperament =
    /// Fights on whatever happens (undead): no morale check; strikes whoever struck it, else anyone.
    | Mindless
    /// A hunting beast (wolves, rats, bears): the pack picks one target, the weakest more often; breaks and runs.
    | Pack
    /// Fights while it is winning (bandits, goblins): goes for the weakest; breaks, yields in reach or runs.
    | Cowardly
    /// Holds its line (guards, captains' soldiers): spreads its attacks; breaks only when its leader falls, and yields.
    | Disciplined
    /// Enjoys it (cultists, ogres): goes for the weakest and may strike a downed member (#107); breaks and runs.
    | Cruel

/// What a stat block gives its creature beyond its attack lines (#346, docs/design/creature-abilities.md): rules about an
/// attack or a wound, so code applies them whenever they fit and nobody chooses.
type Trait =
    /// Advantage on an attack while another able foe is beside the target.
    | PackTactics
    /// "If the target is a Medium or smaller creature, it has the Prone condition": a hit with this line.
    | KnocksProne of line: string
    /// "If damage reduces the zombie to 0 Hit Points, it makes a Constitution saving throw (DC 5 plus the damage taken)
    /// unless the damage is Radiant or from a Critical Hit. On a successful save, the zombie drops to 1 Hit Point instead."
    | UndeadFortitude
    /// "plus 7 (2d6) Poison damage" (#367): a hit with this line does this too, its dice doubled on a Critical Hit.
    | AddsDamage of line: string * dice: Dice * damageType: DamageType
    | Vulnerable of DamageType
    /// Half damage, rounded down.
    | Resists of DamageType
    | Immune of DamageType

type StatBlock =
    {
        Key: string
        Name: string
        Ac: int
        Hp: Dice // the average is used
        Abilities: AbilityScores
        Skills: Skill list // proficient
        Expertise: Skill list
        Saves: Ability list // proficient
        Attacks: AttackProfile list
        Gear: string list // SRD weapon/armour keys
        Multiattack: Multiattack option // None: one attack per turn
        Traits: Trait list
        /// Its Languages line gives it one to speak.
        Talks: bool
        Xp: int
        Temperament: Temperament
    }

let private statBlock
    key
    name
    ac
    hp
    (strength, dexterity, constitution, intelligence, wisdom, charisma)
    skills
    expertise
    saves
    attacks
    gear
    xp
    temperament
    =
    { Key = key
      Name = name
      Ac = ac
      Hp = hp
      Abilities =
        { Str = strength
          Dex = dexterity
          Con = constitution
          Int = intelligence
          Wis = wisdom
          Cha = charisma }
      Skills = skills
      Expertise = expertise
      Saves = saves
      Attacks = attacks
      Gear = gear
      Multiattack = None
      Traits = []
      Talks = true
      Xp = xp
      Temperament = temperament }

let private attack name toHit dice damageType ranged =
    { Name = name
      ToHit = toHit
      Damage = dice
      DamageType = damageType
      Ranged = ranged }

let private withMultiattack multiattack (block: StatBlock) =
    { block with
        Multiattack = Some multiattack }

let private withTraits traits (block: StatBlock) = { block with Traits = traits }

let private silent (block: StatBlock) = { block with Talks = false }

/// The Resistances that a specter and a ghost share.
let private bodiless =
    [ Acid; Bludgeoning; Cold; Fire; Lightning; Piercing; Slashing; Thunder ] |> List.map Resists

/// The blocks the storyteller may name (the Resolver's `StatBlock` enum, #184).
let offeredBlocks: StatBlock list =
    [ statBlock
          "commoner"
          "Commoner"
          10
          (Dice.d 1 8)
          (10, 10, 10, 10, 10, 10)
          []
          []
          []
          [ attack "Club" 2 (Dice.d 1 4) Bludgeoning false ]
          [ "club" ]
          10
          Cowardly
      statBlock
          "bandit"
          "Bandit"
          12
          (Dice.d 2 8 |> Dice.plus 2)
          (11, 12, 12, 10, 10, 10)
          []
          []
          []
          [ attack "Scimitar" 3 (Dice.d 1 6 |> Dice.plus 1) Slashing false
            attack "Light Crossbow" 3 (Dice.d 1 8 |> Dice.plus 1) Piercing true ]
          [ "leather-armor"; "light-crossbow"; "scimitar" ]
          25
          Cowardly
      statBlock
          "bandit-captain"
          "Bandit Captain"
          15
          (Dice.d 8 8 |> Dice.plus 16)
          (15, 16, 14, 14, 11, 14)
          [ Athletics; Deception ]
          []
          [ Strength; Dexterity; Wisdom ]
          [ attack "Scimitar" 5 (Dice.d 1 6 |> Dice.plus 3) Slashing false
            attack "Pistol" 5 (Dice.d 1 10 |> Dice.plus 3) Piercing true ]
          [ "pistol"; "scimitar"; "studded-leather-armor" ]
          450
          Cruel
      |> withMultiattack (AnyOf(2, [ "Scimitar"; "Pistol" ])) // "two attacks, using Scimitar and Pistol in any combination"
      statBlock
          "cultist"
          "Cultist"
          12
          (Dice.d 2 8)
          (11, 12, 10, 10, 11, 10)
          [ Deception; Religion ]
          []
          [ Wisdom ]
          [ attack "Ritual Sickle" 3 (Dice.d 1 4 |> Dice.plus 1) Slashing false ]
          [ "leather-armor"; "sickle" ]
          25
          Cruel
      statBlock
          "goblin-warrior"
          "Goblin Warrior"
          15
          (Dice.d 3 6)
          (8, 15, 10, 10, 8, 8)
          []
          [ Stealth ]
          []
          [ attack "Scimitar" 4 (Dice.d 1 6 |> Dice.plus 2) Slashing false
            attack "Shortbow" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing true ]
          [ "leather-armor"; "scimitar"; "shield"; "shortbow" ]
          50
          Cowardly
      statBlock
          "guard"
          "Guard"
          16
          (Dice.d 2 8 |> Dice.plus 2)
          (13, 12, 12, 10, 11, 10)
          [ Perception ]
          []
          []
          [ attack "Spear" 3 (Dice.d 1 6 |> Dice.plus 1) Piercing false ]
          [ "chain-shirt"; "shield"; "spear" ]
          25
          Disciplined
      statBlock
          "noble"
          "Noble"
          15
          (Dice.d 2 8)
          (11, 12, 11, 12, 14, 16)
          [ Deception; Insight; Persuasion ]
          []
          []
          [ attack "Rapier" 3 (Dice.d 1 8 |> Dice.plus 1) Piercing false ]
          [ "breastplate"; "rapier" ]
          25
          Cowardly
      statBlock
          "priest-acolyte"
          "Priest Acolyte"
          13
          (Dice.d 2 8 |> Dice.plus 2)
          (14, 10, 12, 10, 14, 11)
          [ Medicine; Religion ]
          []
          []
          [ attack "Mace" 4 (Dice.d 1 6 |> Dice.plus 2) Bludgeoning false
            attack "Radiant Flame" 4 (Dice.d 2 6) Radiant true ]
          [ "chain-shirt"; "mace" ]
          50
          Disciplined
      statBlock
          "scout"
          "Scout"
          13
          (Dice.d 3 8 |> Dice.plus 3)
          (11, 14, 12, 11, 13, 11)
          []
          [ Nature; Perception; Stealth; Survival ]
          []
          [ attack "Shortsword" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing false
            attack "Longbow" 4 (Dice.d 1 8 |> Dice.plus 2) Piercing true ]
          [ "leather-armor"; "longbow"; "shortsword" ]
          100
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Shortsword"; "Longbow" ])) // "two attacks, using Shortsword and Longbow in any combination"
      statBlock
          "skeleton"
          "Skeleton"
          14
          (Dice.d 2 8 |> Dice.plus 4)
          (10, 16, 15, 6, 8, 5)
          []
          []
          []
          [ attack "Shortsword" 5 (Dice.d 1 6 |> Dice.plus 3) Piercing false
            attack "Shortbow" 5 (Dice.d 1 6 |> Dice.plus 3) Piercing true ]
          [ "shortbow"; "shortsword" ]
          50
          Mindless
      |> withTraits [ Vulnerable Bludgeoning; Immune DamageType.Poison ]
      |> silent
      statBlock
          "zombie"
          "Zombie"
          8
          (Dice.d 2 8 |> Dice.plus 6)
          (13, 6, 16, 3, 6, 5)
          []
          []
          [ Wisdom ]
          [ attack "Slam" 3 (Dice.d 1 8 |> Dice.plus 1) Bludgeoning false ]
          []
          50
          Mindless
      |> withTraits [ UndeadFortitude; Immune DamageType.Poison ]
      |> silent
      statBlock
          "ogre"
          "Ogre"
          11
          (Dice.d 8 10 |> Dice.plus 24)
          (19, 8, 16, 5, 7, 7)
          []
          []
          []
          [ attack "Greatclub" 6 (Dice.d 2 8 |> Dice.plus 4) Bludgeoning false
            attack "Javelin" 6 (Dice.d 2 6 |> Dice.plus 4) Piercing true ]
          [ "greatclub"; "javelin" ]
          450
          Cruel
      statBlock
          "brown-bear"
          "Brown Bear"
          11
          (Dice.d 3 10 |> Dice.plus 6)
          (17, 12, 15, 2, 13, 7)
          [ Perception ]
          []
          []
          [ attack "Bite" 5 (Dice.d 1 8 |> Dice.plus 3) Piercing false
            attack "Claw" 5 (Dice.d 1 4 |> Dice.plus 3) Slashing false ]
          []
          200
          Pack
      |> withMultiattack (Sequence [ "Bite"; "Claw" ]) // "one Bite attack and one Claw attack"
      |> withTraits [ KnocksProne "Claw" ]
      |> silent
      statBlock
          "giant-rat"
          "Giant Rat"
          13
          (Dice.d 2 6)
          (7, 16, 11, 2, 10, 4)
          [ Perception ]
          []
          [ Dexterity ]
          [ attack "Bite" 5 (Dice.d 1 4 |> Dice.plus 3) Piercing false ]
          []
          25
          Pack
      |> withTraits [ PackTactics ]
      |> silent
      statBlock
          "wolf"
          "Wolf"
          12
          (Dice.d 2 8 |> Dice.plus 2)
          (14, 15, 12, 3, 12, 6)
          [ Stealth ]
          [ Perception ]
          []
          [ attack "Bite" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing false ]
          []
          50
          Pack
      |> withTraits [ PackTactics; KnocksProne "Bite" ]
      |> silent ]

/// An attack that always does 1 damage (SRD 5.2.1, the Tiny animals').
let private one = { Count = 0; Sides = 1; Bonus = 1 }

/// Blocks that the storyteller cannot name yet (#367, docs/design/more-creatures.md): the Resolver's enum, its refusals and
/// the creature words that code reads in a player's line use `offeredBlocks` only. Everything that looks a block up by key
/// finds these too. The melee line comes first, since a foe attacks with its first line; "Melee or Ranged" is melee, as the
/// guard's Spear is. What the SRD gives them beyond this record is listed in the note.
let private waitingBlocks: StatBlock list =
    [ // people
      statBlock
          "tough"
          "Tough"
          12
          (Dice.d 5 8 |> Dice.plus 10)
          (15, 12, 14, 10, 10, 11)
          []
          []
          []
          [ attack "Mace" 4 (Dice.d 1 6 |> Dice.plus 2) Bludgeoning false
            attack "Heavy Crossbow" 3 (Dice.d 1 10 |> Dice.plus 1) Piercing true ]
          [ "heavy-crossbow"; "leather-armor"; "mace" ]
          100
          Cowardly
      |> withTraits [ PackTactics ]
      statBlock
          "spy"
          "Spy"
          12
          (Dice.d 6 8)
          (10, 15, 10, 12, 14, 16)
          [ Deception; Insight; SleightOfHand ]
          [ Investigation; Perception; Stealth ]
          []
          [ attack "Shortsword" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing false
            attack "Hand Crossbow" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing true ]
          [ "hand-crossbow"; "shortsword" ]
          200
          Cowardly
      |> withTraits
          [ AddsDamage("Shortsword", Dice.d 2 6, DamageType.Poison)
            AddsDamage("Hand Crossbow", Dice.d 2 6, DamageType.Poison) ]
      statBlock
          "pirate"
          "Pirate"
          14
          (Dice.d 6 8 |> Dice.plus 6)
          (10, 16, 12, 8, 12, 14)
          []
          []
          [ Dexterity; Charisma ]
          [ attack "Dagger" 5 (Dice.d 1 4 |> Dice.plus 3) Piercing false ]
          [ "dagger"; "leather-armor" ]
          200
          Cowardly
      |> withMultiattack (AnyOf(2, [ "Dagger" ]))
      statBlock
          "warrior-infantry"
          "Warrior Infantry"
          13
          (Dice.d 2 8)
          (13, 11, 11, 8, 11, 8)
          []
          []
          []
          [ attack "Spear" 3 (Dice.d 1 6 |> Dice.plus 1) Piercing false ]
          [ "chain-shirt"; "spear" ]
          25
          Disciplined
      |> withTraits [ PackTactics ]
      statBlock
          "warrior-veteran"
          "Warrior Veteran"
          17
          (Dice.d 10 8 |> Dice.plus 20)
          (16, 13, 14, 10, 11, 10)
          [ Athletics; Perception ]
          []
          []
          [ attack "Greatsword" 5 (Dice.d 2 6 |> Dice.plus 3) Slashing false
            attack "Heavy Crossbow" 3 (Dice.d 2 10 |> Dice.plus 1) Piercing true ]
          [ "greatsword"; "heavy-crossbow"; "splint-armor" ]
          700
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Greatsword"; "Heavy Crossbow" ]))
      statBlock
          "knight"
          "Knight"
          18
          (Dice.d 8 8 |> Dice.plus 16)
          (16, 11, 14, 11, 11, 15)
          []
          []
          [ Constitution; Wisdom ]
          [ attack "Greatsword" 5 (Dice.d 2 6 |> Dice.plus 3) Slashing false
            attack "Heavy Crossbow" 2 (Dice.d 2 10) Piercing true ]
          [ "greatsword"; "heavy-crossbow"; "plate-armor" ]
          700
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Greatsword"; "Heavy Crossbow" ]))
      |> withTraits [ AddsDamage("Greatsword", Dice.d 1 8, Radiant); AddsDamage("Heavy Crossbow", Dice.d 1 8, Radiant) ]
      statBlock
          "mage"
          "Mage"
          15
          (Dice.d 18 8)
          (9, 14, 11, 17, 12, 11)
          [ Arcana; History; Perception ]
          []
          [ Intelligence; Wisdom ]
          [ attack "Arcane Burst" 6 (Dice.d 3 8 |> Dice.plus 3) Force false ]
          []
          2300
          Disciplined
      |> withMultiattack (AnyOf(3, [ "Arcane Burst" ]))
      statBlock
          "druid"
          "Druid"
          13
          (Dice.d 8 8 |> Dice.plus 8)
          (10, 12, 13, 12, 16, 11)
          [ Medicine; Nature; Perception ]
          []
          []
          [ attack "Vine Staff" 5 (Dice.d 1 8 |> Dice.plus 3) Bludgeoning false
            attack "Verdant Wisp" 5 (Dice.d 3 6) Radiant true ]
          [ "studded-leather-armor" ]
          450
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Vine Staff"; "Verdant Wisp" ]))
      |> withTraits [ AddsDamage("Vine Staff", Dice.d 1 4, DamageType.Poison) ]
      statBlock
          "priest"
          "Priest"
          13
          (Dice.d 7 8 |> Dice.plus 7)
          (16, 10, 12, 13, 16, 13)
          [ Perception ]
          [ Medicine; Religion ]
          []
          [ attack "Mace" 5 (Dice.d 1 6 |> Dice.plus 3) Bludgeoning false
            attack "Radiant Flame" 5 (Dice.d 2 10) Radiant true ]
          [ "chain-shirt"; "mace" ]
          450
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Mace"; "Radiant Flame" ]))
      |> withTraits [ AddsDamage("Mace", Dice.d 2 4, Radiant) ]
      statBlock
          "berserker"
          "Berserker"
          13
          (Dice.d 9 8 |> Dice.plus 27)
          (16, 12, 17, 9, 11, 9)
          []
          []
          []
          [ attack "Greataxe" 5 (Dice.d 1 12 |> Dice.plus 3) Slashing false ]
          [ "greataxe"; "hide-armor" ]
          450
          Cruel
      statBlock
          "guard-captain"
          "Guard Captain"
          18
          (Dice.d 10 8 |> Dice.plus 30)
          (18, 14, 16, 12, 14, 13)
          [ Athletics; Perception ]
          []
          []
          [ attack "Longsword" 6 (Dice.d 2 10 |> Dice.plus 4) Slashing false
            attack "Javelin" 6 (Dice.d 3 6 |> Dice.plus 4) Piercing true ]
          [ "breastplate"; "javelin"; "longsword"; "shield" ]
          1100
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Longsword"; "Javelin" ]))
      statBlock
          "cultist-fanatic"
          "Cultist Fanatic"
          13
          (Dice.d 8 8 |> Dice.plus 8)
          (11, 14, 12, 10, 14, 13)
          [ Deception; Persuasion; Religion ]
          []
          [ Wisdom ]
          [ attack "Pact Blade" 4 (Dice.d 1 8 |> Dice.plus 2) Slashing false ]
          [ "leather-armor" ]
          450
          Cruel
      |> withTraits [ AddsDamage("Pact Blade", Dice.d 2 6, Necrotic) ]
      // undead
      statBlock
          "ghoul"
          "Ghoul"
          12
          (Dice.d 5 8)
          (13, 15, 10, 7, 10, 6)
          []
          []
          []
          [ attack "Bite" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing false
            attack "Claw" 4 (Dice.d 1 4 |> Dice.plus 2) Slashing false ]
          []
          200
          Mindless
      |> withMultiattack (AnyOf(2, [ "Bite" ]))
      |> withTraits [ AddsDamage("Bite", Dice.d 1 6, Necrotic); Immune DamageType.Poison ]
      statBlock
          "wight"
          "Wight"
          14
          (Dice.d 11 8 |> Dice.plus 33)
          (15, 14, 16, 10, 13, 15)
          [ Perception; Stealth ]
          []
          []
          [ attack "Necrotic Sword" 4 (Dice.d 1 8 |> Dice.plus 2) Slashing false
            attack "Necrotic Bow" 4 (Dice.d 1 8 |> Dice.plus 2) Piercing true ]
          [ "studded-leather-armor" ]
          700
          Cruel
      |> withMultiattack (AnyOf(2, [ "Necrotic Sword"; "Necrotic Bow" ]))
      |> withTraits
          [ AddsDamage("Necrotic Sword", Dice.d 1 8, Necrotic)
            AddsDamage("Necrotic Bow", Dice.d 1 8, Necrotic)
            Resists Necrotic
            Immune DamageType.Poison ]
      statBlock
          "shadow"
          "Shadow"
          12
          (Dice.d 5 8 |> Dice.plus 5)
          (6, 14, 13, 6, 10, 8)
          []
          [ Stealth ]
          []
          [ attack "Draining Swipe" 4 (Dice.d 1 6 |> Dice.plus 2) Necrotic false ]
          []
          100
          Mindless
      |> withTraits (
          [ Vulnerable Radiant ]
          @ List.map Resists [ Acid; Cold; Fire; Lightning; Thunder ]
          @ List.map Immune [ Necrotic; DamageType.Poison ]
      )
      |> silent
      statBlock
          "specter"
          "Specter"
          12
          (Dice.d 5 8)
          (1, 14, 11, 10, 10, 11)
          []
          []
          []
          [ attack "Life Drain" 4 (Dice.d 2 6) Necrotic false ]
          []
          200
          Mindless
      |> withTraits (bodiless @ List.map Immune [ Necrotic; DamageType.Poison ])
      |> silent
      statBlock
          "ghost"
          "Ghost"
          11
          (Dice.d 10 8)
          (7, 13, 10, 10, 12, 17)
          []
          []
          []
          [ attack "Withering Touch" 5 (Dice.d 3 10 |> Dice.plus 3) Necrotic false ]
          []
          1100
          Disciplined
      |> withMultiattack (AnyOf(2, [ "Withering Touch" ]))
      |> withTraits (bodiless @ List.map Immune [ Necrotic; DamageType.Poison ])
      // made things
      statBlock
          "animated-armor"
          "Animated Armor"
          18
          (Dice.d 6 8 |> Dice.plus 6)
          (14, 11, 13, 1, 3, 1)
          []
          []
          []
          [ attack "Slam" 4 (Dice.d 1 6 |> Dice.plus 2) Bludgeoning false ]
          []
          200
          Mindless
      |> withMultiattack (AnyOf(2, [ "Slam" ]))
      |> withTraits [ Immune DamageType.Poison; Immune Psychic ]
      |> silent
      statBlock
          "gargoyle"
          "Gargoyle"
          15
          (Dice.d 9 8 |> Dice.plus 27)
          (15, 11, 16, 6, 11, 7)
          []
          [ Stealth ]
          []
          [ attack "Claw" 4 (Dice.d 2 4 |> Dice.plus 2) Slashing false ]
          []
          450
          Cruel
      |> withMultiattack (AnyOf(2, [ "Claw" ]))
      |> withTraits [ Immune DamageType.Poison ]
      statBlock
          "shield-guardian"
          "Shield Guardian"
          17
          (Dice.d 15 10 |> Dice.plus 60)
          (18, 8, 18, 7, 10, 3)
          []
          []
          []
          [ attack "Fist" 7 (Dice.d 2 6 |> Dice.plus 4) Bludgeoning false ]
          []
          2900
          Mindless
      |> withMultiattack (AnyOf(2, [ "Fist" ]))
      |> withTraits [ AddsDamage("Fist", Dice.d 2 6, Force); Immune DamageType.Poison ]
      |> silent
      // beasts
      statBlock
          "giant-crab"
          "Giant Crab"
          15
          (Dice.d 3 8)
          (13, 13, 11, 1, 9, 3)
          [ Stealth ]
          []
          []
          [ attack "Claw" 3 (Dice.d 1 6 |> Dice.plus 1) Bludgeoning false ]
          []
          25
          Pack
      |> silent
      statBlock
          "giant-octopus"
          "Giant Octopus"
          11
          (Dice.d 7 10 |> Dice.plus 7)
          (17, 13, 13, 5, 10, 4)
          []
          [ Perception; Stealth ]
          []
          [ attack "Tentacles" 5 (Dice.d 2 6 |> Dice.plus 3) Bludgeoning false ]
          []
          200
          Pack
      |> silent
      statBlock
          "hunter-shark"
          "Hunter Shark"
          12
          (Dice.d 6 10 |> Dice.plus 12)
          (18, 14, 15, 1, 10, 4)
          [ Perception ]
          []
          []
          [ attack "Bite" 6 (Dice.d 3 6 |> Dice.plus 4) Piercing false ]
          []
          450
          Pack
      |> silent
      statBlock
          "crocodile"
          "Crocodile"
          12
          (Dice.d 2 10 |> Dice.plus 2)
          (15, 10, 13, 2, 10, 5)
          [ Stealth ]
          []
          [ Constitution ]
          [ attack "Bite" 4 (Dice.d 1 8 |> Dice.plus 2) Piercing false ]
          []
          100
          Pack
      |> silent
      statBlock
          "giant-spider"
          "Giant Spider"
          14
          (Dice.d 4 10 |> Dice.plus 4)
          (14, 16, 12, 2, 11, 4)
          []
          [ Perception; Stealth ]
          []
          [ attack "Bite" 5 (Dice.d 1 8 |> Dice.plus 3) Piercing false ]
          []
          200
          Pack
      |> withTraits [ AddsDamage("Bite", Dice.d 2 6, DamageType.Poison) ]
      |> silent
      statBlock
          "giant-centipede"
          "Giant Centipede"
          14
          (Dice.d 2 6 |> Dice.plus 2)
          (5, 14, 12, 1, 7, 3)
          []
          []
          []
          [ attack "Bite" 4 (Dice.d 1 4 |> Dice.plus 2) Piercing false ]
          []
          50
          Pack
      |> silent
      statBlock
          "mastiff"
          "Mastiff"
          12
          (Dice.d 1 8 |> Dice.plus 1)
          (13, 14, 12, 3, 12, 7)
          []
          [ Perception ]
          [ Wisdom ]
          [ attack "Bite" 3 (Dice.d 1 6 |> Dice.plus 1) Piercing false ]
          []
          25
          Pack
      |> withTraits [ KnocksProne "Bite" ]
      |> silent
      statBlock
          "giant-venomous-snake"
          "Giant Venomous Snake"
          14
          (Dice.d 2 8 |> Dice.plus 2)
          (10, 18, 13, 2, 10, 3)
          [ Perception ]
          []
          []
          [ attack "Bite" 6 (Dice.d 1 4 |> Dice.plus 4) Piercing false ]
          []
          50
          Pack
      |> withTraits [ AddsDamage("Bite", Dice.d 1 8, DamageType.Poison) ]
      |> silent
      statBlock
          "dire-wolf"
          "Dire Wolf"
          14
          (Dice.d 3 10 |> Dice.plus 6)
          (17, 15, 15, 3, 12, 7)
          [ Stealth ]
          [ Perception ]
          []
          [ attack "Bite" 5 (Dice.d 1 10 |> Dice.plus 3) Piercing false ]
          []
          200
          Pack
      |> withTraits [ PackTactics; KnocksProne "Bite" ]
      |> silent
      statBlock
          "polar-bear"
          "Polar Bear"
          12
          (Dice.d 5 10 |> Dice.plus 15)
          (20, 14, 16, 2, 13, 7)
          [ Stealth ]
          [ Perception ]
          []
          [ attack "Rend" 7 (Dice.d 1 8 |> Dice.plus 5) Slashing false ]
          []
          450
          Pack
      |> withMultiattack (AnyOf(2, [ "Rend" ]))
      |> withTraits [ Resists Cold ]
      |> silent
      statBlock
          "swarm-of-rats"
          "Swarm of Rats"
          10
          (Dice.d 4 8 |> Dice.plus -4)
          (9, 11, 9, 2, 10, 3)
          []
          []
          [ Dexterity ]
          [ attack "Bites" 2 (Dice.d 2 4) Piercing false ]
          []
          50
          Pack
      |> withTraits (List.map Resists [ Bludgeoning; Piercing; Slashing ])
      |> silent
      // monsters, and people of other kinds
      statBlock
          "harpy"
          "Harpy"
          11
          (Dice.d 7 8 |> Dice.plus 7)
          (12, 13, 12, 7, 10, 13)
          []
          []
          []
          [ attack "Claw" 3 (Dice.d 2 4 |> Dice.plus 1) Slashing false ]
          []
          200
          Cruel
      statBlock
          "merfolk-skirmisher"
          "Merfolk Skirmisher"
          11
          (Dice.d 2 8 |> Dice.plus 2)
          (10, 13, 12, 11, 14, 12)
          []
          []
          []
          [ attack "Ocean Spear" 2 (Dice.d 1 6) Piercing false ]
          []
          25
          Disciplined
      |> withTraits [ AddsDamage("Ocean Spear", Dice.d 1 4, Cold) ]
      statBlock
          "kobold-warrior"
          "Kobold Warrior"
          14
          (Dice.d 3 6 |> Dice.plus -3)
          (7, 15, 9, 8, 7, 8)
          []
          []
          []
          [ attack "Dagger" 4 (Dice.d 1 4 |> Dice.plus 2) Piercing false ]
          [ "dagger" ]
          25
          Cowardly
      |> withTraits [ PackTactics ]
      statBlock
          "goblin-boss"
          "Goblin Boss"
          17
          (Dice.d 6 6)
          (10, 15, 10, 10, 8, 10)
          []
          [ Stealth ]
          []
          [ attack "Scimitar" 4 (Dice.d 1 6 |> Dice.plus 2) Slashing false
            attack "Shortbow" 4 (Dice.d 1 6 |> Dice.plus 2) Piercing true ]
          [ "chain-shirt"; "scimitar"; "shield"; "shortbow" ]
          200
          Cowardly
      |> withMultiattack (AnyOf(2, [ "Scimitar"; "Shortbow" ]))
      statBlock
          "troll"
          "Troll"
          15
          (Dice.d 9 10 |> Dice.plus 45)
          (18, 13, 20, 7, 9, 7)
          []
          [ Perception ]
          []
          [ attack "Rend" 7 (Dice.d 2 6 |> Dice.plus 4) Slashing false ]
          []
          1800
          Cruel
      |> withMultiattack (AnyOf(3, [ "Rend" ]))
      statBlock
          "hill-giant"
          "Hill Giant"
          13
          (Dice.d 10 12 |> Dice.plus 40)
          (21, 8, 19, 5, 9, 6)
          [ Perception ]
          []
          []
          [ attack "Tree Club" 8 (Dice.d 3 8 |> Dice.plus 5) Bludgeoning false
            attack "Trash Lob" 8 (Dice.d 2 10 |> Dice.plus 5) Bludgeoning true ]
          []
          1800
          Cruel
      |> withMultiattack (AnyOf(2, [ "Tree Club"; "Trash Lob" ]))
      |> withTraits [ KnocksProne "Tree Club" ]
      statBlock
          "griffon"
          "Griffon"
          12
          (Dice.d 7 10 |> Dice.plus 21)
          (18, 15, 16, 2, 13, 8)
          []
          [ Perception ]
          []
          [ attack "Rend" 6 (Dice.d 1 8 |> Dice.plus 4) Piercing false ]
          []
          450
          Pack
      |> withMultiattack (AnyOf(2, [ "Rend" ]))
      |> silent
      statBlock
          "dryad"
          "Dryad"
          16
          (Dice.d 5 8)
          (10, 12, 11, 14, 15, 18)
          [ Perception ]
          [ Stealth ]
          []
          [ attack "Vine Lash" 6 (Dice.d 1 8 |> Dice.plus 4) Slashing false
            attack "Thorn Burst" 6 (Dice.d 1 6 |> Dice.plus 4) Piercing true ]
          []
          200
          Disciplined
      statBlock
          "green-hag"
          "Green Hag"
          17
          (Dice.d 11 8 |> Dice.plus 33)
          (18, 12, 16, 13, 14, 14)
          [ Deception; Perception; Stealth ]
          [ Arcana ]
          []
          [ attack "Claw" 6 (Dice.d 1 8 |> Dice.plus 4) Slashing false ]
          []
          700
          Cruel
      |> withMultiattack (AnyOf(2, [ "Claw" ]))
      |> withTraits [ AddsDamage("Claw", Dice.d 1 6, DamageType.Poison) ]
      statBlock
          "winter-wolf"
          "Winter Wolf"
          13
          (Dice.d 10 10 |> Dice.plus 20)
          (18, 13, 14, 7, 12, 8)
          []
          [ Perception; Stealth ]
          []
          [ attack "Bite" 6 (Dice.d 2 6 |> Dice.plus 4) Piercing false ]
          []
          700
          Pack
      |> withTraits [ PackTactics; KnocksProne "Bite"; Immune Cold ]
      statBlock
          "owlbear"
          "Owlbear"
          13
          (Dice.d 7 10 |> Dice.plus 21)
          (20, 12, 17, 3, 12, 7)
          []
          [ Perception ]
          []
          [ attack "Rend" 7 (Dice.d 2 8 |> Dice.plus 5) Slashing false ]
          []
          700
          Pack
      |> withMultiattack (AnyOf(2, [ "Rend" ]))
      |> silent
      statBlock
          "gray-ooze"
          "Gray Ooze"
          9
          (Dice.d 3 8 |> Dice.plus 9)
          (12, 6, 16, 1, 6, 2)
          []
          [ Stealth ]
          []
          [ attack "Pseudopod" 3 (Dice.d 2 8 |> Dice.plus 1) Acid false ]
          []
          100
          Mindless
      |> withTraits (List.map Resists [ Acid; Cold; Fire ])
      |> silent
      statBlock
          "young-white-dragon"
          "Young White Dragon"
          17
          (Dice.d 13 10 |> Dice.plus 52)
          (18, 10, 18, 6, 11, 12)
          [ Stealth ]
          [ Perception ]
          [ Dexterity; Wisdom ]
          [ attack "Rend" 7 (Dice.d 2 4 |> Dice.plus 4) Slashing false ]
          []
          2300
          Cruel
      |> withMultiattack (AnyOf(3, [ "Rend" ]))
      |> withTraits [ AddsDamage("Rend", Dice.d 1 4, Cold); Immune Cold ]
      // animals a stray may be (#319); not kept: the goat's charge
      statBlock
          "cat"
          "Cat"
          12
          (Dice.d 1 4)
          (3, 15, 10, 3, 12, 7)
          [ Perception; Stealth ]
          []
          [ Dexterity ]
          [ attack "Scratch" 4 one Slashing false ]
          []
          10
          Pack
      |> silent
      statBlock
          "mule"
          "Mule"
          10
          (Dice.d 2 8 |> Dice.plus 2)
          (14, 10, 13, 2, 10, 5)
          []
          []
          [ Strength ]
          [ attack "Hooves" 4 (Dice.d 1 4 |> Dice.plus 2) Bludgeoning false ]
          []
          25
          Pack
      |> silent
      statBlock
          "riding-horse"
          "Riding Horse"
          11
          (Dice.d 2 10 |> Dice.plus 2)
          (16, 13, 12, 2, 11, 7)
          []
          []
          []
          [ attack "Hooves" 5 (Dice.d 1 8 |> Dice.plus 3) Bludgeoning false ]
          []
          50
          Pack
      |> silent
      statBlock
          "raven"
          "Raven"
          12
          (Dice.d 1 4)
          (2, 14, 10, 5, 13, 6)
          [ Perception ]
          []
          []
          [ attack "Beak" 4 one Piercing false ]
          []
          10
          Pack
      |> silent
      statBlock
          "hawk"
          "Hawk"
          13
          (Dice.d 1 4 |> Dice.plus -1)
          (5, 16, 8, 2, 14, 6)
          []
          [ Perception ]
          []
          [ attack "Talons" 5 one Slashing false ]
          []
          10
          Pack
      |> silent
      statBlock
          "goat"
          "Goat"
          10
          (Dice.d 1 8)
          (11, 10, 11, 2, 10, 5)
          [ Perception ]
          []
          [ Strength ]
          [ attack "Ram" 2 one Bludgeoning false ]
          []
          10
          Pack
      |> silent ]

/// Every stat block: those the storyteller may name, then those that wait.
let statBlocks: StatBlock list = offeredBlocks @ waitingBlocks

let tryStatBlock key = statBlocks |> List.tryFind (fun block -> block.Key = key)

/// How a character with this stat block fights (#100). None, or a key no block has (an old NPC, a PC): Disciplined,
/// which is code's plain spread of attacks (#118).
let temperament (key: string option) =
    key |> Option.bind tryStatBlock |> Option.map _.Temperament |> Option.defaultValue Disciplined

/// Whether a character's stat block has this trait (#346). Read by key, so a creature in a saved story has it too; a
/// hero, who has no stat block, has none.
let hasTrait (it: Trait) (key: string option) =
    key |> Option.bind tryStatBlock |> Option.exists (fun block -> List.contains it block.Traits)

/// The stat blocks whose type is Undead. None here is a Fiend.
let private undead = set [ "ghost"; "ghoul"; "shadow"; "skeleton"; "specter"; "wight"; "zombie" ]

/// The stat blocks whose size is Large or Huge.
let private large =
    set
        [ "brown-bear"
          "crocodile"
          "dire-wolf"
          "giant-octopus"
          "giant-spider"
          "griffon"
          "hill-giant"
          "hunter-shark"
          "ogre"
          "owlbear"
          "polar-bear"
          "shield-guardian"
          "troll"
          "winter-wolf"
          "young-white-dragon" ]

/// Whether a creature with this stat block is Undead (#405).
let isUndead (key: string option) = key |> Option.exists undead.Contains

/// Whether a creature with this stat block is Large or larger (#405).
let isLarge (key: string option) = key |> Option.exists large.Contains

/// The damage of another type that a hit with this line adds (#367).
let addedDamage (line: string) (key: string option) =
    key
    |> Option.bind tryStatBlock
    |> Option.map _.Traits
    |> Option.defaultValue []
    |> List.choose (function
        | AddsDamage(name, dice, damageType) when name = line -> Some(dice, damageType)
        | _ -> None)

/// Whether a creature with this stat block can speak: someone with none, or with a key no block has, can.
let talks (key: string option) = key |> Option.bind tryStatBlock |> Option.forall _.Talks

/// The default for a person with no stat block of their own.
let commoner =
    match tryStatBlock "commoner" with
    | Some block -> block
    | None -> failwith "Srd.statBlocks has no \"commoner\" stat block: every person without one is made from it"

// ---------- keys the Resolver may write (#184) ----------

/// The word for no stat block in the Resolver's `StatBlock` enum (#184): a person made as a commoner. A word, not JSON
/// null: given a free string, the Resolver wrote the string "null" (DECISIONS 11 Dec).
let noKey = "none"

/// The stat-block keys a new character may be made from, in data order (the Resolver's `StatBlock` enum, then `noKey`).
let statBlockKeys = offeredBlocks |> List.map _.Key

/// A key the Resolver wrote, with `noKey` read as None in any case (the one place the word is read): the stat block,
/// and the free-text item `SrdKey`, which the Resolver also writes as "none" since the StatBlock line says it (#184).
let chosen (key: string option) =
    key
    |> Option.filter (fun key -> not (key.Trim().Equals(noKey, System.StringComparison.OrdinalIgnoreCase)))

/// A stat block's Proficiency Bonus, from its Challenge Rating: 3 from CR 5 (1,800 XP) to CR 8, the strongest here.
let blockProficiency (block: StatBlock) = if block.Xp < 1800 then 2 else 3

/// The SRD's fixed-value average: dice average rounded down, plus the bonus (2d8+2 -> 11).
let average (dice: Dice) = dice.Count * (dice.Sides + 1) / 2 + dice.Bonus
