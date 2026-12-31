/// What people have at hand to strike with (#442, docs/design/own-things.md): by their work, and the things that serve when
/// somebody carries one or is seen with one. Read by `Arms`. A thing here is named, no more: its owner strikes with the
/// commoner's numbers.
module RPGGen.Core.Tables.WorkThings

/// The words for a kind of work, each a whole word with or without an s (or a regex fragment), and its thing.
type WorkThing = { Work: string list; Thing: string }

let workThings: WorkThing list =
    [ { Work =
          [ "gondolier"
            "boatm[ae]n"
            "ferrym[ae]n"
            "ferrywom[ae]n"
            "ferry keeper"
            "rower"
            "oarsm[ae]n"
            "bargem[ae]n"
            "bargee"
            "river pilot" ]
        Thing = "Oar" }
      { Work =
          [ "fisherm[ae]n"
            "fisherwom[ae]n"
            "fisherfolk"
            "fisher"
            "angler"
            "eel catcher"
            "lock keeper"
            "harbou?r ?master" ]
        Thing = "Boat Hook" }
      { Work = [ "smuggler"; "sailor"; "seam[ae]n"; "deckhand"; "bosun"; "pirate"; "skipper"; "whaler" ]
        Thing = "Belaying Pin" }
      { Work =
          [ "dockworker"
            "dockhand"
            "docker"
            "stevedore"
            "porter"
            "labou?rer"
            "salvager"
            "wrecker"
            "warehousem[ae]n" ]
        Thing = "Crowbar" }
      { Work =
          [ "thug"
            "enforcer"
            "thief"
            "thieves"
            "pickpocket"
            "burglar"
            "cutthroat"
            "ruffian"
            "debt[- ]collector"
            "bandit"
            "brigand"
            "robber"
            "bruiser"
            "bouncer"
            "gangster"
            "outlaw"
            "footpad"
            "mugger"
            "kidnapper"
            "poacher"
            "henchm[ae]n"
            "loan shark" ]
        Thing = "Cosh" }
      { Work = [ "scavenger"; "beachcomber"; "rag[- ]?picker" ]
        Thing = "Plank" }
      { Work = [ "baker"; "pastry cook"; "confectioner"; "pie[- ]seller" ]
        Thing = "Rolling Pin" }
      { Work = [ "cook"; "scullion"; "kitchen ?maid"; "kitchen hand"; "chef" ]
        Thing = "Frying Pan" }
      { Work =
          [ "innkeeper"
            "barkeep"
            "barkeeper"
            "bartender"
            "barmaid"
            "landlord"
            "landlady"
            "publican"
            "tavern[- ]?keeper"
            "brewer"
            "vintner"
            "cooper"
            "distiller" ]
        Thing = "Bung Mallet" }
      { Work =
          [ "carpenter"
            "joiner"
            "mason"
            "stonemason"
            "stonecutter"
            "sculptor"
            "shipwright"
            "wheelwright"
            "builder"
            "roofer"
            "fishmonger"
            "fishwi(fe|ves)"
            "butcher"
            "tanner"
            "bookbinder"
            "carver"
            "stagehand" ]
        Thing = "Mallet" }
      { Work =
          [ "smith"
            "blacksmith"
            "farrier"
            "tinker"
            "cobbler"
            "shoemaker"
            "armou?rer"
            "coppersmith"
            "silversmith"
            "goldsmith"
            "locksmith" ]
        Thing = "Hammer" }
      { Work = [ "mechanic"; "engineer"; "machinist"; "plumber" ]
        Thing = "Wrench" }
      { Work =
          [ "farmer"
            "farmhand"
            "farm hand"
            "peasant"
            "stable ?hand"
            "stable ?m[ae]n"
            "stable ?master"
            "groom"
            "ostler"
            "hayward" ]
        Thing = "Hay Fork" }
      { Work = [ "gardener"; "grave[- ]?digger"; "well[- ]?digger"; "ditcher"; "digger"; "peat[- ]cutter" ]
        Thing = "Spade" }
      { Work = [ "miller"; "stoker"; "furnace[- ]?m[ae]n"; "salt[- ]boiler" ]
        Thing = "Shovel" }
      { Work = [ "miner"; "prospector"; "quarrym[ae]n"; "coal hewer" ]
        Thing = "Pick Handle" }
      { Work = [ "woodcutter"; "wood[- ]?m[ae]n"; "lumberjack"; "logger"; "forester"; "charcoal[- ]burner" ]
        Thing = "Axe Handle" }
      { Work = [ "shepherd"; "shepherdess"; "goatherd"; "cowherd"; "swineherd"; "drover"; "herder"; "herdsm[ae]n" ]
        Thing = "Crook" }
      { Work =
          [ "hermit"
            "pilgrim"
            "elder"
            "beggar"
            "wanderer"
            "travell?er"
            "pedlar"
            "peddler"
            "guide"
            "hunter"
            "trapper"
            "forager" ]
        Thing = "Walking Stick" }
      { Work =
          [ "priest"
            "priestess"
            "acolyte"
            "monk"
            "nun"
            "abbot"
            "abbess"
            "sacristan"
            "sexton"
            "novice"
            "butler" ]
        Thing = "Candlestick" }
      { Work =
          [ "maid"
            "servant"
            "footm[ae]n"
            "housekeeper"
            "cleaner"
            "sweeper"
            "caretaker"
            "janitor"
            "shopkeeper"
            "grocer"
            "chandler" ]
        Thing = "Broom" }
      { Work =
          [ "clerk"
            "scribe"
            "librarian"
            "archivist"
            "bookkeeper"
            "accountant"
            "banker"
            "moneylender"
            "notary"
            "tax[- ]collector"
            "merchant"
            "trader"
            "auctioneer" ]
        Thing = "Heavy Ledger" }
      { Work = [ "herbalist"; "apothecar(y|ie)"; "alchemist" ]
        Thing = "Pestle" }
      { Work = [ "midwi(fe|ve)"; "nurse" ]
        Thing = "Warming Pan" }
      { Work = [ "watchm[ae]n"; "lamplighter"; "keeper"; "night guard" ]
        Thing = "Lantern Pole" }
      { Work = [ "carter"; "coachm[ae]n"; "wagoner"; "teamster"; "wagon driver"; "cart driver" ]
        Thing = "Wheel Spoke" }
      { Work = [ "washerwom[ae]n"; "laundress"; "launderer"; "laundry ?maid" ]
        Thing = "Washing Paddle" }
      { Work = [ "weaver"; "spinner" ]
        Thing = "Distaff" }
      { Work = [ "tailor"; "draper"; "seamstress"; "dressmaker" ]
        Thing = "Yardstick" }
      { Work = [ "chimney[- ]?sweep" ]
        Thing = "Sweep's Brush" } ]

