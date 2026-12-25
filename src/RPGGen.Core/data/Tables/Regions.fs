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
        BelowShut = Some "The winchman lets nobody down without a lamp of their own and a friend to wait at the top."
        Ways =
          [ { Text = "The salt road, a raised bank across the plain, with a toll house at the far end."
              To = None
              Shut = None }
            { Text = "The old brine pipe, wide enough to crawl along, which comes out in the hills."
              To = None
              Shut = None }
            { Text = "The carts of the exchange, which sell their empty seats to anybody going the same way."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "The roof of the old galleries, wherever a pillar has been shaved."
              Foe = None
              Level = 1 }
            { Text = "Salt thieves who work at night with muffled picks, and cannot let anybody tell."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "White crabs as big as handcarts round the brine lake, drawn to any light."
              Foe = Some "giant-crab"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.FindOut ]
                Has = [ Nature.Dark; Nature.Dry; Nature.Crowds ]
                Never = [ Nature.Sea; Nature.Cold ]
                Troubles =
                  [ { Who = "the winchman"
                      Wants = "to learn who took {thing} up the shaft without paying the toll" }
                    { Who = "a family on the falling side"
                      Wants = "to keep {person} from telling the surveyor what is under their floor" }
                    { Who = "the salt thieves"
                      Wants = "to have {thing} out through the brine pipe before the pillars go" } ]
                Uses =
                  [ { Place = "plumb line square"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "brine baths"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "salt exchange"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "wheel shaft"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "salt chapel"
                      Does = [ PlaceUse.Shelters; PlaceUse.Hides ] }
                    { Place = "old galleries"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "brine lake"
                      Does = [ PlaceUse.Bars ] } ] } }

      { Id = "tide-farms-and-drowned-lane"
        Name = "tide farms"
        World = None
        Land =
          "Low green islands that are joined to the shore for half of each day, by lanes that the sea covers for the other half."
        Tone = "Unhurried and exact. Everybody lives by the tide table, and nobody is ever blamed for being late."
        Settings = [ Setting.Coast; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "causeway green"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "tide clerk"; "baker"; "cart hirer" ]
                "Every front door has a boat tied to one side of it and a cart parked on the other."
                "The tide clerk writes up the crossing hours, and two islands now keep different copies."
            place
                "oyster steps"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "oyster woman"; "knife grinder" ]
                "Stone steps go down into the sea and carry a price list on each one, cheaper as they get wetter."
                "The lowest steps were cut by somebody who sold there, when the sea was lower, and one family still pays rent on them."
            place
                "sheep island"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "shepherd" ]
                "The sheep here eat seaweed and stand in the surf up to their knees, all facing the same way."
                "The flock will not graze on the north end since spring, and the shepherd has fenced it to save face."
            place
                "lamp raft"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "lamp keeper"; "net mender" ]
                "A house on a raft carries the light that marks the lane, and it turns slowly on its chain all day."
                "The keeper is paid by three islands and gets three different orders about when to light it."
            place
                "tilted barn"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A barn leans out over the beach with its hay still in it, and half its floor has gone to the sea."
                "Somebody has nailed new planks from the barn floor to a hole in the bank."
            place
                "lane under the lane"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "cockle digger" ]
                "Below the wet lane runs an older one with walls and a roof of slabs, dry except for one long dip."
                "Carts used it when the sea stood lower, and there are fresh wheel marks in the silt."
            place
                "bell cellar"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "tide clerk's apprentice" ]
                "A cellar full of glass floats, hung on strings, shows how high the sea is in every bay."
                "One float moves against all the others, and it is the one for a bay that nobody can find on the chart."
            place
                "sunk chapel"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The old lane opens into a chapel with its door under the sand and its windows lit green by the sea."
                "The candle ends there are the kind that only the lamp raft buys." ]
        BelowShut = Some "The cockle digger will show the way in only when the tide is falling, and it has just turned."
        Ways =
          [ { Text = "The covered lane to the shore, open for two spells of every day."
              To = None
              Shut = Some "The sea lies over the lane from post to post." }
            { Text = "The oyster boats, which go along the coast to any town with money."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Quick water in the gullies, for anybody who trusts the wrong table."
              Foe = None
              Level = 1 }
            { Text = "Wreckers who shift the marker posts and sell what drives into the soft sand."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Crabs as big as dogs in the long dip of the old lane."
              Foe = Some "giant-crab"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetOut; AimKind.FindOut; AimKind.GetThing ]
                Has = [ Nature.Sea; Nature.Empty ]
                Never = [ Nature.Heights; Nature.Dry; Nature.Crowds ]
                Troubles =
                  [ { Who = "the tide clerk"
                      Wants = "to learn who gave {person} the hour of a tide that is in no book" }
                    { Who = "the shepherd of the north end"
                      Wants = "to have {thing} dug out before the flock will graze there again" }
                    { Who = "the wreckers"
                      Wants = "to sell {thing} to the first oyster boat that asks no questions" } ]
                Uses =
                  [ { Place = "causeway green"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "oyster steps"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "sheep island"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "lamp raft"
                      Does = [ PlaceUse.Shows; PlaceUse.Shelters ] }
                    { Place = "tilted barn"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "lane under the lane"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "bell cellar"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "sunk chapel"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "ladder-town-in-the-quarry"
        Name = "ladder town"
        World = None
        Land =
          "A town on the ledges of a deep marble quarry, with ladders for streets, and with the oldest houses highest and the richest lowest."
        Tone =
          "Loud, fit and proud of it. People shout across the pit rather than climb, so everybody knows everything."
        Settings = [ Setting.Mountain; Setting.Under ]
        Needs = []
        Places =
          [ place
                "rim market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "crane keeper"; "cheese seller"; "porter" ]
                "Goods for the town are sold at the edge from carts, and lowered to the buyer in a basket."
                "One basket goes down full each evening to a ledge where no house is let."
            place
                "middle ledge"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "innkeeper"; "ladder maker"; "barber" ]
                "Forty ladders end on this ledge, each painted in the colours of the family that must mend it."
                "One family has painted its ladder white and will not say why it no longer mends it."
            place
                "cutting face"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "stonecutter"; "wedge boy" ]
                "Cutters hang on ropes and drum on the marble with their knuckles before they choose where to split it."
                "A stretch of the face sounds hollow, and the foreman has marked it as spoiled stone."
            place
                "statue yard"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "carver"; "polisher" ]
                "Cracked and unpaid statues stand in rows with washing lines between them."
                "A dozen of them were ordered by the same buyer, who paid each time and never sent a cart."
            place
                "dust terraces"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "bean grower" ]
                "Beans and pumpkins grow on heaps of white dust, on ledges that nobody owned until they bore fruit."
                "Two families have each planted the same ledge, in alternate rows, and will not speak of it."
            place
                "flooded floor"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                [ "raft man" ]
                "The bottom of the pit is a milk white lake with the tops of old cranes standing out of it."
                "The water rose in one night in the grandmothers' time, and has begun to fall by a finger each week."
            place
                "quarry kings' stair"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A stair wide enough for a cart winds down inside the rock, and its walls are polished to the height of a shoulder."
                "The stair is on no plan, though the foreman's office has a key with its name on the tag."
            place
                "marble vault"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "A hall has been cut out in the shape of a town square, with house fronts that have no houses behind them."
                "One of the false doors has a worn step." ]
        BelowShut = Some "The way in is under the lake, and the water has not yet fallen low enough."
        Ways =
          [ { Text = "The stone road down to the river, rutted by sledges as heavy as barns."
              To = None
              Shut = None }
            { Text = "The cable, a chain of hanging buckets that crosses the next two valleys."
              To = None
              Shut = Some "The buckets hang still, and the crew are playing cards under them." } ]
        Dangers =
          [ { Text = "Falling stone on the ledges, which gives one crack as a warning."
              Foe = None
              Level = 1 }
            { Text = "Toll takers who cut the ladders of those who do not pay."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Pale lizards the size of ponies in the wet dark of the stair."
              Foe = Some "crocodile"
              Level = 3 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.FindOut; AimKind.StopThing ]
                Has = [ Nature.Heights; Nature.Dark; Nature.FreshWater; Nature.Crowds ]
                Never = [ Nature.Sea; Nature.Heat ]
                Troubles =
                  [ { Who = "the family of the white ladder"
                      Wants = "to have {person} home before the neighbours count the beds" }
                    { Who = "the foreman"
                      Wants = "to keep {thing} off the plans until he knows what it is worth" }
                    { Who = "the toll takers"
                      Wants = "to be paid for every rung that {person} climbs" } ]
                Uses =
                  [ { Place = "rim market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "middle ledge"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "cutting face"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "statue yard"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "dust terraces"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "flooded floor"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "quarry kings' stair"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "marble vault"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "dyers-canals"
        Name = "dyers' city"
        World = None
        Land =
          "A flat city where every canal runs in another colour, according to the guild upstream, and all of them meet brown at the sea gates."
        Tone = "Vain, sharp and generous. A stranger's coat is judged first, and then its owner is asked to supper."
        Settings = [ Setting.City; Setting.Water ]
        Needs = []
        Places =
          [ place
                "seven colour basin"
                PlaceKind.Water
                Terrain.Open
                true
                true
                Part.Here
                [ "bargeman"; "colour seller"; "pie seller" ]
                "Seven canals meet in one round basin, and the colours turn round each other before they mix."
                "An eighth colour has begun to come through, and every guild says that it belongs to another."
            place
                "drying lofts"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "cloth hanger"; "tailor" ]
                "Lengths of cloth as long as streets hang from tall frames on the roofs, and slap in the wind."
                "Somebody signals from roof to roof by the order in which the cloths are hung."
            place
                "house of samples"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "archivist"; "buyer"; "clerk" ]
                "A tall building keeps one thread of every colour ever made, pinned to cards by date."
                "A card has been turned to the wall, for a red that the city agreed to forget."
            place
                "stained poorhouse"
                PlaceKind.Building
                Terrain.Open
                false
                false
                Part.Here
                [ "porter"; "old dyer" ]
                "The old dyers live here, with hands of the colours they worked in, and sit at meals by shade."
                "The blue table is shrinking faster than the others."
            place
                "sluice alley"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "sluice keeper"; "rat catcher" ]
                "A crooked lane runs over the sluices, and one must step across moving water at each door."
                "One sluice opens at night without its keeper, and she would like to know who has a second key."
            place
                "barge graveyard"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "scrap dealer" ]
                "Old barges lie three deep in a dead canal, and a whole street of people lives in the top layer."
                "The bottom layer has been emptied from below."
            place
                "colour cellars"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "vat stirrer"; "foreman" ]
                "Vats as big as rooms stand in long cellars, with a plank path between them and a rope to hold."
                "The foreman locks one cellar from outside when the vat in it is stirred."
            place
                "under canal"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A covered canal carries off the worst of the water, under streets that have been told it was filled in."
                "A clean boat lies at its landing, with a cushion for a passenger." ]
        BelowShut =
          Some
              "The grating over the under canal is held by three locks, for three guilds that are not on speaking terms."
        Ways =
          [ { Text = "The sea gates and the ships beyond them, which pay by the colour of their sails."
              To = None
              Shut = None }
            { Text = "The towpath inland past the madder fields."
              To = None
              Shut = None }
            { Text = "The night barge, which carries cloth and does not write down its passengers."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Guild men who search strangers for stolen recipes."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Rats in the under canal, dyed and very large."
              Foe = Some "giant-rat"
              Level = 1 }
            { Text = "Bad air over the vats, which makes people cheerful first."
              Foe = None
              Level = 2 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.StopThing; AimKind.WinOver ]
                Has = [ Nature.FreshWater; Nature.Crowds; Nature.Dark ]
                Never = [ Nature.Cold; Nature.Heights; Nature.Empty ]
                Troubles =
                  [ { Who = "the sluice keeper"
                      Wants = "to catch {person} with the second key in the lock" }
                    { Who = "the guild of red"
                      Wants = "to have {thing} dyed over before the old card is turned round" }
                    { Who = "the blue table of the poorhouse"
                      Wants = "to have {person} tell the guild what is in the vats" } ]
                Uses =
                  [ { Place = "seven colour basin"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "drying lofts"
                      Does = [ PlaceUse.Shows; PlaceUse.Betrays ] }
                    { Place = "house of samples"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "stained poorhouse"
                      Does = [ PlaceUse.Betrays; PlaceUse.Shelters ] }
                    { Place = "sluice alley"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "barge graveyard"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "colour cellars"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "under canal"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] } ] } }
      { Id = "snow-tunnel-pass"
        Name = "winter pass"
        World = None
        Land =
          "A high pass with five stone inns along it, joined by tunnels that are dug through the snow each autumn and sold as streets until spring."
        Tone = "Close, warm and full of cards and stories. People who are snowed in together learn to be polite."
        Settings = [ Setting.Mountain ]
        Needs = []
        Places =
          [ place
                "first inn"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "innkeeper"; "mule driver"; "guide" ]
                "The inn's front door is on the roof, and guests come down by a slide with a carpet on it."
                "The innkeeper sends a hot brick down the tunnel to somebody every night, and it comes back with a note."
            place
                "snow street"
                PlaceKind.Road
                Terrain.Open
                true
                false
                Part.Here
                [ "soup seller"; "snow cutter"; "fiddler" ]
                "Lanterns stand in niches in blue walls, and somebody has cut benches, shop fronts and a rude portrait."
                "A side street has been dug by nobody who will own to it, and it has a very good door."
            place
                "goat hall"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "goat keeper"; "cheese maker" ]
                "Three hundred goats spend the winter in one long hall, and people pay a coin to sit there and get warm."
                "The goats crowd at one end of the hall, and the keeper has stopped trying to move them."
            place
                "broken third inn"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The middle inn of the five has lost its roof to a snow slide, and the beds upstairs are made with snow."
                "The other four inns paid for its repair, and it is the same as it was."
            place
                "saddle cairn"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A heap of stones stands on the top of the pass, one from everybody who crossed for the first time."
                "Someone has taken stones from the bottom, neatly, and built a wall out of sight behind it."
            place
                "ice pillar field"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "ice cutter" ]
                "The wind has worn the ice into pillars taller than a house, and it is easy to walk in circles."
                "The ice cutter ties threads between the pillars, and finds them moved."
            place
                "under the glacier tongue"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "ice cutter's son" ]
                "A river has left a blue tunnel beneath the ice, with a floor of round stones and a noise of water."
                "A mule harness has melted out of the wall, of a kind that was made last year."
            place
                "warm cave"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "Steam keeps one cave free of ice, and moss as thick as a bed grows round a pool."
                "There are eleven stools round the pool, and only four of the inns admit to knowing the place." ]
        BelowShut = Some "A plug of old ice fills the tunnel mouth, and it creaks when the sun is on it."
        Ways =
          [ { Text = "The road down the sunny side, through vineyards by the third day."
              To = None
              Shut = None }
            { Text = "The road down the dark side to the mining towns."
              To = None
              Shut = Some "A slide has filled the cutting with snow and broken trees." } ]
        Dangers =
          [ { Text = "A slide, for anybody who shouts or fires the beacon in soft weather."
              Foe = None
              Level = 2 }
            { Text = "Wolves that have learned where the tunnels are thin."
              Foe = Some "wolf"
              Level = 1 }
            { Text = "Guides who take people half way and then talk about the price."
              Foe = Some "bandit"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetOut; AimKind.FindSomebody; AimKind.WinOver ]
                Has = [ Nature.Cold; Nature.Heights; Nature.Empty ]
                Never = [ Nature.Heat; Nature.Sea; Nature.Dry ]
                Troubles =
                  [ { Who = "the first inn's keeper"
                      Wants = "to have {person} stay until the thaw, and be talked round" }
                    { Who = "the guides"
                      Wants = "to be paid twice for taking {person} over the top" }
                    { Who = "the keeper of the goats"
                      Wants = "to know why {thing} makes the whole herd stand at one end" } ]
                Uses =
                  [ { Place = "first inn"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shelters ] }
                    { Place = "snow street"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "goat hall"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "broken third inn"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "saddle cairn"
                      Does = [ PlaceUse.Shows; PlaceUse.Bars ] }
                    { Place = "ice pillar field"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "under the glacier tongue"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "warm cave"
                      Does = [ PlaceUse.Shelters; PlaceUse.Hides ] } ] } }
      { Id = "cider-valley-cellars"
        Name = "cider valley"
        World = None
        Land =
          "A round valley of old orchards, where every farm has a cellar three times as large as its house and the cellars have been dug until they met."
        Tone = "Merry and litigious. Everybody is related, and most of them are in court."
        Settings = [ Setting.Farm ]
        Needs = []
        Places =
          [ place
                "pressing yard"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "cooper"; "apple buyer"; "constable" ]
                "One great press serves the valley, and the queue for it is where news is made."
                "The press gave a bad barrel from good apples, and the last six in the queue are looking at each other."
            place
                "court under the tree"
                PlaceKind.Open
                Terrain.Open
                true
                true
                Part.Here
                [ "judge"; "letter writer"; "bun seller" ]
                "The court sits on benches round one huge apple tree, and stops when apples fall on the clerk."
                "The judge has put off the same case for nine years, and both sides bring her cider."
            place
                "bee wall"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "beekeeper"; "candle maker" ]
                "A south wall a mile long has a hive in every hollow, each painted with its own small scene."
                "The bees of forty hives have moved into one, and it has been getting heavier."
            place
                "hill of failed grafts"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "tree grafter" ]
                "Trees that bear three kinds of fruit at once stand here, planted by people who wanted a fourth."
                "One tree bears an apple that sells for a silver coin, and the grafter cannot make another."
            place
                "empty farm"
                PlaceKind.Ruin
                Terrain.Open
                false
                false
                Part.Here
                []
                "The house has been stripped to the walls, but somebody still prunes the trees and stacks the wood."
                "Two cousins both say that it is not theirs, which is new."
            place
                "winter pens"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "pig keeper" ]
                "Pigs are kept on windfalls in the steep end of the valley, and are often drunk by evening."
                "A boar has made itself lord of the upper pens and wears somebody's belt."
            place
                "long cellar"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "cellar master"; "bottle washer" ]
                "Barrels line a tunnel as far as a lamp will show, with family names chalked over family names."
                "The cellar master has found her own mark on a barrel older than she is."
            place
                "joined cellars"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Doors, ladders and holes knocked in walls link sixty cellars, and some have become better furnished than the houses."
                "Somebody walks through at night and leaves every door politely shut."
            place
                "well room"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The deepest cellar opens on the side of a well, with a rope that comes from nobody's yard."
                "Full baskets go down the rope, and come up with the plates washed." ]
        BelowShut =
          Some
              "The door between the two families' cellars is bricked up from both sides, by two masons who did not speak."
        Ways =
          [ { Text = "The apple road, busy with carts in autumn and with bailiffs at other times."
              To = None
              Shut = None }
            { Text = "The stream path up to the hill farms."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Cousins with cudgels, who mistake strangers for hired witnesses."
              Foe = Some "commoner"
              Level = 1 }
            { Text = "The boar of the upper pens and its followers."
              Foe = None
              Level = 1 }
            { Text = "People who keep something in the cellars that is not cider."
              Foe = Some "bandit"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.WinOver; AimKind.FindOut; AimKind.GetThing ]
                Has = [ Nature.Dark ]
                Never = [ Nature.Sea; Nature.Cold; Nature.Heat; Nature.Empty ]
                Troubles =
                  [ { Who = "the judge"
                      Wants = "to have {person} keep away until the case has slept for one more year" }
                    { Who = "the cellar master"
                      Wants = "to know how {thing} came to stand behind a barrel with her own mark" }
                    { Who = "two cousins"
                      Wants = "to be rid of {thing} without either of them having owned it" } ]
                Uses =
                  [ { Place = "pressing yard"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "court under the tree"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "bee wall"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "hill of failed grafts"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "empty farm"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "winter pens"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "long cellar"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "joined cellars"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "well room"
                      Does = [ PlaceUse.Guards; PlaceUse.Shelters ] } ] } }
      { Id = "stilt-villages-of-the-fen"
        Name = "peat fen"
        World = None
        Land =
          "A wide brown fen where villages stand on stilts, paths are bundles of sticks, and old things come up out of the peat as good as new."
        Tone = "Slow, dry and observant. People say little, and it is usually the thing one needed to hear."
        Settings = [ Setting.Water; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "stilt green"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "eel smoker"; "boat builder"; "midwife" ]
                "The village green is a raft with real grass on it, and two goats who are moved round to keep it level."
                "A new family has built on the edge, and the whole village leans that way now."
            place
                "peat cuttings"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "peat cutter" ]
                "Black walls drop to black water, and bricks of peat stand in little towers to dry."
                "The cutters found a cart in the peat with butter in it, and have eaten half of the butter."
            place
                "finders' house"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "finds keeper"; "copyist" ]
                "Everything the peat gives back is hung here on pegs, with a label that says who may claim it."
                "Someone has claimed a boot, very politely, and wants to know where the other one lay."
            place
                "stick road"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "road mender" ]
                "The road is a mat of bound sticks that dips under each step and rises again behind."
                "The mender says that something heavier than a cart has used it, going one way."
            place
                "heron island"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "herb gatherer" ]
                "Herons nest in every tree, and the ground below them is white and full of fish bones."
                "The herb gatherer goes there with an empty basket and comes home with her hair cut."
            place
                "sinking tower"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "Only the top two floors of a tower stand out of the fen, and the door in use was once a window."
                "A lamp burns on the lowest dry floor, which is a floor lower than last year."
            place
                "tower's lower floors"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Six floors of the tower lie beneath the peat, sealed so well that the rooms are dry and the bread is only stale."
                "The pump that keeps it dry is oiled, and it squeaks when nobody turns it."
            place
                "eel tunnels"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "eel catcher" ]
                "The eels have a road of their own under the peat, and in dry years a person can use it bent double."
                "An eel catcher followed it to a door with a knocker."
            place
                "old road below"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "Three yards down lies an older stick road, with its bundles still green where they are cut."
                "It runs straight to a place that the new road goes a long way round." ]
        BelowShut = Some "Black water stands in the stairwell, and the pump handle has been taken away."
        Ways =
          [ { Text = "Flat boats along the main cut, two days to firm land and a market."
              To = None
              Shut = None }
            { Text = "The stick road, for those with light feet and nothing on wheels."
              To = None
              Shut = Some "A gap of open water has swallowed forty bundles of the road." } ]
        Dangers =
          [ { Text = "Soft ground with a skin of grass, green and very even."
              Foe = None
              Level = 1 }
            { Text = "Fen robbers on skates or stilts, according to the season."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Something long in the eel tunnels that has eaten well."
              Foe = Some "giant-octopus"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.FindSomebody; AimKind.FindOut ]
                Has = [ Nature.FreshWater; Nature.Dark; Nature.Empty ]
                Never = [ Nature.Heat; Nature.Heights; Nature.Dry ]
                Troubles =
                  [ { Who = "the keeper of the pegs"
                      Wants = "to know who has a right to {thing}, which the peat gave back twice" }
                    { Who = "the mender of the stick road"
                      Wants = "to stop {person} from taking a cart out there again" }
                    { Who = "the herb gatherer"
                      Wants = "to keep {person} hidden among the herons until the fever is gone" } ]
                Uses =
                  [ { Place = "stilt green"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "peat cuttings"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "finders' house"
                      Does = [ PlaceUse.Shows; PlaceUse.Gathers ] }
                    { Place = "stick road"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "heron island"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "sinking tower"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "tower's lower floors"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "eel tunnels"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "old road below"
                      Does = [ PlaceUse.Shows ] } ] } }
      { Id = "rope-bridge-gorge"
        Name = "deep gorge"
        World = None
        Land =
          "A river gorge too steep for roads, where villages face each other over the drop and everything goes across by rope."
        Tone = "Brave in the body and shy in talk. People cross on a wire for a loaf, and blush when thanked."
        Settings = [ Setting.Mountain; Setting.Water ]
        Needs = []
        Places =
          [ place
                "bridge head"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "rope maker"; "toll taker"; "kite seller" ]
                "Nine rope bridges start from one square, and children are roped to a post until they are seven."
                "The toll taker lets one bridge go free, and warns people about it if asked twice."
            place
                "facing village"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "weaver"; "bell founder" ]
                "The two villages talk across by flags, and have flags for jokes."
                "The far side has flown the flag for a wedding all week, and has not said whose."
            place
                "otter landing"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "otter trainer"; "fish buyer" ]
                "Tame otters fish the pools on long leads, and argue with their owners over the last fish."
                "One otter keeps bringing up spoons."
            place
                "hanging gardens"
                PlaceKind.Height
                Terrain.Rough
                true
                false
                Part.Here
                [ "bean picker" ]
                "Beans, melons and hens live in nets hung on the cliff, and are picked from a swinging chair."
                "Someone has a net on the overhang that cannot be reached from either side."
            place
                "wind gate"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The gorge narrows to a slot where the wind is strong enough to lean on, and hats from everywhere lie behind it."
                "A rope has been strung through the gate at the height of a hand."
            place
                "fallen bridge landing"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The stump of a stone bridge sticks out over the river, with a chair on its end."
                "The bridge was taken down, not broken, and its stones are in the walls of one house."
            place
                "river caves"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "raft man's widow" ]
                "The river goes into the cliff and comes out half a mile later, with whatever fell into it."
                "A shelf above the water holds everything that was worth keeping, sorted by size."
            place
                "weavers' tunnel"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                [ "weaver" ]
                "A tunnel links both villages under the river, and its walls are hung with cloth from end to end."
                "Both villages deny the tunnel, and each keeps its half very clean." ]
        BelowShut =
          Some "The cloth at the end of the tunnel hides a door, and it is held shut by somebody on the other side."
        Ways =
          [ { Text = "The mule stair, nine hundred steps to the plain above."
              To = None
              Shut = None }
            { Text = "Rafts down the river, for those who do not mind where they stop."
              To = None
              Shut = Some "The river is up to the bridge ropes and full of whole trees." } ]
        Dangers =
          [ { Text = "A worn rope with a new knot in it."
              Foe = None
              Level = 1 }
            { Text = "Eagles that take lambs, and dive at anybody near the nests."
              Foe = None
              Level = 1 }
            { Text = "Rope cutters who ask for money from the middle of a bridge."
              Foe = Some "bandit"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.WinOver; AimKind.FindSomebody; AimKind.GetOut ]
                Has = [ Nature.Heights; Nature.FreshWater ]
                Never = [ Nature.Dry; Nature.Heat; Nature.Sea ]
                Troubles =
                  [ { Who = "the toll taker"
                      Wants = "to have {person} cross by any bridge but the free one" }
                    { Who = "the far village"
                      Wants = "to hold the wedding before {person} hears whose it is" }
                    { Who = "the otter fishers"
                      Wants = "to find who threw {thing} into the river, and from which side" } ]
                Uses =
                  [ { Place = "bridge head"
                      Does = [ PlaceUse.Gathers; PlaceUse.Bars ] }
                    { Place = "facing village"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "otter landing"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "hanging gardens"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "wind gate"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "fallen bridge landing"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "river caves"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "weavers' tunnel"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] } ] } }
      { Id = "charcoal-forest"
        Name = "charcoal wood"
        World = None
        Land =
          "A deep forest that has been cut and grown again so often that it has streets, with charcoal burners' fires in its clearings and a lost village at its middle."
        Tone = "Smoky, patient and superstitious about manners. People greet a fire before they greet its owner."
        Settings = [ Setting.Wild ]
        Needs = []
        Places =
          [ place
                "burners' ring"
                PlaceKind.Camp
                Terrain.Open
                true
                true
                Part.Here
                [ "charcoal burner"; "axe grinder"; "cook" ]
                "Twelve domes of turf smoke in a circle, and somebody sits awake beside each on a one legged stool."
                "One dome has burned for a month and nobody will open it."
            place
                "sawpit village"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "sawyer"; "chair maker"; "widow with a mule" ]
                "The houses are made of the boards that nobody would buy, so every wall has a surprising shape in it."
                "The best sawyer has begun to cut boards for a very large box and says that it is for apples."
            place
                "numbered oaks"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "forester" ]
                "Each old oak has a brass number, and the forester greets them in order."
                "Two trees have the same number, and one of them is not as old as it looks."
            place
                "wild pig wallow"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "truffle hunter" ]
                "Pigs have dug a chain of ponds along the stream, and frogs have moved in as if it were built for them."
                "The truffle hunter pays the pigs in acorns, and has seen a pig refuse."
            place
                "sled road"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "sled driver" ]
                "Greased logs lie across the track so that loads slide down it by themselves, with a rider to shout."
                "A sled came down last week with no load, no rider and a warm seat."
            place
                "overgrown square"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A market square stands in the deep wood with full grown beeches in it, each inside a neat iron railing."
                "The railings are painted every spring."
            place
                "root cellars"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The houses above have gone, but their cellars are still roofed by roots, and still have shelves."
                "The jars on one shelf were filled this autumn."
            place
                "under the great dome"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                [ "charcoal burner's daughter" ]
                "Below the dome that never cools is a brick kiln, much older, with rooms round it that are pleasantly warm."
                "Someone fires pots there that are sold in the city as antiques." ]
        BelowShut =
          Some "Heat comes through the door like a hand, and the burner will not let the fire go out without a reason."
        Ways =
          [ { Text = "The sled road down to the river wharf."
              To = None
              Shut = None }
            { Text = "A line of blazed trees to the far edge of the wood, two days or so."
              To = None
              Shut =
                Some "A fire is eating through the ground there, with no flame, and the trees fall over one by one." } ]
        Dangers =
          [ { Text = "Trees that burners have undercut and left standing."
              Foe = None
              Level = 1 }
            { Text = "A bear that has learned to open doors."
              Foe = Some "brown-bear"
              Level = 1 }
            { Text = "Timber thieves who have too many saws to run away with."
              Foe = Some "bandit"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.FindOut ]
                Has = [ Nature.Heat; Nature.Empty; Nature.Dark ]
                Never = [ Nature.Sea; Nature.Crowds; Nature.Heights ]
                Troubles =
                  [ { Who = "the one who watches the closed dome"
                      Wants = "to let {thing} cool for as long as it takes, and to be asked nothing" }
                    { Who = "the best sawyer"
                      Wants = "to have the box ready before {person} asks what it is for" }
                    { Who = "the timber thieves"
                      Wants = "to swap {thing} for a way out past the forester" } ]
                Uses =
                  [ { Place = "burners' ring"
                      Does = [ PlaceUse.Gathers; PlaceUse.Guards ] }
                    { Place = "sawpit village"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "numbered oaks"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "wild pig wallow"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "sled road"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "overgrown square"
                      Does = [ PlaceUse.Shows; PlaceUse.Gathers ] }
                    { Place = "root cellars"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "under the great dome"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "chalk-cliff-lights"
        Name = "chalk coast"
        World = None
        Land =
          "A line of white cliffs with seven lighthouses on it, of which five are lit, and a town that lives on ships either way."
        Tone =
          "Breezy and a little guilty. People are kind to sailors, and change the subject when asked about the old days."
        Settings = [ Setting.Coast ]
        Needs = []
        Places =
          [ place
                "lower light town"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "ship's baker"; "rope seller"; "harbour clerk" ]
                "Bow figures from old ships stand over the shop doors, and each shop is named after its ship."
                "One figure has been taken down, and the shop says that it was the wrong ship."
            place
                "chalk pits"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "chalk cutter" ]
                "Everything for a mile is white, the dogs too, and rain runs off the workings like milk."
                "The cutters break up any stone with a print in it, and one of them has started to keep them."
            place
                "fifth light"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "light keeper"; "telescope seller" ]
                "The keeper is ninety, climbs the stairs twice a day and has painted each step with a birthday."
                "She writes down every ship, and the harbour has asked her twice for last winter's book."
            place
                "dark light"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The sixth lighthouse has stood dark for thirty years, and its door is painted shut."
                "The lamp room windows are the only clean ones on the cliff."
            place
                "cliff meadow"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "goat girl"; "egg collector" ]
                "The grass runs level to an edge with nothing past it, and a row of worn seats looks out to sea."
                "The seats are all taken on one evening of the year, and nobody will say for whom."
            place
                "beach of keels"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "driftwood man" ]
                "Seven keels stick out of the shingle in a row, too even for storms to have done it."
                "The driftwood man sells the ribs as cradles."
            place
                "wreckers' stair"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A stair goes from the beach up through the chalk, with a landing behind half of the cellars in town."
                "Each landing has a bell, and one bell has a new clapper."
            place
                "chapel of thanks"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "A room in the chalk has pews and a list of ships on the wall, with thanks after each name."
                "The last name was cut this year, and has no thanks after it."
            place
                "eighth light"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A lamp as big as a room stands behind a shutter in the cliff, below the level of every other light."
                "It has been trimmed, and it points where the charts say that there is no rock." ]
        BelowShut = Some "The stair is shut by a grille, and the sea fills the lowest turn of it for half the day."
        Ways =
          [ { Text = "The cliff road, with a bench at every mile and a fine view of the weather."
              To = None
              Shut = None }
            { Text = "Coasters from the harbour, going both ways."
              To = None
              Shut = Some "A chain is drawn across the harbour mouth until the harbour clerk finds a missing page." } ]
        Dangers =
          [ { Text = "The edge itself, which moves inland by a yard at a time."
              Foe = None
              Level = 1 }
            { Text = "Townsfolk who still know the old trade and would hate to have it known."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "False lights on foggy nights, which lead walkers and boats the same way."
              Foe = None
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.StopThing; AimKind.GetThing ]
                Has = [ Nature.Sea; Nature.Heights ]
                Never = [ Nature.Heat; Nature.Dry ]
                Troubles =
                  [ { Who = "the harbour clerk"
                      Wants = "to burn the page that says when {person} came ashore" }
                    { Who = "the keeper of the fifth light"
                      Wants = "to give {thing} to somebody honest before she dies" }
                    { Who = "a shopkeeper of the lower town"
                      Wants = "to sell {thing} without saying which ship it came from" } ]
                Uses =
                  [ { Place = "lower light town"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "fifth light"
                      Does = [ PlaceUse.Shows; PlaceUse.Shelters ] }
                    { Place = "dark light"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "cliff meadow"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "beach of keels"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "wreckers' stair"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "chapel of thanks"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "eighth light"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "dry-lake-boats"
        Name = "dry lake"
        World = None
        Land =
          "A lake that went away one summer and left a town of fishers on a beach, with their boats lying where they last floated."
        Tone = "Hopeful, sunburnt and a bit cracked. The boats are still painted every year."
        Settings = [ Setting.Wild; Setting.Water ]
        Needs = []
        Places =
          [ place
                "old quay"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "boat painter"; "salt fish seller"; "water carrier" ]
                "The quay stands six men high over grass, with ladders down to where the ships lie in flowers."
                "The harbour master still writes in the log each evening, and yesterday he wrote down an arrival."
            place
                "keel village"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "goat herd"; "shipwright"; "card player" ]
                "Families have moved into the stranded boats, and argue about whose turn it is to be captain."
                "One boat has been turned round to face the other way, and it takes thirty people to do that."
            place
                "cracked middle"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The mud has dried into plates as large as rooms, with gaps deep enough to lose a leg in."
                "Cold air comes up through one crack, and smells of rain."
            place
                "fish tree grove"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "glue maker" ]
                "Old net poles have taken root on the lake bed, and still have their corks and floats."
                "The glue maker found a live fish there after a dry week."
            place
                "island hill"
                PlaceKind.Height
                Terrain.Open
                true
                false
                Part.Here
                [ "hermit"; "hen keeper" ]
                "What was an island is a hill now, with a jetty sticking out from its top."
                "The hermit moved there for peace, and now has people walk past every day, and likes it."
            place
                "pay ship wreck"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A big flat ship lies on its side with holes cut in it, and every hole is somebody's life's work."
                "The chest was found long ago, empty, and with a receipt in it."
            place
                "under the plates"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Beneath the mud is a slope of wet sand and black pools, with a roof that ticks as it dries."
                "Somebody has carried planks down there, and laid them as if for a wheelbarrow."
            place
                "sluice hall"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "A hall of dressed stone holds a gate as big as a house front, half open."
                "The gate was opened from this side, and the crank has been hung up tidily."
            place
                "lake below"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                [ "blind fisher" ]
                "The lake is all still here, in the dark, with small waves and a boat on it."
                "The fisher sells his catch at the quay before anybody is up, and nobody asks." ]
        BelowShut = Some "The crack is wide enough for a person at noon only, when the plates have shrunk."
        Ways =
          [ { Text = "The shore road, which still follows every bay."
              To = None
              Shut = None }
            { Text = "Straight over the lake bed, a day shorter and with no shade."
              To = None
              Shut = Some "A dust wind stands over the lake bed like a brown wall." } ]
        Dangers =
          [ { Text = "The mud plates, some of which are lids."
              Foe = None
              Level = 1 }
            { Text = "Treasure seekers who have dug for years and think that everybody else has found something."
              Foe = Some "commoner"
              Level = 1 }
            { Text = "Pale crocodiles by the water below, which have not seen a light for a long time."
              Foe = Some "crocodile"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.FindOut; AimKind.WinOver ]
                Has = [ Nature.Dry; Nature.Heat; Nature.Dark; Nature.Empty ]
                Never = [ Nature.Cold; Nature.Heights ]
                Troubles =
                  [ { Who = "the harbour master"
                      Wants = "to be believed about the night when {person} came in by a lake with no water" }
                    { Who = "the treasure seekers"
                      Wants = "to follow whoever is sent to look for {thing}" }
                    { Who = "the fisher of the lake below"
                      Wants = "to keep {person} from telling the town where the water went" } ]
                Uses =
                  [ { Place = "old quay"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "keel village"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "cracked middle"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "fish tree grove"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "island hill"
                      Does = [ PlaceUse.Shows; PlaceUse.Shelters ] }
                    { Place = "pay ship wreck"
                      Does = [ PlaceUse.Hides; PlaceUse.Gathers ] }
                    { Place = "under the plates"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "sluice hall"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "lake below"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] } ] } }
      { Id = "glassmakers-dunes"
        Name = "glass coast"
        World = None
        Land =
          "Dunes of very white sand behind a windy shore, with a town of glassmakers whose furnaces have not gone out in a hundred years."
        Tone = "Hot tempered at work and dreamy after it. People apologise to a glass before they throw it."
        Settings = [ Setting.Coast; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "furnace row"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "glass blower"; "stoker"; "bead seller" ]
                "Every chimney glows at its top, and at night the town looks like a shelf of lamps."
                "The stokers have noticed that one furnace burns less wood than it should, and is hotter."
            place
                "broken glass beach"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "glass picker" ]
                "The sea has ground a hundred years of broken glass smooth, and the beach clinks when a wave goes out."
                "The pickers find pieces of one window, in order, a bit further on each week."
            place
                "window house"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "glass painter"; "glazier"; "guide" ]
                "The guild's hall is all window, and shows the town's history to anybody who stands there at the right hour."
                "One pane shows a street that has not been built, and the glazier swears that it came with the rest."
            place
                "walking dune"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "fence mender" ]
                "A dune as high as a church moves by a yard a week, and has a street of the town on its back edge."
                "It has uncovered a door, and three families have brought keys to try in it."
            place
                "lightning field"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "glass root digger" ]
                "Storms strike the same flat, and diggers bring up branching roots of glass as long as an arm."
                "The best digger has found one that goes down further than her rope."
            place
                "buried street"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "Roofs stand out of the sand like boats, and one may go in at an attic and walk downstairs."
                "The people left in good order, and took the stair carpets."
            place
                "sand cellars"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "In the houses under the dune the rooms are full to the sill, and the windows show sand like a cut cake."
                "Somebody has shovelled one kitchen clear and has been cooking there."
            place
                "glass roots"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Below the lightning field the roots join into a cave of green branches, that ring if one hums."
                "The cave gives back a tune a moment before one has finished it." ]
        BelowShut = Some "Loose sand runs back into the hole as fast as one digs, unless a glassmaker melts the edge."
        Ways =
          [ { Text = "The shell road along the shore."
              To = None
              Shut = None }
            { Text = "Sand carts to the river, which come back empty and will take people."
              To = None
              Shut = None }
            { Text = "The plank path over the dunes."
              To = None
              Shut = Some "The big dune has walked over the path, and its planks come out on the far side." } ]
        Dangers =
          [ { Text = "Falling sand in the buried street."
              Foe = None
              Level = 1 }
            { Text = "Scorpion diggers, a gang who sell what was buried and dislike witnesses."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Hunting spiders the colour of sand, under anything that gives shade."
              Foe = Some "giant-spider"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.FindSomebody ]
                Has = [ Nature.Heat; Nature.Dry; Nature.Sea ]
                Never = [ Nature.Cold; Nature.FreshWater ]
                Troubles =
                  [ { Who = "the oldest glass blower"
                      Wants = "to melt {thing} down, because she made it and is ashamed of it" }
                    { Who = "the fence mender"
                      Wants = "to dig {person} out of an old promise about the buried street" }
                    { Who = "the scorpion diggers"
                      Wants = "to be first at {thing} when the dune has moved on" } ]
                Uses =
                  [ { Place = "furnace row"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "window house"
                      Does = [ PlaceUse.Shows; PlaceUse.Gathers ] }
                    { Place = "broken glass beach"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "walking dune"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "lightning field"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "buried street"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "sand cellars"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "glass roots"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "city-on-the-bridge"
        Name = "bridge city"
        World = None
        Land =
          "A city that stands wholly on one enormous bridge, five storeys high, with a river trade below it and no agreement on which bank it belongs to."
        Tone = "Crowded, witty and nosy. Rents go by the view, and quarrels are settled by leaning out of the window."
        Settings = [ Setting.City; Setting.Water ]
        Needs = []
        Places =
          [ place
                "middle arch market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "bird seller"; "rent collector"; "soup cook" ]
                "Stalls line both sides of the only street, and a cart in the middle can stop the whole city."
                "The two ends hold different market days, and the stalls in the middle do not know which to obey."
            place
                "house with the crane"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "crane man"; "freight clerk" ]
                "Cargo is lifted from barges straight through the floor of a tavern."
                "A crate has hung half way for three days, because the clerk will not say for whom it is."
            place
                "windmill row"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "miller"; "roof cat's owner" ]
                "Eleven small windmills turn on the roofs, and people have made a second street of planks between them."
                "One mill turns when there is no wind."
            place
                "left bank gate"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "gate guard"; "map seller" ]
                "The left gate has a customs table, a flag and a very bored band."
                "The right gate has all the same things, and both bands play the same tune, a beat apart."
            place
                "empty pier house"
                PlaceKind.Ruin
                Terrain.Open
                false
                false
                Part.Here
                []
                "One house on the whole crowded bridge stands empty, and its neighbours have quietly spread their washing over it."
                "Its rent is paid, on the day, by a different child each month."
            place
                "mud banks"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "mud lark"; "coal picker" ]
                "At low water people walk below the city and pick up what it has dropped."
                "All the finds belong to the finder, except for keys, which a woman buys at a fair price."
            place
                "inside the pier"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The great piers are hollow, with a stair, small windows and rooms that shake when a barge bumps them."
                "The caretaker of pier six has asked for a second bed and a small coat."
            place
                "river chamber"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A door below the water line opens into a dry room where the river goes past a thick round window."
                "There are two chairs at the window, and a chart of what has gone by."
            place
                "first bridge"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "An older bridge stands inside this one, with its own shop signs and its own worn street."
                "Two people live there who think that the rest of us are upstairs." ]
        BelowShut =
          Some "The stair in the pier is walled up at the second turn, with bricks that carry this year's stamp."
        Ways =
          [ { Text = "The left bank road, to the hills and the king's towns."
              To = None
              Shut = None }
            { Text = "The right bank road, to the plain."
              To = None
              Shut = None }
            { Text = "Barges, up or down, from the crane house."
              To = None
              Shut = Some "Barges lie nose to tail below the arches, and none may move until the crate is claimed." } ]
        Dangers =
          [ { Text = "Pickpockets who work in families and give good directions."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Loose roof planks, five storeys up."
              Foe = None
              Level = 1 }
            { Text = "Men from both banks who recruit by getting people drunk."
              Foe = Some "tough"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.WinOver; AimKind.FindOut ]
                Has = [ Nature.Crowds; Nature.FreshWater; Nature.Heights ]
                Never = [ Nature.Dry; Nature.Empty ]
                Troubles =
                  [ { Who = "the crane man"
                      Wants = "to be rid of {thing}, which hangs in his tavern and frightens the drinkers" }
                    { Who = "the guards of both gates"
                      Wants = "to be the side that {person} belongs to" }
                    { Who = "the caretaker of pier six"
                      Wants = "to keep {person} fed, and nobody the wiser" } ]
                Uses =
                  [ { Place = "middle arch market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "house with the crane"
                      Does = [ PlaceUse.Gathers; PlaceUse.Hides ] }
                    { Place = "windmill row"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "left bank gate"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "empty pier house"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "mud banks"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "inside the pier"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] }
                    { Place = "river chamber"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "first bridge"
                      Does = [ PlaceUse.Shelters; PlaceUse.Hides ] } ] } }
      { Id = "gravemakers-hill"
        Name = "burial hill"
        World = None
        Land =
          "A pleasant hill town that has buried the dead of nine cities for as long as anybody has kept books, and does it very well."
        Tone = "Kind, tidy and cheerful. People here find death less of a worry than bad lettering."
        Settings = [ Setting.City; Setting.Mountain ]
        Needs = []
        Places =
          [ place
                "stonecutters' street"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "letter cutter"; "flower seller"; "coffin maker" ]
                "Unfinished headstones lean along the street, and people read them aloud for practice."
                "A stone has been ordered for somebody who came to choose the letters in person."
            place
                "mourners' inn"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "innkeeper"; "hired mourner"; "harp player" ]
                "The inn has a room for weeping and a room for the quarrel afterwards, with thick walls between."
                "A guest has come to nine funerals this month, and has wept best at all of them."
            place
                "garden of nine cities"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "gardener"; "bench mender" ]
                "Each city has its own terrace, with its own trees, and they are as jealous here as they are at home."
                "The gardener has found a tenth terrace on the oldest plan."
            place
                "paupers' slope"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "grave digger" ]
                "Plain wooden markers stand in rows on the windy side, and all of them have been freshly painted."
                "The painter leaves a small number on each marker, and has reached four hundred."
            place
                "goat path tombs"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "goat herd" ]
                "Old rock tombs open along a cliff path, and goats look out of them."
                "One tomb has a curtain."
            place
                "waxworks"
                PlaceKind.Building
                Terrain.Open
                false
                false
                Part.Here
                [ "wax modeller" ]
                "The famous dead sit here in their own clothes, and visitors may pull up a chair."
                "One figure is of a person whom several people in town have met."
            place
                "upper vaults"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "vault keeper" ]
                "Long shelves hold the dead of good families, with a lamp for each that a visitor may light."
                "The keeper sells lamp oil, and one family has bought enough for a year of nights."
            place
                "bone library"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The oldest dead have been sorted by kind, thigh with thigh, on shelves that go up out of sight."
                "A gap has been left in the row of skulls, the width of one, and it has been dusted."
            place
                "stair of names"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A stair goes down through the hill with a name on each step, and the names get shorter."
                "Somebody has begun to cut names from the bottom upwards." ]
        BelowShut = Some "The lower vaults have a lock with nine keyholes, and one of the nine cities has lost its key."
        Ways =
          [ { Text = "The processional road, wide and well kept, with a rest house at each hour."
              To = None
              Shut = None }
            { Text = "The quarry path behind the hill."
              To = None
              Shut = None }
            { Text = "Any returning hearse, which goes home empty and is glad of company."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Grave robbers, who are mostly after the lead."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Rotten floors between one vault and the next."
              Foe = None
              Level = 1 }
            { Text = "Great centipedes among the bones."
              Foe = Some "giant-centipede"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.FindSomebody; AimKind.WinOver ]
                Has = [ Nature.Crowds; Nature.Dark; Nature.Heights ]
                Never = [ Nature.Sea; Nature.Heat ]
                Troubles =
                  [ { Who = "the stonecutter"
                      Wants = "to know whether {person} is dead before the last letter is cut" }
                    { Who = "the guest at nine funerals"
                      Wants = "to be left alone with {thing} for as long as one candle burns" }
                    { Who = "the family that buys the oil"
                      Wants = "to keep {person} from counting who lies on their shelf" } ]
                Uses =
                  [ { Place = "stonecutters' street"
                      Does = [ PlaceUse.Betrays; PlaceUse.Shows ] }
                    { Place = "mourners' inn"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "garden of nine cities"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "paupers' slope"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "goat path tombs"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "waxworks"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "upper vaults"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "bone library"
                      Does = [ PlaceUse.Guards; PlaceUse.Shows ] }
                    { Place = "stair of names"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] } ] } }
      { Id = "cistern-steppe"
        Name = "horse steppe"
        World = None
        Land =
          "An open grassland of horse herders with no river in it, which lives on huge covered cisterns that somebody else built."
        Tone = "Hospitable, boastful and strict about water. A horse is discussed at length, and a debt in one word."
        Settings = [ Setting.Wild; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "sitting stone camp"
                PlaceKind.Camp
                Terrain.Open
                true
                true
                Part.Here
                [ "horse trader"; "felt maker"; "wrestler" ]
                "Felt tents stand round a great flat stone where people sit to bargain, and it is worn into seats."
                "One seat is kept empty, and the traders look at it before they name a price."
            place
                "first cistern"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "water steward"; "brick mender" ]
                "A low dome covers a stair of a hundred steps to black, cold water."
                "The steward marks the level each day, and it falls faster on the days when nobody comes."
            place
                "racing mile"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "jockey"; "saddle maker" ]
                "A straight mile of short grass has a post at each end, polished by winners who touched it."
                "A riderless horse wins every autumn, and goes home before anybody can look at its brand."
            place
                "burnt grass"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A black stripe runs over the plain as far as one can see, with new green already in it."
                "It was lit in a straight line, and it stops short of one tent ring."
            place
                "hawk rocks"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "falconer" ]
                "The only high place for days is a heap of red rocks, white with droppings, where young hawks are taken."
                "A falconer has seen lights move in a line across the plain, where there is no road."
            place
                "wall that stops"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A brick wall twice the height of a rider starts in the grass, goes on for a mile and stops."
                "The herders say that it was a present, and that it was not wanted."
            place
                "dry cistern"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The second cistern holds only echoes, a row of pillars and a line of salt where the water stood."
                "The drain in the floor has been opened with a proper key."
            place
                "water road"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "brick mender's brother" ]
                "A brick tunnel, high enough for a horse, links the cisterns under the plain."
                "There are hoof marks in it, and hay."
            place
                "builders' pump house"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                []
                "Wheels as tall as houses stand in a row in the dark, and one still turns, a tooth at a time."
                "A list of repairs hangs beside it, and the last ones are in the herders' own letters." ]
        BelowShut = Some "The water steward holds the key of the stair, and gives it to nobody who has not raced."
        Ways =
          [ { Text = "The market trail, marked by tall poles with horse tails on them."
              To = None
              Shut = None }
            { Text = "Straight across the grass with a herding family, who go where the grass is."
              To = None
              Shut = Some "The whole north of the plain is on fire, low and slow and miles wide." } ]
        Dangers =
          [ { Text = "Horse thieves, who are respected until they are caught."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Thirst, for whoever is refused a cup."
              Foe = None
              Level = 1 }
            { Text = "Lean plains wolves that follow the herds."
              Foe = Some "wolf"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.WinOver; AimKind.GetOut ]
                Has = [ Nature.Dry; Nature.Empty; Nature.Dark ]
                Never = [ Nature.Sea; Nature.Heights; Nature.Crowds ]
                Troubles =
                  [ { Who = "the water steward"
                      Wants = "to learn who gave {person} a key to the drain" }
                    { Who = "the herders who were spared by the fire"
                      Wants = "to be believed when they say that {person} did not light it" }
                    { Who = "the falconer"
                      Wants = "to trade {thing} for a horse before anybody asks where he found it" } ]
                Uses =
                  [ { Place = "sitting stone camp"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "first cistern"
                      Does = [ PlaceUse.Gathers; PlaceUse.Guards ] }
                    { Place = "racing mile"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "burnt grass"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "hawk rocks"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "wall that stops"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "dry cistern"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "water road"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "builders' pump house"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "paper-valley"
        Name = "steam valley"
        World = None
        Land =
          "A narrow valley of hot springs where paper is made, with sheets drying on every wall and hill, and a sum of money pressed into some of them."
        Tone = "Gentle, inky and careful. People weigh a word as they weigh a sheet, and lie on neither lightly."
        Settings = [ Setting.Mountain; Setting.Water ]
        Needs = []
        Places =
          [ place
                "sheet town"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "paper maker"; "ink seller"; "kite maker" ]
                "White sheets cover every wall that gets the sun, and the wind makes the whole town rustle."
                "The weather has been fine and orders are full, but the mills have been told to stop making one size."
            place
                "bath steps"
                PlaceKind.Water
                Terrain.Open
                true
                true
                Part.Here
                [ "bath attendant"; "egg boiler"; "rag buyer" ]
                "Pools go down the hill like stairs, from too hot at the top to pleasant at the bottom, where the talk is."
                "The top pool has cooled enough to sit in, and only the old people are worried."
            place
                "rag barns"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "rag sorter"; "button collector" ]
                "Clothes from half the kingdom are sorted here by the barn full, and the pockets belong to the sorters."
                "A sorter has found the same letter in three coats, begun and never finished."
            place
                "coin mill"
                PlaceKind.Building
                Terrain.Open
                false
                false
                Part.Here
                [ "mill guard"; "sworn paper maker" ]
                "One mill stands behind a double fence and makes the paper that the king's notes are printed on."
                "The mill counts its sheets three times, and the third count is always the best one."
            place
                "mud pots"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "potter" ]
                "Grey mud boils and plops in round holes, and somebody has given all of the holes names."
                "A new hole opened in the path last week, and has been fenced by a person who must have known."
            place
                "wasp wood"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "wasp watcher" ]
                "Paper wasps hang nests as big as sheds from the pines, and the first paper makers learned from them."
                "The wasps have begun to use printed paper, and one can read it."
            place
                "steam tunnels"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "pipe fitter" ]
                "Clay pipes carry the heat from under the hill to every mill, through tunnels as warm as a bed."
                "One pipe goes off by itself and is on nobody's bill."
            place
                "second mill"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                [ "sworn paper maker's cousin" ]
                "A small neat mill works by lamplight in a cave, with the king's own pattern in its frames."
                "The notes that it makes are better than the king's."
            place
                "hot heart"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The tunnels end at a lake that shivers with heat, under a roof hung with yellow needles."
                "Somebody has set a stone weir across its outlet, one row higher each month." ]
        BelowShut = Some "Steam fills the tunnel from wall to wall whenever the mills shut their valves for the night."
        Ways =
          [ { Text = "The cart road down the valley, under arches of drying sheets."
              To = None
              Shut = None }
            { Text = "The pass at the valley's head."
              To = None
              Shut = Some "Hot mud has run over the pass road and is still steaming." } ]
        Dangers =
          [ { Text = "Scalding steam at the joints of the pipes."
              Foe = None
              Level = 2 }
            { Text = "Guards of the coin mill, who are paid by the arrest."
              Foe = Some "guard"
              Level = 1 }
            { Text = "Forgers with a great deal to lose."
              Foe = Some "tough"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.StopThing; AimKind.GetThing ]
                Has = [ Nature.Heat; Nature.FreshWater; Nature.Dark ]
                Never = [ Nature.Sea; Nature.Cold; Nature.Empty ]
                Troubles =
                  [ { Who = "the rag sorter"
                      Wants = "to give {person} the letter that was begun three times" }
                    { Who = "the guards of the coin mill"
                      Wants = "to arrest somebody for {thing} before the week is out" }
                    { Who = "the old people of the top pool"
                      Wants = "to have {person} look at the heat before the pool goes cold" } ]
                Uses =
                  [ { Place = "sheet town"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "bath steps"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "rag barns"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "coin mill"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "mud pots"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "wasp wood"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "steam tunnels"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "second mill"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "hot heart"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "town-over-the-old-town"
        Name = "reservoir"
        World = None
        Land =
          "A long lake behind a dam, with a new town on its shore and the old one under it, where the church spire still shows in dry years."
        Tone =
          "Polite on top and sore beneath. There are those who sold and those who did not, and they use different bakers."
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "new town front"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "baker"; "boat hirer"; "surveyor" ]
                "All the houses are the same age and the same yellow, and people have done brave things with their doors."
                "The two bakers each say that the other's grandfather signed first."
            place
                "dam walk"
                PlaceKind.Height
                Terrain.Open
                true
                true
                Part.Here
                [ "dam keeper"; "fried fish seller" ]
                "One can walk along the top with a lake at one's elbow, and birds flying far below on the other side."
                "The keeper has asked for forty sacks of clay, and will not say for which end."
            place
                "spire buoy"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "ferryman" ]
                "A red buoy marks the spire of the old church, and people row out to it to get married."
                "The rope of the buoy has been cut and tied again, with a better knot."
            place
                "stayers' hill"
                PlaceKind.Town
                Terrain.Rough
                true
                false
                Part.Here
                [ "stubborn farmer"; "weaver" ]
                "Six farms above the water line never moved, and look down on everybody."
                "They have a well that has gone salty, a hundred miles from any sea."
            place
                "drowned orchard shore"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "driftwood seller" ]
                "Dead apple trees stand in the shallows, and cormorants sit in them with their wings out."
                "Someone has hung a lantern in the tree that is furthest out."
            place
                "dry valley"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "stone picker" ]
                "Below the dam the river is a bed of round stones, with bridges over nothing."
                "The stones are damp on one side of the valley and not on the other."
            place
                "gate tunnels"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                [ "valve man" ]
                "Tunnels run through the dam to iron wheels as tall as a door, with a chair and a cup by each."
                "The third wheel has been turned a little every night, and there is a pencil mark to show how far."
            place
                "old high street"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "In a dome of thick glass and iron, made for the inspectors, one can stand in the old street with the lake overhead."
                "There are lamps in a shop window across the way, out in the water."
            place
                "bank vault"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The old bank's cellar was sealed with wax and lead, and it is still dry."
                "The deeds in it do not say what the new town thinks that they say." ]
        BelowShut =
          Some "The inspectors' door is shut by the weight of the lake until the water is let down by ten feet."
        Ways =
          [ { Text = "The dam road, to the lowland towns."
              To = None
              Shut = None }
            { Text = "The ferry to the far shore, twice a day."
              To = None
              Shut = Some "The ferry is chained up, and its bell has been taken away." }
            { Text = "The old valley road, which walks into the lake and comes out on the other side."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Weeds and cold in the drowned streets."
              Foe = None
              Level = 2 }
            { Text = "Hired men who want the dam to be left alone."
              Foe = Some "tough"
              Level = 1 }
            { Text = "A very old pike, longer than the ferry, that takes dogs."
              Foe = Some "hunter-shark"
              Level = 2 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.GetThing; AimKind.FindOut ]
                Has = [ Nature.FreshWater; Nature.Dark ]
                Never = [ Nature.Heat; Nature.Heights; Nature.Dry ]
                Troubles =
                  [ { Who = "the keeper of the dam"
                      Wants = "to find out what {person} wants with the third wheel" }
                    { Who = "the six families above the line"
                      Wants = "to have {thing} read aloud where the whole new town can hear" }
                    { Who = "the two bakers"
                      Wants = "to have {thing} stay under the water, for once agreed" } ]
                Uses =
                  [ { Place = "new town front"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "dam walk"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "spire buoy"
                      Does = [ PlaceUse.Shows; PlaceUse.Gathers ] }
                    { Place = "stayers' hill"
                      Does = [ PlaceUse.Betrays; PlaceUse.Shelters ] }
                    { Place = "drowned orchard shore"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "dry valley"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "gate tunnels"
                      Does = [ PlaceUse.Guards; PlaceUse.Bars ] }
                    { Place = "old high street"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "bank vault"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "college-warm-tunnels"
        Name = "college town"
        World = None
        Land =
          "A cold northern town with eleven quarrelling colleges, which are all heated by one furnace through one set of tunnels."
        Tone = "Clever, threadbare and always in the middle of an argument. Bets are paid in dinners."
        Settings = [ Setting.City; Setting.Under ]
        Needs = []
        Places =
          [ place
                "debating steps"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "bun seller"; "student"; "gown mender" ]
                "People argue on the wide steps for a crowd, and buns are thrown for a good point."
                "A stranger has won for nine days running and nobody has asked what college they are of."
            place
                "eleventh college"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "bursar"; "cook"; "porter" ]
                "The poorest college has the best cook, and members of the other ten climb in over the wall at supper."
                "The cook buys for a feast each week, and the feast has not been held yet."
            place
                "lending house"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "librarian"; "book binder" ]
                "Books are chained to the desks, and some of the desks have been borrowed."
                "A book on drains has been asked for by nine people this week."
            place
                "star roof"
                PlaceKind.Height
                Terrain.Open
                false
                false
                Part.Here
                [ "star watcher" ]
                "Brass tubes stand on the highest roof under small tents, all pointing at the same empty bit of sky."
                "The watchers do not agree on what they saw, and they have all stopped sleeping."
            place
                "frozen canal"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "skate hirer" ]
                "The canal is the main street for five months, with lanes, a fast side and a judge."
                "A square hole is cut fresh each night, in line with the furnace house."
            place
                "burnt lecture hall"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "The hall burned in the middle of a talk, and the speaker's notes are still pinned to the only wall."
                "Students of two colleges add to the notes at night, and are getting somewhere."
            place
                "warm tunnels"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "stoker"; "sleeping student" ]
                "Pipes wrapped in old gowns run under every street, and in winter half of the town lives beside them."
                "There is a price for a place by the pipe, and nobody knows who collects it."
            place
                "furnace house"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "head stoker" ]
                "One furnace as big as a chapel heats eleven colleges, and eats a forest a year."
                "No wood has been delivered since autumn."
            place
                "twelfth college"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A hall with tables, portraits and a high chair lies beneath the others, laid for dinner."
                "It struck itself off the list after a vote, and the vote was close." ]
        BelowShut = Some "The head stoker lets nobody past the furnace who cannot say what is burning in it."
        Ways =
          [ { Text = "The post road south, with a coach on most days."
              To = None
              Shut = None }
            { Text = "Skates along the canal to the sea."
              To = None
              Shut = Some "The ice has gone grey and soft, and the judge has hung out the black flag." } ]
        Dangers =
          [ { Text = "Student clubs with swords and a point to prove."
              Foe = Some "commoner"
              Level = 1 }
            { Text = "Rats in the warm tunnels, sleek and very bold."
              Foe = Some "giant-rat"
              Level = 1 }
            { Text = "Stokers who are sure that every stranger was sent to put out their fire."
              Foe = Some "commoner"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.WinOver; AimKind.FindSomebody ]
                Has = [ Nature.Cold; Nature.Crowds; Nature.Dark; Nature.Heat ]
                Never = [ Nature.Sea; Nature.Empty; Nature.Dry ]
                Troubles =
                  [ { Who = "the head stoker"
                      Wants = "to keep {person} from saying aloud what has burned since autumn" }
                    { Who = "the cook of the eleventh college"
                      Wants = "to have {person} at the feast, whatever the vote was" }
                    { Who = "the watchers on the star roof"
                      Wants = "to have {thing} back, because nobody believes them without it" } ]
                Uses =
                  [ { Place = "debating steps"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "eleventh college"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shelters ] }
                    { Place = "lending house"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "star roof"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "frozen canal"
                      Does = [ PlaceUse.Bars; PlaceUse.Gathers ] }
                    { Place = "burnt lecture hall"
                      Does = [ PlaceUse.Shows; PlaceUse.Hides ] }
                    { Place = "warm tunnels"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "furnace house"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "twelfth college"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] } ] } }
      { Id = "slate-mountain-cartway"
        Name = "slate country"
        World = None
        Land =
          "Bare hills of grey slate with a cartway up them on wooden rails, and small wet towns where the roofs, fences and tables are all of stone."
        Tone = "Dour for the first hour and then very funny. People sing on the way to work and not on the way back."
        Settings = [ Setting.Mountain; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "rail foot"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "cart driver"; "slate splitter"; "hat seller" ]
                "Carts come down the rails by their own weight, and ponies ride down in the last one."
                "A cart has come down each night this week with nothing in it but chalk marks."
            place
                "choir hall"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "choir master"; "tea maker" ]
                "The hall holds four hundred singers and has walls of slate, so that a whisper goes all the way round."
                "The choir master has banned one old song, and four hundred people hum it when he leaves the hall."
            place
                "splitting sheds"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "slate splitter"; "tally keeper" ]
                "A good splitter gets thirty sheets from a block as thick as a hand, and does it while talking."
                "The new slates split along a line that somebody has scratched."
            place
                "top incline"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "brake woman" ]
                "The rails go up a slope that ponies refuse, and a woman at the top holds everything by one lever."
                "She has been told to let the last cart run, and has not made up her mind."
            place
                "tip slopes"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "scrap picker" ]
                "Broken slate lies in slopes that hiss and slide all day, higher than the mountain was."
                "The tip has been moving faster on one side, and there is a chimney sticking out of it."
            place
                "fern farm"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "sheep farmer" ]
                "A farm in a fold of the hill has the only trees for miles, and has never sold."
                "The company has made an offer each year, and this year the farmer has sent one back."
            place
                "great chamber"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "rock man" ]
                "A hall has been cut out of the hill that would hold the town above it, with chains hanging into the dark."
                "The chains are for sitting on while one works, and one of them is still warm."
            place
                "number nine level"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The deepest rails run into black water, and go on under it."
                "A cart comes up out of the water when one pulls the rope." ]
        BelowShut =
          Some
              "The last incline is held shut by a gate of rails, and the brake woman has thrown its bolt over the edge."
        Ways =
          [ { Text = "The cartway down to the harbour, for those who can sit still."
              To = None
              Shut = None }
            { Text = "The drovers' path over the tops."
              To = None
              Shut = Some "Cloud has come down on the tops, thick enough to lose a hand in." } ]
        Dangers =
          [ { Text = "Runaway carts, which are quiet until the last bend."
              Foe = None
              Level = 1 }
            { Text = "Company men who read other people's letters."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Bad air in the closed levels, which puts out a lamp first."
              Foe = None
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.StopThing; AimKind.GetOut ]
                Has = [ Nature.Heights; Nature.Empty; Nature.Dark ]
                Never = [ Nature.Sea; Nature.Heat; Nature.Crowds ]
                Troubles =
                  [ { Who = "the woman at the lever"
                      Wants = "to know who {person} is before she lets the last cart run" }
                    { Who = "the farmer who never sold"
                      Wants = "to have {thing} proved before the tip reaches the yard" }
                    { Who = "the company's clerk"
                      Wants = "to open {person}'s letters one day before the post does" } ]
                Uses =
                  [ { Place = "rail foot"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "choir hall"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "splitting sheds"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "top incline"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] }
                    { Place = "tip slopes"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "fern farm"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "great chamber"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "number nine level"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "valley-of-the-long-bones"
        Name = "bone valley"
        World = None
        Land =
          "A mild farming valley under the skeleton of something that lay down there before there were hills, with ribs for bridges and a skull for a town hall."
        Tone = "Practical and fond. People call it the old dear, and ask its pardon when they drill a hole."
        Settings = [ Setting.Farm; Setting.Wild ]
        Needs = [ Need.Magic ]
        Places =
          [ place
                "skull hall"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "mayor"; "tooth polisher"; "wool buyer" ]
                "The town meets inside the skull, with windows in the eyes and a very good echo."
                "Someone has asked for the jaw to be oiled, and it was not the mayor."
            place
                "rib road"
                PlaceKind.Road
                Terrain.Open
                true
                true
                Part.Here
                [ "toll child"; "bell hanger"; "honey seller" ]
                "The road runs under ribs like the arches of a church, and each farm hangs a bell from its own."
                "The newest farm has no rib of its own, and has hung its bell on a neighbour's by night."
            place
                "finger farms"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "barley farmer"; "hedge layer" ]
                "Long low mounds spread out in a fan at the valley's end, and the barley on them comes up first."
                "The mounds are nearer together than they are on the old map."
            place
                "marrow pits"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "soap boiler"; "digger" ]
                "White powder is dug here for the fields, and anything grows on it, if one uses very little."
                "A farmer used a whole sack, and has put a tall fence round what came up."
            place
                "hip mountain"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "goat herd" ]
                "The hip stands bare on the hill like a broken bowl, and holds a lake that warms up in winter."
                "The goats give birth there every year, all on one night."
            place
                "back road"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A row of old houses follows the back, one on each bone, and all of them were left when the third one moved."
                "Someone still sweeps the third doorstep."
            place
                "inside the long bone"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "marrow digger" ]
                "The thigh is a tunnel a mile long, smooth and dry, with a floor that gives a little."
                "The diggers stopped where the wall turns from white to pink."
            place
                "under the ribs"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Beneath the turf inside the ribs is a hollow as large as a field, and it is warm."
                "Something as big as a barn hangs there, wrapped in roots, and it has been mended." ]
        BelowShut =
          Some "Roots as thick as bodies have closed over the hole, and they draw back from a warm hand, very slowly."
        Ways =
          [ { Text = "The rib road, out past the last bone."
              To = None
              Shut = None }
            { Text = "The wool boats on the stream."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Animals that ate at the marrow pits and did not stop growing."
              Foe = Some "dire-wolf"
              Level = 1 }
            { Text = "Bone thieves, who saw at night and sell to alchemists."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "The ground itself, which shifts by a hand's breadth in its sleep."
              Foe = None
              Level = 2 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.WinOver; AimKind.FindOut ]
                Has = [ Nature.Heights; Nature.Dark; Nature.FreshWater ]
                Never = [ Nature.Sea; Nature.Dry; Nature.Crowds ]
                Troubles =
                  [ { Who = "the farmer with the tall fence"
                      Wants = "to have {thing} cut down at night, with nobody to see how high it grew" }
                    { Who = "the bone thieves"
                      Wants = "to have {person} show them where the wall turns pink" }
                    { Who = "whoever sweeps the third step"
                      Wants = "to talk {person} out of waking the old dear" } ]
                Uses =
                  [ { Place = "skull hall"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "rib road"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "finger farms"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "marrow pits"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "hip mountain"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "back road"
                      Does = [ PlaceUse.Hides; PlaceUse.Shelters ] }
                    { Place = "inside the long bone"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "under the ribs"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } } ]
