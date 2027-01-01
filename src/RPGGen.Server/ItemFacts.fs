/// What the card of a thing tells (#648): what it is, its numbers in its holder's hands, and what it is worth. All by code.
module RPGGen.Server.ItemFacts

open RPGGen.Core

/// What ordinary things are, by their name in the price list. Only what the thing is for: no rule that the game does not keep.
let private purposes =
    Map.ofList
        [ "acid", "A vial that burns what it is thrown on."
          "alchemist's fire", "A sticky fluid that catches fire in the air."
          "antitoxin", "A vial drunk against poison."
          "arrow", "For a bow. Each shot uses one."
          "backpack", "Carries the rest of what you own."
          "ball bearings", "A bag of little metal balls, to spill where somebody will run."
          "basic poison", "A vial to coat a blade or an arrow."
          "bedroll", "A warmer, drier night out of doors."
          "blanket", "A warmer night."
          "book", "Worth opening, if its subject is the one you need."
          "book of occult lore", "Old notes on things that most people leave alone."
          "bullseye lantern", "Throws a narrow beam of light a long way. Burns oil."
          "caltrops", "A bag of spikes, to scatter where somebody will tread."
          "candle", "A small light for an hour."
          "chain", "Ten feet of it, far harder to break than rope."
          "climber's kit", "Pitons, boot tips, gloves and a harness, for a hard climb."
          "component pouch", "The small things that spells ask for."
          "crossbow bolt", "For a crossbow. Each shot uses one."
          "crowbar", "For what is nailed, stuck or shut."
          "crystal", "A focus: a caster's magic goes through it."
          "flute", "For playing. A bard's magic goes through it."
          "grappling hook", "Tie a rope to it and throw it at something high."
          "healer's kit", "Bandages and salves, to steady somebody who is dying."
          "herbalism kit", "For knowing plants, and for making remedies from them."
          "holy symbol", "The sign of a faith: a cleric's or a paladin's magic goes through it."
          "holy water", "A blessed flask that burns fiends and the undead."
          "hooded lantern", "Light all round, or hardly any with its hood down. Burns oil."
          "hunting trap", "Steel jaws that close on whatever steps in them."
          "ink", "For writing."
          "ink pen", "For writing."
          "lamp", "A small light all round. Burns oil."
          "lute", "For playing. A bard's magic goes through it."
          "magnifying glass", "For looking closely at small things, or lighting a fire in the sun."
          "manacles", "Lock somebody's wrists together."
          "mirror", "Steel, hand-sized. Good for looking round a corner."
          "net", "Thrown to tangle somebody."
          "oil", "Fuel for a lamp or a lantern. It burns wherever it is spilled."
          "orb", "A focus: a caster's magic goes through it."
          "parchment", "For writing or drawing on."
          "portable ram", "For breaking down a door."
          "quiver", "Holds arrows."
          "rations", "Food that keeps, for the road."
          "robe", "Plain clothing, long and loose."
          "rope", "Fifty feet of it: for climbing, tying and lowering."
          "shovel", "For digging."
          "sling bullet", "For a sling. Each shot uses one."
          "spellbook", "A wizard's spells, written down."
          "sprig of mistletoe", "A focus: a druid's magic goes through it."
          "spyglass", "Brings what is far off closer."
          "tent", "Shelter for two."
          "thieves' tools", "Picks, a file and a little mirror, for locks and traps."
          "tinderbox", "Flint, steel and tinder, to light a fire."
          "torch", "Light for an hour. It can also set things alight."
          "waterskin", "Water for the road." ]

let private purpose (item: Item) =
    let name = item.Name.Trim().ToLowerInvariant().Replace('’', '\'')

    [ name; name.TrimEnd 's' ] |> List.tryPick purposes.TryFind

let private property (weapon: Srd.WeaponData) =
    function
    | "finesse" -> Some "Finesse: struck with Strength or Dexterity, whichever is better"
    | "light" -> Some "Light"
    | "heavy" -> Some "Heavy: clumsy for somebody without the strength or the skill for it"
    | "two-handed" -> Some "Two-handed"
    | "versatile" -> Some "Versatile: hits harder in both hands, with no shield"
    | "thrown" -> Some "Can be thrown"
    | "reach" -> Some "Long reach"
    | "loading" -> Some "Slow to load: one shot a turn"
    | "ammunition" when weapon.Ranged -> Some "Needs ammunition"
    | _ -> None

let private signed number = if number < 0 then $"−{-number}" else $"+{number}"

let private ofArmor (holder: Character) (armor: Srd.ArmorData) =
    [ match armor.DexCap with
      | Some 0 -> $"Armour Class {armor.BaseAc}"
      | Some most -> $"Armour Class {armor.BaseAc}, plus Dexterity up to +{most}"
      | None -> $"Armour Class {armor.BaseAc}, plus Dexterity"
      if armor.StealthDisadvantage then
          "Noisy: Disadvantage on Stealth"
      if not (Sheet.armorTrained holder armor) then
          $"{holder.Name} is not trained to wear it" ]

let private ofWeapon (world: World) (holder: Character) (item: Item) (weapon: Srd.WeaponData) =
    [ if World.isAnimal holder then
          $"{Dice.format weapon.Damage} {(string weapon.DamageType).ToLowerInvariant()}"
      else
          let line = Sheet.attackWith world holder (Some item.Id)

          $"{signed line.ToHit} to hit, {Dice.format line.Damage} {(string line.DamageType).ToLowerInvariant()} damage"
      if weapon.Ranged then
          "Strikes from a distance"
      yield! weapon.Properties |> List.choose (property weapon) ]

/// What it does, one fact a line.
let facts (world: World) (holder: Character) (item: Item) : string list =
    [ match item with
      | Sheet.ShieldItem shield -> $"+{shield.BaseAc} Armour Class"
      | Sheet.BodyArmorItem armor -> yield! ofArmor holder armor
      | _ ->
          match item.Kind with
          | Weapon key -> yield! Srd.tryWeapon key |> Option.map (ofWeapon world holder item) |> Option.defaultValue []
          | _ ->
              match Potions.healing item |> Option.bind Srd.healDice with
              | Some dice -> $"Drink it to heal {Dice.format dice} hit points"
              | None -> ()
      match item.Kind, Trade.givenFor item with
      | Treasure _, _
      | _, None -> ()
      | _, Some gold when item.Quantity > 1 -> $"A trader gives about {Gold.words gold} for them all"
      | _, Some gold -> $"A trader gives about {Gold.words gold}" ]

/// What it is: its own words, or what any such thing is for.
let about (item: Item) =
    if System.String.IsNullOrWhiteSpace item.Description then
        purpose item |> Option.defaultValue ""
    else
        item.Description