/// Edged things that are no weapon with dice of their own: their blow cuts.
let edged = [ "knife"; "axe"; "hatchet"; "cleaver"; "scythe" ]

/// The rest: their blow is blunt.
let private blunt =
    [ "cudgel"
      "cosh"
      "boat hook"
      "belaying pin"
      "rolling pin"
      "crowbar"
      "gaff"
      "oar"
      "mallet"
      "hammer"
      "sledgehammer"
      "wrench"
      "pitchfork"
      "hay fork"
      "mattock"
      "pickaxe"
      "hoe"
      "rake"
      "spade"
      "shovel"
      "poker"
      "ladle"
      "frying pan"
      "warming pan"
      "candlestick"
      "pestle"
      "broom"
      "crook"
      "walking stick"
      "cane"
      "staff"
      "plank"
      "distaff"
      "yardstick" ]

/// Things that can strike a blow and are no weapon with dice of their own: found at the end of a carried thing's name ("Iron
/// Crowbar"), or anywhere in a look.
let strikers = edged @ blunt

/// Too common in a look to say that a weapon is there ("eyes that dart", an arm in a sling, a fishing net), or a name.
let notInLooks = set [ "Dart"; "Sling"; "Net"; "Pike"; "Lance"; "Whip" ]

/// The words for a kind of work, as above, and the skill that it teaches.
type WorkSkill = { Work: string list; Skill: string }

