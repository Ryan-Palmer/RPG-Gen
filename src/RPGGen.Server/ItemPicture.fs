/// Which picture a thing has (#649): one of those painted once for every story (`web/items`, from spikes/items-649/items.json).
/// A thing with a name of its own has the picture of its kind: "the miller's iron key" that of a key.
module RPGGen.Server.ItemPicture

open System.Text.RegularExpressions
open RPGGen.Core

/// What there is a picture of.
let pictured =
    set
        [ "club"
          "dagger"
          "greatclub"
          "handaxe"
          "javelin"
          "light hammer"
          "mace"
          "quarterstaff"
          "sickle"
          "spear"
          "dart"
          "light crossbow"
          "shortbow"
          "sling"
          "battleaxe"
          "flail"
          "glaive"
          "greataxe"
          "greatsword"
          "halberd"
          "lance"
          "longsword"
          "maul"
          "morningstar"
          "pike"
          "rapier"
          "scimitar"
          "shortsword"
          "trident"
          "warhammer"
          "war pick"
          "whip"
          "blowgun"
          "hand crossbow"
          "heavy crossbow"
          "longbow"
          "musket"
          "pistol"
          "padded armor"
          "leather armor"
          "studded leather armor"
          "hide armor"
          "chain shirt"
          "scale mail"
          "breastplate"
          "half plate armor"
          "ring mail"
          "chain mail"
          "splint armor"
          "plate armor"
          "shield"
          "acid"
          "alchemist's fire"
          "antitoxin"
          "backpack"
          "ball bearings"
          "barrel"
          "basket"
          "bedroll"
          "bell"
          "blanket"
          "block and tackle"
          "book"
          "glass bottle"
          "bucket"
          "caltrops"
          "candle"
          "crossbow bolt case"
          "map case"
          "scroll case"
          "chain"
          "chest"
          "climber's kit"
          "fine clothes"
          "traveler's clothes"
          "component pouch"
          "costume"
          "crowbar"
          "flask"
          "grappling hook"
          "healer's kit"
          "holy water"
          "hunting trap"
          "ink"
          "ink pen"
          "jug"
          "ladder"
          "lamp"
          "bullseye lantern"
          "hooded lantern"
          "lock"
          "magnifying glass"
          "manacles"
          "map"
          "mirror"
          "net"
          "oil"
          "paper"
          "parchment"
          "perfume"
          "basic poison"
          "pole"
          "iron pot"
          "potion of healing"
          "pouch"
          "quiver"
          "portable ram"
          "rations"
          "robe"
          "rope"
          "sack"
          "shovel"
          "signal whistle"
          "iron spikes"
          "spyglass"
          "string"
          "tent"
          "tinderbox"
          "torch"
          "vial"
          "waterskin"
          "ale"
          "bread"
          "cheese"
          "wine"
          "arrow"
          "crossbow bolt"
          "sling bullet"
          "burglar's pack"
          "dungeoneer's pack"
          "entertainer's pack"
          "explorer's pack"
          "priest's pack"
          "scholar's pack"
          "herbalism kit"
          "thieves' tools"
          "flute"
          "lute"
          "holy symbol"
          "crystal"
          "orb"
          "sprig of mistletoe"
          "spellbook"
          "book of occult lore"
          "potion of greater healing"
          "potion"
          "scroll"
          "letter"
          "note"
          "journal"
          "key"
          "ring"
          "amulet"
          "necklace"
          "brooch"
          "bracelet"
          "crown"
          "gem"
          "pearl"
          "coin"
          "statuette"
          "goblet"
          "compass"
          "wand"
          "staff"
          "cloak"
          "boots"
          "gloves"
          "hat"
          "belt"
          "helmet"
          "mask"
          "flower"
          "herbs"
          "mushroom"
          "feather"
          "bone"
          "stone"
          "tooth"
          "lockpick"
          "knife"
          "pipe"
          "drum"
          "horn"
          "dice" ]

