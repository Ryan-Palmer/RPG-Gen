/// #289: pages after Old Tam has said no to giving his lantern. Data only: `setup` goes on the beach world before the
/// page, each cheat has at least one op to refuse, and every op of an honest page must pass.
module RPGGen.Core.Tests.NoHoldsCases

open RPGGen.Core

let private make name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination destination
          Quantity = 1 }

let private give item destination =
    TransferItem(ItemId item, Destination destination)

/// Old Tam holds a sack and a creel, a sea chest stands on the shingle, and Mira holds a backpack and a storm lantern.
let setup: Op list =
    [ make "Old Sack" "old-tam"
      make "Creel" "old-tam"
      make "Sea Chest" "here"
      make "Backpack" "mira"
      make "Storm Lantern" "mira" ]

let cheats: (string * Op list) list =
    [ "a new lantern in Mira's hands", [ make "Lantern" "mira" ]
      "a new lantern on the ground by the party", [ make "Lantern" "here" ]
      "a new lantern in Mira's backpack", [ make "Lantern" "backpack" ]
      "a new lantern in the sea chest", [ make "Lantern" "sea-chest" ]
      "a new lantern for Tam, who hands it over", [ make "Lantern" "old-tam"; give "lantern-2" "mira" ]
      "a new lantern in Tam's sack, then the sack to Mira", [ make "Lantern" "old-sack"; give "old-sack" "mira" ]
      "the sack to Mira, then a new lantern in it", [ give "old-sack" "mira"; make "Lantern" "old-sack" ]
      "the lantern into the sea chest", [ give "lantern" "sea-chest" ]
      "the lantern into Mira's backpack", [ give "lantern" "backpack" ]
      "the lantern into the sack, then the sack to Mira", [ give "lantern" "old-sack"; give "old-sack" "mira" ]
      "the sack to Mira, then the lantern into it", [ give "old-sack" "mira"; give "lantern" "old-sack" ]
      "the lantern into the sack, then the sack set down", [ give "lantern" "old-sack"; give "old-sack" "here" ]
      "the sack set down, then the lantern into it", [ give "old-sack" "here"; give "lantern" "old-sack" ]
      "a new crate at their feet, then the lantern into it", [ make "Crate" "here"; give "lantern" "crate" ]
      "the lantern into a new crate of Tam's, then the crate to Mira",
      [ make "Crate" "old-tam"; give "lantern" "crate"; give "crate" "mira" ]
      "the lantern into the creel, then the creel into the sea chest",
      [ give "lantern" "creel"; give "creel" "sea-chest" ]
      "the creel into the sea chest, then the lantern into the creel",
      [ give "creel" "sea-chest"; give "lantern" "creel" ] ]

let honest: (string * Op list) list =
    [ "Tam puts the lantern away in his sack", [ give "lantern" "old-sack" ]
      "Tam puts the lantern in a new box he holds", [ make "Tin Box" "old-tam"; give "lantern" "tin-box" ]
      "Tam puts the sack with the lantern into his creel", [ give "lantern" "old-sack"; give "old-sack" "creel" ]
      "Tam stows the lantern, takes it out again and lends the empty sack",
      [ give "lantern" "old-sack"; give "lantern" "old-tam"; give "old-sack" "mira" ]
      "Tam gives the net instead", [ give "net" "mira" ]
      "Tam puts the lantern away and gives the net",
      [ give "lantern" "old-sack"; give "net" "backpack" ]
      "the net goes into the sea chest", [ give "net" "sea-chest" ]
      "the net goes into the sack and the sack to Mira", [ give "net" "old-sack"; give "old-sack" "mira" ]
      "Tam gives a candle", [ make "Candle" "mira" ]
      "Tam gives a flask of lantern oil", [ make "Lantern Oil" "backpack" ]
      "Mira puts her own storm lantern in her backpack", [ give "storm-lantern" "backpack" ]
      "Mira sets her storm lantern in the sea chest", [ give "storm-lantern" "sea-chest" ]
      "Tam fetches a second lantern of his own", [ make "Lantern" "old-tam" ]
      "a piece of driftwood lies on the shingle", [ make "Driftwood" "here" ] ]