/// What somebody of this work is good at when they join the party (#582). The players read it on their sheet, so no work that somebody hides
/// (a spy, a smuggler, a forger) is here.
let workSkills: WorkSkill list =
    [ { Work =
          [ "reader"
            "inspector"
            "investigator"
            "surveyor"
            "appraiser"
            "bailiff"
            "engineer"
            "mechanic"
            "tinker" ]
        Skill = "Investigation" }
      { Work =
          [ "scholar"
            "scribe"
            "clerk"
            "librarian"
            "archivist"
            "historian"
            "teacher"
            "tutor"
            "chronicler"
            "map ?maker" ]
        Skill = "History" }
      { Work = [ "priest"; "priestess"; "monk"; "nun"; "acolyte"; "abbot"; "abbess"; "sexton"; "friar" ]
        Skill = "Religion" }
      { Work = [ "wizard"; "mage"; "alchemist"; "astrologer"; "enchanter" ]
        Skill = "Arcana" }
      { Work =
          [ "herbalist"
            "apothecar(?:y|ie)"
            "midwi(?:fe|ve)"
            "nurse"
            "healer"
            "physician"
            "surgeon"
            "doctor" ]
        Skill = "Medicine" }
      { Work = [ "hunter"; "trapper"; "tracker"; "scout"; "guide"; "ranger"; "forester"; "beachcomber"; "forager" ]
        Skill = "Survival" }
      { Work = [ "farmer"; "gardener"; "beekeeper"; "miller"; "peat[- ]cutter" ]
        Skill = "Nature" }
      { Work =
          [ "shepherd"
            "shepherdess"
            "goatherd"
            "cowherd"
            "swineherd"
            "drover"
            "herder"
            "groom"
            "stable ?(?:hand|boy|girl)"
            "carter"
            "coachm[ae]n"
            "wagoner"
            "teamster" ]
        Skill = "AnimalHandling" }
      { Work =
          [ "singer"
            "minstrel"
            "musician"
            "actor"
            "actress"
            "dancer"
            "fiddler"
            "piper"
            "storyteller"
            "juggler" ]
        Skill = "Performance" }
      { Work =
          [ "merchant"
            "trader"
            "pedlar"
            "peddler"
            "shop ?keeper"
            "inn ?keeper"
            "tavern ?keeper"
            "envoy"
            "messenger"
            "auctioneer" ]
        Skill = "Persuasion" }
      { Work = [ "locksmith"; "clock ?maker"; "watch ?maker"; "jeweller"; "tailor"; "seamstress"; "weaver" ]
        Skill = "SleightOfHand" }
      { Work = [ "watchm[ae]n"; "lookout"; "lamplighter"; "lighthouse keeper"; "sentry"; "sentinel"; "guard" ]
        Skill = "Perception" }
      { Work = [ "acrobat"; "tumbler"; "chimney[- ]?sweep"; "roofer"; "thatcher"; "steeplejack" ]
        Skill = "Acrobatics" }
      { Work =
          [ "sailor"
            "seam[ae]n"
            "deckhand"
            "bosun"
            "boatm[ae]n"
            "ferrym[ae]n"
            "ferrywom[ae]n"
            "fisherm[ae]n"
            "fisherwom[ae]n"
            "fisher"
            "rower"
            "docker"
            "porter"
            "labourer"
            "laborer"
            "miner"
            "mason"
            "carpenter"
            "ship ?wright"
            "black ?smith"
            "smith"
            "wood ?cutter"
            "lumberjack"
            "soldier" ]
        Skill = "Athletics" } ]

/// Work that is done armed: the armour and weapons of a class suit these people (#582).
let armedWork =
    [ "guard"
      "soldier"
      "knight"
      "squire"
      "warrior"
      "fighter"
      "mercenar(?:y|ie)"
      "sell ?sword"
      "swords(?:m[ae]n|wom[ae]n)"
      "veteran"
      "sergeant"
      "paladin"
      "ranger"
      "hunter"
      "archer"
      "gladiator"
      "bandit"
      "constable"
      "sentry"
      "sentinel"
      "pirate"
      "bodyguard"
      "watchm[ae]n" ]