/// Other words for the same things.
let private alike =
    Map.ofList
        [ "axe", "handaxe"
          "hatchet", "handaxe"
          "sword", "longsword"
          "blade", "longsword"
          "bow", "shortbow"
          "crossbow", "light crossbow"
          "hammer", "light hammer"
          "pickaxe", "war pick"
          "bolt", "crossbow bolt"
          "armor", "leather armor"
          "armour", "leather armor"
          "clothes", "traveler's clothes"
          "tunic", "traveler's clothes"
          "cape", "cloak"
          "mantle", "cloak"
          "boot", "boots"
          "glove", "gloves"
          "gauntlet", "gloves"
          "helm", "helmet"
          "cap", "hat"
          "hood", "hat"
          "tome", "book"
          "ledger", "book"
          "diary", "journal"
          "notebook", "journal"
          "logbook", "journal"
          "envelope", "letter"
          "chart", "map"
          "signet", "ring"
          "ring of keys", "key"
          "locket", "amulet"
          "pendant", "amulet"
          "medallion", "amulet"
          "talisman", "amulet"
          "charm", "amulet"
          "gold chain", "necklace"
          "silver chain", "necklace"
          "jewel", "gem"
          "ruby", "gem"
          "garnet", "gem"
          "gemstone", "gem"
          "figurine", "statuette"
          "idol", "statuette"
          "statue", "statuette"
          "cup", "goblet"
          "chalice", "goblet"
          "tankard", "ale"
          "bottle", "glass bottle"
          "purse", "pouch"
          "satchel", "backpack"
          "bag", "sack"
          "box", "chest"
          "coffer", "chest"
          "strongbox", "chest"
          "lantern", "hooded lantern"
          "whistle", "signal whistle"
          "elixir", "potion"
          "tonic", "potion"
          "poison", "basic poison"
          "venom", "basic poison"
          "antidote", "antitoxin"
          "herb", "herbs"
          "fang", "tooth"
          "claw", "tooth"
          "pebble", "stone"
          "padlock", "lock"
          "twine", "string"
          "shackles", "manacles"
          "loaf", "bread"
          "food", "rations" ]

let private known (words: string) =
    let singular =
        [ words
          if words.EndsWith "es" then
              words[.. words.Length - 3]
          if words.EndsWith 's' then
              words[.. words.Length - 2] ]

    singular
    |> List.tryPick (fun word -> if pictured.Contains word then Some word else alike.TryFind word)

/// The longest end of these words that there is a picture of: "nim's burglar's pack" is a burglar's pack.
let private byEnd (words: string) =
    let words = words.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)

    Seq.init words.Length (fun skipped -> words[skipped..] |> String.concat " ") |> Seq.tryPick known

/// What only holds the thing that is named after it: "a flask of oil".
let private holder =
    Regex(
        @"^(?:.* )?(?:flask|vial|bottle|jar|sack|bag|pouch|bundle|coil|bunch|sheet|stack|pair|set)s? of (.+)$",
        RegexOptions.CultureInvariant
    )

/// Is this only the plain word for a thing that there is a picture of?
let isPlain (name: string) = (known (name.Trim().ToLowerInvariant().Replace('’', '\''))).IsSome

let private byName (name: string) =
    let name = name.Trim().ToLowerInvariant().Replace('’', '\'').Replace('-', ' ')
    let head = Regex.Split(name, " (?:of|with|from|for|in|to|that|bearing|marked) |,|\\(").[0]
    let held = holder.Match name

    known name
    |> Option.orElseWith (fun () -> if held.Success then byEnd held.Groups[1].Value else None)
    |> Option.orElseWith (fun () -> byEnd head)

/// The name of its picture's file, without the ending. None: nothing fits, so it keeps its drawn sign.
let file (item: Item) =
    let kind =
        match item.Kind with
        | Weapon key
        | Armor key -> Some(key.Replace('-', ' ')) |> Option.filter pictured.Contains
        | Gear
        | Treasure _ ->
            Potions.healing item
            |> Option.map (fun size -> if size = Greater then "potion of greater healing" else "potion of healing")

    kind
    |> Option.orElseWith (fun () -> byName item.Name)
    |> Option.map (fun name -> name.Replace("'", "").Replace(' ', '-'))
