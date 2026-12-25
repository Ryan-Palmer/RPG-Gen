/// Regions of our own (#514): land enough for one act, with a part below. No name is a proper one.
module RPGGen.Core.Tables.Regions

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let private place name map land safe hub part trades see ask : RegionPlace =
    { Name = name
      Map = map
      Land = land
      Safe = safe
      Hub = hub
      Part = part
      Trades = trades
      See = see
      Ask = ask }

let regions: RegionRow list =
    [ { Id = "salt-town-over-the-workings"
        Name = "salt town"
        World = None
        Land =
          "A white flat plain of dried ponds round one crowded town, which has dug salt from under its own streets for so long that the houses lean."
        Tone = "Stubborn and neighbourly. People joke about the leaning, and measure it every week."
        Settings = [ Setting.City; Setting.Under ]
        Needs = []
        Places =
          [ place
                "plumb line square"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "surveyor"; "tea seller"; "bill poster" ]
                "A weight on a long wire hangs from the town hall roof, over a brass ring in the paving that it no longer meets."
                "The surveyor chalks where the weight points each week, and somebody has been moving the chalk back."
            place
                "propped street"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "carpenter"; "landlord"; "laundress" ]
                "Beams run across the street from house to house at the height of the bedrooms, and washing hangs from all of them."
                "Both sides pay for the beams, and the west side has worked out that only the east side is falling."
            place
                "brine baths"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "bath keeper"; "back rubber"; "towel folder" ]
                "Judges, carters and diggers float in the same hot pool with their hats on, because the steam drips."
                "The hottest pool has gone cold since the lower pumps were moved, and the bath keeper wants to know who moved them."
            place
                "salt exchange"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "weigher"; "carter"; "clerk" ]
                "Blocks of salt stand on the counters with the buyers' tongue marks in them."
                "One seller's blocks are pink and very good, and no pink salt has ever been found in the workings on the plan."
            place
                "drying ponds"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "raker"; "donkey driver" ]
                "Rakers in wooden shoes walk the ponds in a line, and leave them combed like a head of hair."
                "The end pond has sunk by a hand's depth and drains by itself, and the rakers draw lots for who must work it."
            place
                "grazing marsh"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "goose herd"; "reed cutter" ]
                "Salt has killed the hedges here, and the fences are made of doors from the houses that fell."
                "The goose herd hears hammering under the marsh, a mile beyond where the workings are meant to end."
            place
                "wheel shaft"
                PlaceKind.Under
                Terrain.Open
                true
                true
                Part.Below
                [ "winchman"; "lamp seller"; "digger" ]
                "A blind horse walks a wheel at the head of the shaft and stops by itself when the basket is up."
                "The winchman has counted one more person up than down on three days of the last ten."
            place
                "salt chapel"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "sexton"; "carver" ]
                "The diggers have carved the pews, the lamps and the whole choir out of the wall, with the faces of real people."
                "A new face was carved in the back row this year, and nobody will say whose it is."
            place
                "old galleries"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "propman" ]
                "Pillars of salt as thick as cottages hold up the roof, and each has the date and the name of the one who left it."
                "Six pillars have been shaved thin, neatly and from the back, and salt that good fetches double."
            place
                "brine lake"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "boatman" ]
                "The lake is so salt that a dropped lantern floats on it and goes on burning."
                "Boats tied up on the near shore are found on the far one, with dry oars and bread crumbs in them." ]
        Ways =
          [ { Text = "The salt road, a raised bank across the plain, with a toll house at the far end."
              To = None }
            { Text = "The old brine pipe, wide enough to crawl along, which comes out in the hills."
              To = None }
            { Text = "The carts of the exchange, which sell their empty seats to anybody going the same way."
              To = None } ]
        Dangers =
          [ { Text = "The roof of the old galleries, wherever a pillar has been shaved."
              Foe = None
              Level = 1 }
            { Text = "Salt thieves who work at night with muffled picks, and cannot let anybody tell."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "White crabs as big as handcarts round the brine lake, drawn to any light."
              Foe = Some "giant-crab"
              Level = 1 } ] } ]
