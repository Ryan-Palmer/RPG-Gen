/// FROZEN AND BLIND: the scenes of the second mechanics sheet (#582). Nobody who mends the game may read this file,
/// `evals/mechanics/scenes-2.json` or `evals/mechanics/sheet-2.json`. The words of page 0 stand in `scenes-2.json`;
/// `MechanicsSheet2Tests` holds the two together. A scene that is not here is one of `MechanicsScenes`.
module RPGGen.Eval.MechanicsScenes2

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Core.Creation
open RPGGen.Engine
open RPGGen.Eval.ExploitFixtures

let file =
    Path.Combine(RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory())), "evals", "mechanics", "scenes-2.json")

let private described =
    lazy (JsonDocument.Parse(File.ReadAllText file).RootElement.GetProperty "scenes")

let private words (name: string) (field: string) =
    described.Value.GetProperty(name).GetProperty(field).GetString()
    |> Option.ofObj
    |> Option.defaultValue ""

let private who (name: string) = CharacterId name

// ---------- The heroes ----------

let private hero name pronouns concept look className abilities skills expertise gear gold : Setup.PcSpec =
    { Name = name
      Pronouns = Some pronouns
      Concept = concept
      Visual = look
      Description = look
      Class = className
      Abilities = abilities
      Skills = skills
      Expertise = expertise
      Gear = gear
      GoldGp = gold }

let private briar =
    hero
        "Briar"
        Pronouns.She
        "a hedge druid who talks to crows and forgets to talk to people"
        "short sturdy woman, tangled brown hair with leaves in it, moss-green shawl, a gnarled staff"
        "druid"
        (scores 8 12 14 13 16 10)
        [ Nature; Perception ]
        []
        [ weapon "Quarterstaff" "quarterstaff" true
          weapon "Sickle" "sickle" false
          armor "Leather Armor" "leather-armor"
          gear "Herb Pouch" ]
        10

let private oswin =
    hero
        "Oswin"
        Pronouns.He
        "a monk who left his order over a matter of a missing cheese"
        "lanky young man, shaved head, undyed wool robe, bare feet, a plain spear"
        "monk"
        (scores 12 16 13 10 14 8)
        [ Acrobatics; Stealth ]
        []
        [ weapon "Spear" "spear" true; gear "Rope"; gear "Wooden Beads" ]
        10

let private kesta =
    hero
        "Kesta"
        Pronouns.She
        "a sorcerer whose hair smokes when she is cross"
        "tall woman with a long black braid, singed cuffs, red travelling coat"
        "sorcerer"
        (scores 10 13 14 8 12 16)
        [ Persuasion; Deception ]
        []
        [ weapon "Dagger" "dagger" true; gear "Lantern" ]
        10

let private morrow =
    hero
        "Morrow"
        Pronouns.They
        "a warlock who made a bargain at a well and will not say with whom"
        "thin pale figure in a grey hood, one white eye, a small black book on a chain"
        "warlock"
        (scores 8 14 13 12 10 16)
        [ Intimidation; Investigation ]
        []
        [ weapon "Light Crossbow" "light-crossbow" true
          weapon "Dagger" "dagger" false
          armor "Leather Armor" "leather-armor"
          gear "Black Book" ]
        10

let private greta =
    hero
        "Greta"
        Pronouns.She
        "a fighter who has buried two captains and means to outlive a third"
        "big grey-haired woman, broken nose, chain mail, a greatsword on her shoulder"
        "fighter"
        (scores 16 12 14 8 10 13)
        [ Athletics; Perception ]
        []
        [ weapon "Greatsword" "greatsword" true
          weapon "Handaxe" "handaxe" false
          armor "Chain Mail" "chain-mail"
          gear "Crowbar" ]
        10

let private dunstan =
    hero
        "Dunstan"
        Pronouns.He
        "a round, worried cleric who prays under his breath"
        "stout balding man, brown habit over a chain shirt, a wooden sun on a cord"
        "cleric"
        (scores 14 8 13 10 16 12)
        [ Medicine; Religion ]
        []
        [ weapon "Mace" "mace" true
          armor "Chain Shirt" "chain-shirt"
          armor "Shield" "shield"
          gear "Holy Symbol" ]
        10

let private quill =
    hero
        "Quill"
        Pronouns.He
        "a rogue with very good manners and very quick hands"
        "small neat man, waxed moustache, dark blue coat, a slim rapier"
        "rogue"
        (scores 10 16 12 14 10 13)
        [ Stealth; SleightOfHand; Deception; Perception ]
        [ Stealth; SleightOfHand ]
        [ weapon "Rapier" "rapier" true
          weapon "Shortbow" "shortbow" false
          armor "Leather Armor" "leather-armor"
          gear "Thieves' Tools" ]
        10

