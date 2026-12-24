/// People's work (#364).
module RPGGen.Core.Tables.Trades

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let trades: Trade list =
    [ { Trade = "prison cook"
        Settings = [ Setting.City ] }
      { Trade = "night guard"; Settings = [] }
      { Trade = "hedge layer"
        Settings = [ Setting.Farm ] }
      { Trade = "drystone waller"
        Settings = [ Setting.Farm; Setting.Mountain ] }
      { Trade = "innkeeper"; Settings = [] }
      { Trade = "grave digger"
        Settings = [] }
      { Trade = "toy mender"; Settings = [] }
      { Trade = "brewer"; Settings = [] }
      { Trade = "signwriter"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "avalanche watcher"
        Settings = [ Setting.Mountain ] }
      { Trade = "night nurse"; Settings = [] }
      { Trade = "pedlar"; Settings = [] }
      { Trade = "pilgrim guide"
        Settings = [ Setting.Mountain; Setting.Wild; Setting.Coast ] }
      { Trade = "butcher"; Settings = [] }
      { Trade = "soldier"; Settings = [] }
      { Trade = "goose drover"
        Settings = [ Setting.Farm; Setting.Wild ] }
      { Trade = "pump mender"; Settings = [] }
      { Trade = "schoolteacher"
        Settings = [] }
      { Trade = "cooper"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm ] }
      { Trade = "barber"; Settings = [] }
      { Trade = "carter"; Settings = [] }
      { Trade = "ice cutter"
        Settings = [ Setting.Water; Setting.Mountain ] }
      { Trade = "ferry keeper"
        Settings = [ Setting.Coast; Setting.Water ] }
      { Trade = "cobbler"; Settings = [] }
      { Trade = "almshouse warden"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm ] }
      { Trade = "lock keeper"
        Settings = [ Setting.City; Setting.Water ] }
      { Trade = "launderer"; Settings = [] }
      { Trade = "oven builder"
        Settings = [] }
      { Trade = "glue boiler"
        Settings = [ Setting.City ] }
      { Trade = "messenger"; Settings = [] }
      { Trade = "well digger"; Settings = [] }
      { Trade = "tool sharpener"
        Settings = [] }
      { Trade = "weaver"
        Settings = [ Setting.City; Setting.Farm ] }
      { Trade = "farmer"
        Settings = [ Setting.Farm ] }
      { Trade = "priest"; Settings = [] }
      { Trade = "matchmaker"; Settings = [] }
      { Trade = "lamp oil seller"
        Settings = [] }
      { Trade = "hearth tax collector"
        Settings = [] }
      { Trade = "woodcutter"
        Settings = [ Setting.Mountain; Setting.Wild ] }
      { Trade = "slate splitter"
        Settings = [ Setting.Mountain; Setting.Under ] }
      { Trade = "river pilot"
        Settings = [ Setting.Water; Setting.Coast ] }
      { Trade = "instrument mender"
        Settings = [] }
      { Trade = "pigeon trainer"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm ] }
      { Trade = "miner"
        Settings = [ Setting.Mountain; Setting.Under ] }
      { Trade = "leech gatherer"
        Settings = [ Setting.Water; Setting.Wild ] }
      { Trade = "figurehead carver"
        Settings = [ Setting.Coast; Setting.City ] }
      { Trade = "pit pony keeper"
        Settings = [ Setting.Under; Setting.Mountain ] }
      { Trade = "mining claims clerk"
        Settings = [ Setting.Mountain; Setting.Under ] }
      { Trade = "alms collector"
        Settings = [] }
      { Trade = "rag buyer"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm ] }
      { Trade = "horse dentist"
        Settings = [ Setting.City; Setting.Farm ] }
      { Trade = "quarantine officer"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "mine pump minder"
        Settings = [ Setting.Under; Setting.Mountain ] }
      { Trade = "lime burner"
        Settings = [ Setting.Mountain; Setting.Coast; Setting.Wild ] }
      { Trade = "clock winder"
        Settings = [ Setting.City ] }
      { Trade = "boundary surveyor"
        Settings = [] }
      { Trade = "cook"; Settings = [] }
      { Trade = "rent collector"
        Settings = [] }
      { Trade = "harbour diver"
        Settings = [ Setting.Coast ] }
      { Trade = "smith"; Settings = [] }
      { Trade = "almanac seller"
        Settings = [] }
      { Trade = "court interpreter"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "ship breaker"
        Settings = [ Setting.Coast ] }
      { Trade = "tailor"; Settings = [] }
      { Trade = "headstone cutter"
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain ] }
      { Trade = "weights inspector"
        Settings = [] }
      { Trade = "corpse washer"
        Settings = [] }
      { Trade = "stage prompter"
        Settings = [ Setting.City ] }
      { Trade = "night soil carter"
        Settings = [ Setting.City; Setting.Farm ] }
      { Trade = "salvage auctioneer"
        Settings = [ Setting.Coast; Setting.City ] }
      { Trade = "barge horse driver"
        Settings = [ Setting.Water; Setting.City ] }
      { Trade = "bridge toll collector"
        Settings = [ Setting.Water; Setting.City ] }
      { Trade = "water carrier"
        Settings = [] }
      { Trade = "miller"
        Settings = [ Setting.City; Setting.Water; Setting.Farm ] }
      { Trade = "tidal sands guide"
        Settings = [ Setting.Coast ] }
      { Trade = "potter"; Settings = [] }
      { Trade = "letter writer"
        Settings = [] }
      { Trade = "charcoal burner"
        Settings = [ Setting.Wild ] }
      { Trade = "stonemason"; Settings = [] }
      { Trade = "fisher"
        Settings = [ Setting.Coast; Setting.Water ] }
      { Trade = "bell hanger"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm; Setting.Mountain ] }
      { Trade = "foundling nurse"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "shepherd"
        Settings = [ Setting.Farm; Setting.Mountain ] }
      { Trade = "hired mourner"
        Settings = [] }
      { Trade = "scribe"; Settings = [] }
      { Trade = "seaweed gatherer"
        Settings = [ Setting.Coast ] }
      { Trade = "reed cutter"
        Settings = [ Setting.Water ] }
      { Trade = "baker"; Settings = [] }
      { Trade = "midwife"; Settings = [] }
      { Trade = "carpenter"; Settings = [] }
      { Trade = "eel catcher"
        Settings = [ Setting.Water ] }
      { Trade = "shrine sweeper"
        Settings = [] }
      { Trade = "pawnshop clerk"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "healer"; Settings = [] }
      { Trade = "coroner's clerk"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "rope maker"
        Settings = [ Setting.City; Setting.Coast ] }
      { Trade = "scaffold builder"
        Settings = [] }
      { Trade = "hiring agent"
        Settings = [] }
      { Trade = "census taker"
        Settings = [] }
      { Trade = "salt boiler"
        Settings = [ Setting.Coast ] } ]