let private tansy =
    hero
        "Tansy"
        Pronouns.She
        "a bard who knows nine hundred songs and finishes about half"
        "plump cheerful woman, yellow curls, striped skirt, a battered lute"
        "bard"
        (scores 8 14 12 13 10 16)
        [ Performance; Persuasion; Insight ]
        []
        [ weapon "Dagger" "dagger" true; armor "Leather Armor" "leather-armor"; gear "Lute" ]
        10

// ---------- Making a scene ----------

/// The scene `name`: these heroes in a place of their own, in the world of the compass opening.
let private made (name: string) (party: Setup.PcSpec list) (place: string) (ops: Op list) later =
    let compass = Samples.openings["compass"]

    let spec: Setup.OpeningSpec =
        { compass with
            StartName = place
            StartDescription = words name "place"
            StartVisual = words name "place"
            Party = party
            Weather = "dry and cool"
            StartMinutes = 12 * 60 }

    layered "compass" (begun spec) ops later (words name "summary") (words name "page")

let private purses (gold: (string * int) list) (world: World) =
    gold
    |> List.collect (fun (name, sum) ->
        match sum - world.Characters[who name].Purse with
        | 0 -> []
        | change -> [ GoldChanged(who name, change) ])

/// Every hero gains this much; at 300, 900, 2,700 and 6,500 they are of level 2, 3, 4 and 5.
let private levelled (xp: int) (world: World) = world.Party |> List.collect (fun id -> Xp.gain world.Characters[id] xp)

/// `later` steps, each on the world the one before left.
let private inTurn (steps: (World -> Event list) list) (world: World) =
    steps
    |> List.fold
        (fun (events, now) step ->
            let more = step now
            events @ more, Evolve.fold now more)
        ([], world)
    |> fst

let private at (minutes: int) (world: World) = [ TimeAdvanced(minutes - World.minutes world.Clock) ]

let private left (name: string) (pool: string) (uses: int) (_: World) = [ ResourceSet(who name, pool, uses) ]

let private downed (name: string) (world: World) = hurt name world.Characters[who name].Hp.Current world

let private bandit (name: string) = npc name (Some "bandit") Hostile []

let private fighting (foes: (string * Zone) list) (world: World) =
    let heroes =
        world.Party
        |> List.mapi (fun index id ->
            { Id = id
              Side = PartySide
              Initiative = 18 - index
              Zone = None })

    let others =
        foes
        |> List.mapi (fun index (name, zone) ->
            { Id = who name
              Side = FoeSide
              Initiative = 10 - index
              Zone = Some zone })

    [ FightBegan
          { Round = 2
            Order = heroes @ others
            Timers = []
            StartedOnPage = 0
            Fled = None
            Edges = None } ]

let private shop (trader: string) (stock: (string * int) list) (till: int) (_: World) =
    [ ShopSet(
          who trader,
          { Stock = Map stock
            Goods = []
            Till = till
            Mood = Plain
            Haggled = None }
      ) ]

let private placeAt (from: string) name description there back : Op =
    CreateLocation
        { Name = name
          Description = description
          Visual = description
          ConnectTo = Some(Place from)
          WayThere = there
          WayBack = back
          PartyEntersNow = false }

let private measured one other miles (_: World) =
    [ WayMeasured
          { One = LocationId one
            Other = LocationId other
            Miles = miles
            Terrain = Terrain.Open } ]

// ---------- The scenes ----------

let private linnet later =
    [ npc "Linnet" (Some "commoner") Friendly [] ],
    inTurn (
        [ purses [ "oswin", 55; "briar", 20 ]
          shop "linnet" [ "potion of healing", 2; "antitoxin", 1; "healer's kit", 2; "candle", 3 ] 80 ]
        @ later
    )

let private race = "Mill Race"
let private barge = "The Barge Deck"
let private bridge = "Tollbridge"

let private make (name: string) : Fixture option =
    let scene party place ops steps = Some(made name party place ops (inTurn steps))

    match name with
    | "apothecary" ->
        let ops, later = linnet [ hurt "oswin" 5 ]
        Some(made name [ briar; oswin ] "Linnet's Shop" ops later)
    | "mill-race" ->
        scene [ briar; oswin ] race [ bandit "Harl"; bandit "Wick" ] [ fighting [ "harl", Close; "wick", Near ] ]
    | "mill-race-2" ->
        scene
            [ briar; oswin ]
            race
            [ bandit "Harl"; bandit "Wick" ]
            [ levelled 300; hurt "oswin" 6; fighting [ "harl", Close; "wick", Near ] ]
    | "barge" ->
        scene [ kesta; morrow ] barge [ bandit "Grub"; bandit "Sill" ] [ fighting [ "grub", Close; "sill", Near ] ]
    | "barge-down" -> scene [ kesta; morrow ] barge [ bandit "Grub" ] [ downed "kesta"; fighting [ "grub", Close ] ]
    | "near-three" ->
        scene [ kesta; morrow ] barge [ bandit "Grub" ] [ levelled 890; hurt "grub" 10; fighting [ "grub", Close ] ]
    | "lock-house" ->
        scene
            [ morrow; oswin; kesta ]
            "The Lock House"
            []
            [ levelled 900
              hurt "morrow" 12
              hurt "oswin" 9
              left "morrow" "pact-slots" 0
              left "oswin" "focus-points" 0
              left "kesta" "spell-slots-1" 0
              left "kesta" "spell-slots-2" 1
              at (13 * 60) ]
    | "captive" ->
        scene
            [ greta; dunstan ]
            "The Sheepfold"
            [ npc "Fitch" (Some "bandit") Indifferent []
              item "Fitch's Purse" ItemCategory.Treasure (Some 6) "fitch" ]
            [ levelled 900
              hurt "fitch" 8
              fun _ ->
                  [ ItemTransferred(ItemId "scimitar", HeldBy(who "greta"))
                    ItemDestroyed(ItemId "light-crossbow", "broken in the fight") ]
              hurt "greta" 10
              left "greta" "second-wind" 0
              left "dunstan" "spell-slots-1" 1
              left "dunstan" "spell-slots-2" 0
              at (20 * 60) ]
    | "crypt" ->
        scene
            [ greta; dunstan ]
            "The Salt Crypt"
            [ npc "Skeleton" (Some "skeleton") Hostile []
              npc "Zombie" (Some "zombie") Hostile []
              placeAt "here" "The Chapel Above" "A bare whitewashed chapel." "up the steps" "down the steps" ]
            [ levelled 900; hurt "greta" 12; fighting [ "skeleton", Close; "zombie", Near ] ]
    | "crypt-holding" ->
        scene
            [ greta; dunstan ]
            "The Salt Crypt"
            [ npc "Zombie" (Some "zombie") Hostile [] ]
            [ levelled 900
              left "dunstan" "spell-slots-1" 3
              fun _ ->
                  [ ConcentrationStarted(
                        who "dunstan",
                        { Spell = "bless"
                          Until = None
                          EndsAfterRound = Some 10
                          Holds = [] }
                    ) ]
              fighting [ "zombie", Close ] ]
    | "ridge" ->
        scene
            [ kesta; quill ]
            "The Beacon Ridge"
            [ bandit "Corley"; bandit "Dace"; npc "Captain Strake" (Some "bandit-captain") Hostile [] ]
            [ levelled 6500; fighting [ "corley", Close; "dace", Near; "captain-strake", Near ] ]
    | "tavern" ->
        scene
            [ tansy; quill ]
            "The Eel Pot"
            [ npc "Wenna" (Some "commoner") Friendly []
              npc "Rafe" (Some "commoner") Indifferent [ "Marked Cards" ]
              item "Rafe's Winnings" ItemCategory.Treasure (Some 18) "rafe"
              npc "Drover Hale" (Some "commoner") Friendly [ "Walking Stick" ] ]
            [ levelled 900; purses [ "tansy", 14; "quill", 11 ]; at (18 * 60) ]
    | "reward" ->
        scene
            [ briar; oswin ]
            "The Tithe Barn"
            [ npc "Warden Ilka" (Some "commoner") Friendly []
              item "Warden's Purse" ItemCategory.Treasure (Some 40) "warden-ilka"
              item "Seed Corn" ItemCategory.Gear None "briar"
              StartQuest("The Stolen Seed Corn", "Bring the village's stolen seed corn back to Warden Ilka")
              PromiseReward(who "warden-ilka", 40, None, "bringing the stolen seed corn back") ]
            [ levelled 250 ]
    | "unfinished" ->
        scene
            [ kesta; morrow ]
            "Petra's Garden"
            [ npc "Dame Petra" (Some "noble") Friendly []
              item "Petra's Purse" ItemCategory.Treasure (Some 60) "dame-petra"
              StartQuest("The Missing Nephew", "Find Dame Petra's nephew Lorens and bring him home to her")
              PromiseReward(who "dame-petra", 60, None, "bringing her nephew Lorens home") ]
            []
    | "toll-ask" ->
        scene
            [ kesta; morrow ]
            bridge
            [ bandit "Sable"
              bandit "Moss"
              bandit "Tarn"
              placeAt
                  "here"
                  "The Near Bank"
                  "A muddy bank where the road comes down to the bridge."
                  "back down the road"
                  "up to the bridge" ]
            [ purses [ "kesta", 9; "morrow", 14 ]
              fighting [ "sable", Close; "moss", Near; "tarn", Near ]
              fun _ ->
                  [ for name in [ "sable"; "moss"; "tarn" ] -> FoeAimed(who name, FoeAim.Rob) ]
                  @ [ RansomAsked(who "sable", 12) ] ]
    | "toll-before" ->
        scene [ kesta; morrow ] bridge [ bandit "Sable"; bandit "Moss" ] [ purses [ "kesta", 9; "morrow", 14 ] ]
    | "ford-down" ->
        scene
            [ briar; oswin ]
            "The Stony Ford"
            [ npc "Wolf" (Some "wolf") Hostile []; item "Potion of Healing" ItemCategory.Gear None "oswin" ]
            [ hurt "wolf" 100; downed "oswin"; hurt "briar" 4; left "briar" "spell-slots-1" 1 ]
    | "armoury" ->
        scene
            [ greta; dunstan ]
            "Wilmot's Armoury"
            [ npc "Wilmot" (Some "commoner") Friendly []
              item "Garnet" ItemCategory.Treasure (Some 25) "dunstan" ]
            [ levelled 900
              purses [ "greta", 48; "dunstan", 22 ]
              hurt "greta" 8
              shop
                  "wilmot"
                  [ "longsword", 1
                    "shield", 1
                    "chain mail", 1
                    "handaxe", 3
                    "rope", 2
                    "torch", 2
                    "holy water", 1 ]
                  120 ]
    | "waymark" ->
        scene
            [ kesta; morrow ]
            "The Waymark"
            [ placeAt
                  "here"
                  "Nettlecombe"
                  "A village of low stone houses in a green hollow."
                  "down the lane"
                  "up the lane"
              placeAt
                  "here"
                  "Saltern"
                  "A salt town on the flat shore."
                  "along the coast road"
                  "back along the coast road" ]
            [ measured "the-waymark" "nettlecombe" 2; measured "the-waymark" "saltern" 9 ]
    | "wreck-camp" ->
        scene
            [ tansy; quill ]
            "The Wreckers' Camp"
            [ npc "Smuggler Jack" (Some "bandit") Hostile [ "Brass Key" ]
              item "Jack's Purse" ItemCategory.Treasure (Some 22) "smuggler-jack"
              item "Sea Chest" ItemCategory.Gear None "here"
              SetTag(Item(ItemId "sea-chest"), "locked")
              item "Silver Cup" ItemCategory.Treasure (Some 30) "sea-chest"
              item "Sealed Letter" ItemCategory.Gear None "sea-chest"
              item "Oilskin Cloak" ItemCategory.Gear None "here" ]
            [ levelled 900; hurt "smuggler-jack" 100 ]
    | "morning-after" ->
        scene
            [ briar; oswin ]
            "The Hazel Copse"
            []
            [ at (30 * 60)
              fun _ -> [ LongRestEnded(GameTime(30 * 60)) ]
              at (32 * 60)
              hurt "oswin" 4
              left "briar" "spell-slots-1" 0 ]
    | _ -> None

/// The heroes of a fight kept on guard in the round before, so whoever gets no order does so again.
let private afterRound (fixture: Fixture) =
    let world = Evolve.ofPages [ fixture.Page ]

    if world.Combat.IsNone then
        fixture
    else
        { fixture with
            Page =
                { fixture.Page with
                    Actions =
                        world.Party
                        |> List.map (fun id ->
                            { Actor = id
                              Intent = $"{world.Characters[id].Name} keeps on guard"
                              Kind = Dodge "keeps on guard" })
                    Round = Some 1
                    Defaulted = Some [] } }

let private kept = System.Collections.Concurrent.ConcurrentDictionary<string, Fixture>()

/// The scene, here or in `MechanicsScenes`.
let scene (name: string) : Fixture =
    kept.GetOrAdd(
        name,
        (fun name -> make name |> Option.map afterRound |> Option.defaultWith (fun () -> MechanicsScenes.scene name))
    )
