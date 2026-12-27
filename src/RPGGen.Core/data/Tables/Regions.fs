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
                Has = [ Nature.Dark; Nature.FreshWater ]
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
                Never = [ Nature.Heat; Nature.Dry ]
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
                Never = [ Nature.Cold ]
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
                Never = [ Nature.Sea; Nature.Crowds ]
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
                      Wants = "to arrest somebody, anybody, for {thing}" }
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
                Never = [ Nature.Heat; Nature.Dry ]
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
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "mushroom-terraces-rented-light"
        Name = "mushroom terraces"
        World = None
        Land =
          "A huge stepped cavern where mushrooms and pale roots are grown on terraces, and the lamps that light the work belong to three families who rent them out by the hour."
        Tone = "Careful and dry. People finish a sentence in the dark if the hour runs out, and nobody thinks it rude."
        Settings = [ Setting.Under; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "lamp house"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "lamp clerk"; "wick cutter"; "oil carrier" ]
                "Lamps stand on shelves to the ceiling, each with painted rings on its glass that show how many hours are paid for."
                "A farmer has rented forty lamps for one night, and says only that there is something she wants to see all at once."
            place
                "white root steps"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "root grower"; "basket maker" ]
                "Roots as long as an arm hang out of the terrace walls, and are picked from the field below."
                "The shoots on the third step have all bent towards the cavern wall, where no lamp has ever stood."
            place
                "halfway market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "string seller"; "broth cook"; "porter" ]
                "Each stall has its own knotted string along the edge, so that buyers can find it by touch and save their light for the walk home."
                "One stall sells green lettuces, and people pay to smell them before they ask where they were grown."
            place
                "great cap beds"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "mushroom picker"; "spore sower" ]
                "Caps as wide as cartwheels grow in rows, and the pickers sit under them when the roof drips."
                "Two brothers have swapped beds at every harvest since they were young, and this year the elder has refused."
            place
                "bat loft"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "dung scraper" ]
                "Bats hang so thick that the roof looks furred, and the dung for every terrace is scraped from the ledges under them."
                "The bats have stopped going out by the great crack, and squeeze through a hole that is only wide enough for one at a time."
            place
                "unlit terrace"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "string layer"; "night picker" ]
                "A whole terrace is farmed without lamps, along strings tied at the height of the hip."
                "The lamp families have offered these farmers free light twice, and been thanked and refused."
            place
                "dripping gutters"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "gutter keeper" ]
                "Clay gutters lead the drip from the roof to every terrace, and small wooden boats carry notes down them."
                "A boat came down last week with a fresh daisy in it, and the gutter keeper has stood it in her best cup."
            place
                "fish oil press"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Below
                [ "presser"; "barrel maker" ]
                "Blind fish are pressed here for lamp oil, and the cats of the yard are all enormous."
                "The presser has been asked to make less oil, and is paid the same for it."
            place
                "coloured fish pools"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                [ "fish feeler" ]
                "Fishers lie on planks with one arm in the water, and feel for the fish as one feels for a dropped spoon."
                "The fish are white in every pool but the last, where they have red fins and swim away from a hand."
            place
                "first terraces"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Narrow old beds climb a slope in the dark, and the lamps built into the walls have no rings on their glass."
                "One bed is wet and newly raked, and a straw hat for the sun hangs on a nail beside it." ]
        BelowShut =
          Some
              "Iron bars stand across the lower steps, with a board on them that says there is no light for hire below."
        Ways =
          [ { Text =
                "The great crack, a zigzag of steps up to a hillside, where people stop at the top until their eyes are used to the day."
              To = None
              Shut = None }
            { Text = "The oil road, a level tunnel wide enough for two donkeys, which leads to the next cavern."
              To = None
              Shut =
                Some "The oil road is stacked with barrels from wall to wall, and a donkey is asleep in front of them." }
            { Text = "The drip stream, by flat boat, lying on one's back where the roof is low."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Collectors for the lamp families, who take back an unpaid lamp wherever they find it."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Rats as big as badgers in the seed stores, which go for the hand that holds the lamp."
              Foe = Some "giant-rat"
              Level = 1 }
            { Text = "A missed step in the dark, on a terrace that is higher than a house."
              Foe = None
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.WinOver; AimKind.FindOut ]
                Has = [ Nature.Dark; Nature.Crowds ]
                Never = [ Nature.Sea ]
                Troubles =
                  [ { Who = "the presser of the oil"
                      Wants = "to show {thing} to the farmers before the lamp families can buy it" }
                    { Who = "the three lamp families"
                      Wants = "to make {person} a partner, which would cost them less than an argument" }
                    { Who = "the farmers of the unlit terrace"
                      Wants = "to teach {person} to work by the strings, and so prove that a stranger can" } ]
                Uses =
                  [ { Place = "lamp house"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "halfway market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "great cap beds"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "bat loft"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "unlit terrace"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "dripping gutters"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "fish oil press"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "coloured fish pools"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "first terraces"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] } ] } }
      { Id = "buried-river-ferries"
        Name = "buried river"
        World = None
        Land =
          "A broad river that runs under the hills for four days' travel, with villages at its landings, and ferries that pay a toll at every chain."
        Tone =
          "Patient and talkative. Everybody has time on a ferry, and a story is told as far as the next landing and no further."
        Settings = [ Setting.Under; Setting.Water ]
        Needs = []
        Places =
          [ place
                "first chain landing"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "toll keeper"; "ferry cook"; "lamp trimmer" ]
                "A chain as thick as a leg lies across the river on floats, and six people walk round a post to lower it for a boat."
                "The toll goes by the weight of the boat, and one small boat is charged each week as if it were full of stone."
            place
                "ferry yard"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "boatbuilder"; "caulker" ]
                "Hulls are built hanging from the roof, and a finished one is let down on ropes straight into the water."
                "The yard is building a ferry that can go either way without turning, and the river has only ever been worked in one direction."
            place
                "echo narrows"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "river pilot" ]
                "Pilots sing all through the narrows, and steer by how the walls answer."
                "One pilot sings an extra verse at the third bend, and a lamp is lit on the bank when she has finished."
            place
                "jar village"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "potter"; "clay digger" ]
                "The houses are huge clay jars that lie on their sides, fired where they stand, with a round door in each lid."
                "The potters have made a jar twice as large as any house, and the four oldest families are being very polite about it."
            place
                "inn between tolls"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "innkeeper"; "card player"; "ferry hand" ]
                "The inn stands on a rock in midstream, and a red line across its dining room shows where one toll ends and the next begins."
                "A guest has slept on the line for a month, half on each side, and both toll keepers send her a bill."
            place
                "sunk barge bend"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "salvage diver" ]
                "Nine barges lie one on another in the bend, and the top one is dry enough to keep chickens on."
                "The diver sells roof tiles from the lowest barge, and has had an order for as many as he can raise."
            place
                "sorted shore"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "gravel digger" ]
                "The river has laid out its stones by size along a mile of shore, from sand at one end to loaves at the other."
                "All the stones as big as a fist have been taken, and the bare stretch has been raked."
            place
                "stair by the falls"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A stair goes down beside a waterfall to a second river, which runs back the other way beneath the first."
                "There is a toll box on the bottom step with a slot in its lid, and the lock has been oiled."
            place
                "dry lock"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Below
                [ "lock keeper" ]
                "A stone lock with room for three ferries stands empty between the two rivers, and the moss on its gates is trimmed like a hedge."
                "The lock keeper has been paid by letter for eleven years, and has never met whoever signs them."
            place
                "unopened landing"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "mason" ]
                "A quay, an inn and a row of houses are built of round stones as big as a fist, and half of them have roofs."
                "The sign of the inn has been painted already, and shows a boat going the wrong way." ]
        BelowShut = Some "The waterfall is running full, and the top half of the stair is behind it."
        Ways =
          [ { Text = "The river's mouth, where the ferries come out into daylight between two vineyards."
              To = None
              Shut = None }
            { Text = "The well lifts, which haul goods and people up to the hill farms in buckets."
              To = None
              Shut = Some "The buckets are all at the top of the wells, and the ropes have been drawn up after them." }
            { Text = "The ledge path along the left bank, with a handrail for most of the way."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Sunk trees below the narrows, some of which stand upright just under the water."
              Foe = None
              Level = 1 }
            { Text = "Robbers who stretch a chain of their own across the river and ask for a second toll."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Pale crayfish as large as calves, under the overhanging banks."
              Foe = Some "giant-crab"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.GetOut; AimKind.FindOut ]
                Has = [ Nature.FreshWater; Nature.Dark ]
                Never = [ Nature.Dry ]
                Troubles =
                  [ { Who = "the toll keeper of the first chain"
                      Wants = "to have {person} pay like everybody else, and not speak of another way through" }
                    { Who = "the guest on the red line"
                      Wants = "to lay {thing} on the line and see which toll keeper reaches for it" }
                    { Who = "the lock keeper"
                      Wants = "to be told by {person} whose name is on the letters" } ]
                Uses =
                  [ { Place = "first chain landing"
                      Does = [ PlaceUse.Gathers; PlaceUse.Bars ] }
                    { Place = "ferry yard"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "echo narrows"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "inn between tolls"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "sunk barge bend"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "sorted shore"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "stair by the falls"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "dry lock"
                      Does = [ PlaceUse.Shows; PlaceUse.Shelters ] }
                    { Place = "unopened landing"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "hanging-houses-cave"
        Name = "hanging city"
        World = None
        Land =
          "A city in one enormous cave, with the best houses hung from the roof on chains, and the poor on the floor beneath them, who own whatever falls."
        Tone = "Proud above and quick below. Each half knows the other mostly by its voice, and by its rubbish."
        Settings = [ Setting.Under; Setting.City ]
        Needs = []
        Places =
          [ place
                "basket square"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "basket hauler"; "soup seller"; "letter carrier" ]
                "Forty baskets go up and down on ropes all day, and people in passing baskets sell each other bread."
                "One basket comes down every noon with a slice of cake in it, and the haulers have a bet on whom it is for."
            place
                "chandelier row"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "footman"; "window cleaner"; "dancing teacher" ]
                "The houses hang in a line like lanterns, with their front doors in the floor and a net under each doorstep."
                "One house has sunk a little below its neighbours, and its owner now asks only thin people to dinner."
            place
                "windfall market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "umbrella mender"; "button seller"; "crockery gluer" ]
                "Every stall has a stout roof, for spoons, slippers and once a bath have come down among the customers."
                "Eleven silver forks with the same crest lie on one stall, and the twelfth came down this morning wrapped in a note."
            place
                "chain works"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "chain smith"; "tallow boiler" ]
                "New chain is tested by hanging the foreman's desk from it, with the foreman at it."
                "The works has been paid to make one chain a yard too short, and has asked to have that in writing."
            place
                "drip quarter"
                PlaceKind.Town
                Terrain.Rough
                false
                false
                Part.Here
                [ "gutter mender"; "picker" ]
                "Water falls from the roof in the same places all day, and each crooked house is built in the gap between two drips."
                "The drip in one yard has turned warm and soapy, and the neighbours have started to wash there in turns."
            place
                "upside down mansion"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A great house stands on its chimneys where it landed, and people climb in by a cellar window at the top."
                "The family that once lived in it still sends a servant down each week to dust the ceilings."
            place
                "bolt walk"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "chain greaser" ]
                "A plank path runs over the tops of the houses, past bolts as thick as barrels, each with a tag that says who hangs from it."
                "The tag of the smallest house has been turned over, and says that it would like to be let down gently."
            place
                "counterweight pits"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "weight keeper" ]
                "Blocks of stone as big as sheds hang in deep pits, and sink a little whenever somebody rich goes out."
                "The keeper was paid to change a single weight for a much heavier one, and to paint it so that it looks the same."
            place
                "laundry pools"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Below
                [ "laundress"; "soap boiler" ]
                "Sheets from the roof houses are washed in warm pools, and wrung by two people who walk away from each other."
                "The laundress keeps finding chain grease on the cuffs of a very fine shirt."
            place
                "street under the rubble"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Beneath three layers of broken plates lies a wide paved street, with a carved stone tree before each door."
                "The crest over the largest door belongs to a family that says it has always lived on the roof." ]
        BelowShut =
          Some
              "The great weights have sunk across the mouth of the pits, and the keeper says that they will rise when the roof comes home from the ball."
        Ways =
          [ { Text = "The long ramp to the surface, which takes a wagon half a day and has an inn at each turn."
              To = None
              Shut = None }
            { Text = "The roof gate, a shaft from the best street straight up to a hilltop, for those on a list."
              To = None
              Shut = Some "A brass lid closes the shaft, and a porter sits under it with the list on his knees." }
            { Text = "The drain stream, on foot and bent over, out to a river bank."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Whatever falls, which on a feast day is mostly bottles."
              Foe = None
              Level = 1 }
            { Text = "Gangs of pickers who claim anything that lands in their street, visitors too."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Rats in the rubble that wait under the kitchens, and have grown to fit the scraps."
              Foe = Some "giant-rat"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.WinOver; AimKind.StopThing ]
                Has = [ Nature.Dark; Nature.Heights; Nature.Crowds ]
                Never = [ Nature.Sea; Nature.Empty ]
                Troubles =
                  [ { Who = "the owner of the sunken house"
                      Wants = "to have {thing} carried off by somebody whom the neighbours will not notice" }
                    { Who = "the foreman of the chain works"
                      Wants = "to ask {person} whom the short chain is meant for, and only then to deliver it" }
                    { Who = "the pickers of the drip quarter"
                      Wants = "to have the law of the floor kept, by which {thing} belongs to the street where it fell" } ]
                Uses =
                  [ { Place = "basket square"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "chandelier row"
                      Does = [ PlaceUse.Betrays; PlaceUse.Shows ] }
                    { Place = "windfall market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "chain works"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "drip quarter"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "upside down mansion"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "bolt walk"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "counterweight pits"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "street under the rubble"
                      Does = [ PlaceUse.Hides ] } ] } }
      { Id = "bath-villages-over-the-forges"
        Name = "warm mountain"
        World = None
        Land =
          "A mountain with fire deep inside it, where the upper villages live by their warm bath caves, and smiths in the caves beneath work with the same heat."
        Tone =
          "Slow and pink in the face. Bathers and smiths blame each other for every cool morning, and often marry each other."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = []
        Places =
          [ place
                "robe village"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "robe keeper"; "back scrubber"; "soup cook" ]
                "Visitors hand in their clothes at the first house and wear the same grey robe all week, so that a duke and a drover look alike."
                "A smith's leather apron was handed in this week, with eleven gold buttons sewn inside the hem."
            place
                "black sand terrace"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "sand raker"; "hat lender" ]
                "People lie buried to the neck in hot black sand, each with a hat for shade and a straw in a cup."
                "The raker has had to bury guests a hand deeper each month to keep them warm."
            place
                "steam kitchens"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "cook"; "egg boiler"; "string dyer" ]
                "Dinner for four villages is let down into steam holes in nets, and the colour of the string says whose it is."
                "Some nets come up with a better dinner in them than the one that went down."
            place
                "cold bath house"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A bath house with painted ceilings stands empty above the others, with ice in its basins and pine needles on its couches."
                "Its owner comes up each week to air the towels, and has twice refused a good price for the building."
            place
                "cinder slope"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "goat herd" ]
                "The whole slope is grey ash but for one strip of green, as straight as a ruler, where the ground is warm."
                "The green strip has grown longer since last year, and it points at the cold bath house."
            place
                "forge street"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Below
                [ "smith"; "bellows hand"; "nail seller" ]
                "Twelve forges stand along one crack of fire, and each smith has a sliding stone that lets out a fair share of the heat."
                "The smiths have begun to work six at a time instead of twelve, and tell customers that they enjoy the rest."
            place
                "quenching pool"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Below
                [ "temperer"; "water carrier" ]
                "Red iron goes hissing into the pool, and a copper roof catches the steam and leads it up to the baths."
                "A doctor in the villages has written to ask what was quenched last month, because her patients have never felt so well."
            place
                "damper hall"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "damper hand" ]
                "Slabs of stone hang on chains over nine tunnels, and each has a picture of the village that it warms."
                "The ninth slab has no picture, and its chain is the only one without rust."
            place
                "slag caves"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "slag tipper" ]
                "The slag of many years has set in black waves, with a hammer and one good boot stuck fast in it."
                "Stepping stones have been pressed into the newest slag while it was soft, all the way to the back wall."
            place
                "fire ledge"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A ledge with an iron rail looks down on a slow red light, and the rail is too warm to lean on."
                "A row of cake tins stands there to cool, with the mark of the steam kitchens on them." ]
        BelowShut = Some "The doors to forge street are too hot to touch, and a wet cloth on the handle is steaming."
        Ways =
          [ { Text = "The visitors' road, which zigzags down to the plain and is strewn with cinders in winter."
              To = None
              Shut = None }
            { Text = "The ore tunnel, straight through the mountain, with carts in both directions."
              To = None
              Shut =
                Some
                    "A cart has tipped its ore across the mouth of the tunnel, and two crews are discussing whose fault it is." }
            { Text = "The shoulder path over the mountain, on bare rock that is warm underfoot in places."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "A thin crust over hot mud on the cinder slope, which sounds hollow just before it gives."
              Foe = None
              Level = 1 }
            { Text = "Sellers of cures, who bring large friends along to collect the bill."
              Foe = Some "tough"
              Level = 1 }
            { Text = "A bear that has found out about the hot sand and does not like to share it."
              Foe = Some "brown-bear"
              Level = 2 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.StopThing; AimKind.GetThing ]
                Has = [ Nature.Heat; Nature.Heights; Nature.Dark ]
                Never = [ Nature.Sea ]
                Troubles =
                  [ { Who = "the owner of the cold bath house"
                      Wants = "to have {person} as the first guest in the warm pool, where four villages can see it" }
                    { Who = "the youngest of the smiths"
                      Wants = "to finish {thing}, though it takes more heat than one smith's share" }
                    { Who = "the robe keeper"
                      Wants = "to give {thing} back to the right guest without the other guests hearing whose it was" } ]
                Uses =
                  [ { Place = "robe village"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "black sand terrace"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "steam kitchens"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "cold bath house"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "cinder slope"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "forge street"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "damper hall"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] }
                    { Place = "slag caves"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "fire ledge"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] } ] } }
      { Id = "half-tide-cliff-harbour"
        Name = "cliff harbour"
        World = None
        Land =
          "A whole harbour inside a sea cliff, with quays, lanes and taverns lit by lamps, which ships can enter only at half tide."
        Tone =
          "Brisk at half tide and idle in between. What is shouted while the ships come in is forgiven when they are tied up."
        Settings = [ Setting.Under; Setting.Coast ]
        Needs = []
        Places =
          [ place
                "half tide arch"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "harbour pilot" ]
                "White marks on both walls show how much ship will fit, and the rock above them is scarred by those who guessed."
                "There is a long smear of blue paint high on the wall, and the harbour book has no blue ship in it."
            place
                "mast rack quay"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "rigger"; "porter"; "pie seller" ]
                "Ships take down their masts to come in, and leave them in racks along the quay, which looks like a felled wood."
                "One crew has lived on board for two years beside its own mast, and still says that it is only here for a night."
            place
                "chimney meadow"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "shepherd"; "cheese maker" ]
                "Smoke from the harbour kitchens comes up through holes in the turf, and sheep lie round the ones that smell of bread."
                "One hole gives no smoke but a fiddle tune on some evenings, and the shepherd has learned the steps to it."
            place
                "net roof lane"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "net maker"; "sail painter" ]
                "Drying nets are hung across the whole lane, and the lamps sit in them like a catch."
                "The sail painter has an order for one sail in the exact grey of the cliff, and has been sent a stone to match."
            place
                "slate tavern"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "tavern keeper"; "fiddler"; "ship's clerk" ]
                "The tavern is a cave where every word comes back, so people who are bargaining write on slates."
                "A customer who drinks nothing offers each night to wipe the slates, and reads them first."
            place
                "stone dock"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "shipwright" ]
                "A blue ship stands on blocks in a dry dock, with her upper deck sawn off and stacked beside her."
                "The shipwright is paid to make her a little lower every year, and has reached the captain's bed."
            place
                "low water steps"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "mussel picker" ]
                "The quay steps go on down below the tide line, past a row of doors with mussels on them."
                "One door has been scraped clean, and it has new brass hinges."
            place
                "ballast hall"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "stone sorter"; "barrow hand" ]
                "Ships tip out their ballast here, and stones from forty coasts lie sorted by colour in bins."
                "A ship that says it has come from the far side of the sea has tipped out stones from this same cliff."
            place
                "sweet water cave"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "water seller" ]
                "Rain takes a year to drip down through the cliff, and is sold in barrels marked with the season in which it fell."
                "The barrel from one summer is not for sale, and the water seller drinks a single cup of it on her birthday."
            place
                "pool behind the weed"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                []
                "Behind a curtain of weed lies another pool, with room for one low ship and iron rings in the wall."
                "A grey sail has been hung across the pool, and from a few steps away it looks like rock." ]
        BelowShut =
          Some "The tide stands over the lower steps, and a row of small boats is tied to the rail above them."
        Ways =
          [ { Text = "The arch and the open sea, at half tide, with a pilot who sits in the bow and talks all the way."
              To = None
              Shut = Some "The arch is full of water to its roof, and the ships outside have let down their anchors." }
            { Text = "The lamp stair, six hundred steps up through the cliff to the meadow."
              To = None
              Shut = None }
            { Text =
                "The fish hoist, a cage on a chain that lifts the catch up to the carts, and people too if they do not mind the smell."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "The swell in the arch, which can lift a boat against the roof."
              Foe = None
              Level = 1 }
            { Text = "Dock gangs who untie a stranger's boat and then charge for catching it."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Crabs in the drowned rooms along the lower steps, with shells as wide as tables."
              Foe = Some "giant-crab"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetOut; AimKind.FindSomebody; AimKind.GetThing ]
                Has = [ Nature.Sea; Nature.Dark ]
                Never = [ Nature.Dry ]
                Troubles =
                  [ { Who = "the harbour pilots"
                      Wants = "to learn who brought {person} in, since none of them was paid for it" }
                    { Who = "the shipwright of the stone dock"
                      Wants = "to be asked for once to build a ship up, and to have {thing} for her cabin" }
                    { Who = "the crew without a mast"
                      Wants = "to have {person} speak for them to the rigger, whom they owe for two years of rack rent" } ]
                Uses =
                  [ { Place = "half tide arch"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "mast rack quay"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "chimney meadow"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "net roof lane"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "slate tavern"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "stone dock"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] }
                    { Place = "low water steps"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "ballast hall"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "pool behind the weed"
                      Does = [ PlaceUse.Hides ] } ] } }
      { Id = "ice-trade-blue-tunnels"
        Name = "ice cutters' glacier"
        World = None
        Land =
          "Blue tunnels under a wide glacier, where ice is cut in blocks for warm cities, and meltwater shuts old passages and opens new ones every year."
        Tone =
          "Low voiced, because a shout can bring the roof down. Jokes are told with the hands, and a good one is passed on along the whole tunnel."
        Settings = [ Setting.Under; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "straw sheds"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "sledge driver"; "straw seller"; "ice buyer" ]
                "Blocks of ice lie packed in straw under turf roofs, each with its cutter's mark, and one or two with a fish inside."
                "One buyer pays double for blocks that have something frozen in them, and does not ask what it is."
            place
                "glass map hut"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "map maker"; "tunnel guide" ]
                "The tunnels are drawn on sheets of glass, one for each year, and hung in a row so that one can look through them all."
                "Every tunnel wanders from sheet to sheet but one, which has not moved by the width of a pen."
            place
                "boulder farm"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "barley grower"; "wall builder" ]
                "Barley grows between boulders that the ice has pushed there, and each spring there are more boulders and less barley."
                "A worn doorstep came out of the ice among the stones, and the farmer has laid it before his own door."
            place
                "ladder crossings"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "ladder tester" ]
                "Ladders tied end to end lie across the cracks in the ice, with a red rag on each one that has been tested."
                "There is a red rag on a ladder that leads only to a blank wall of ice, and the tester says that he did his duty."
            place
                "green melt lake"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "lake watcher" ]
                "A lake as green as a bottle lies on top of the glacier, and some summers it drains away in an hour with a noise like carts."
                "The lake watcher keeps a boat there, and has been heard to say good morning down through the ice."
            place
                "sawyers' hall"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "ice sawyer"; "candle seller" ]
                "The sawyers cut steps, then shelves, then the walls themselves, so the hall is larger after every order."
                "They leave one clear pillar standing, though each of them has been offered a year's pay for it."
            place
                "round drain"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A stream has melted a pipe through the ice, so round and smooth that empty sledges are sent down it."
                "Curls of planed wood come floating down with the water."
            place
                "cutters' larder"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "larder keeper"; "cheese porter" ]
                "Sheep, cheeses and one tall wedding cake stand in niches in the ice, each with a date and an owner."
                "The cake is eight years old, and the two who ordered it still come to look at it, on different days."
            place
                "last year's tunnel"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "lamp gatherer" ]
                "The roof has come down to the height of a table, and the lamps that hung from it are pressed flat in the ice."
                "Someone has cut a new way in at the far end, just wide enough for a plank."
            place
                "house in the ice"
                PlaceKind.Building
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A timber house stands upright in a hollow of the glacier, which has carried it down the mountain with its shutters on."
                "Its stone doorstep is gone, and a new one has been made for it out of pale wood." ]
        BelowShut = Some "Meltwater is pouring out of the mouth of the tunnel, as high as a saddle."
        Ways =
          [ { Text = "The ice road, smooth and all downhill, where the loaded sledges go in the cool of the night."
              To = None
              Shut = None }
            { Text = "The block boats on the river below the glacier, which go to the warm cities."
              To = None
              Shut =
                Some "Broken ice fills the river from bank to bank, and the boats have been pulled up on the grass." }
            { Text = "The ridge path, over bare rock, to sheep country."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Old ice in mild weather, which drips faster before it falls."
              Foe = None
              Level = 1 }
            { Text = "Grey wolves that follow the sledges down for the meat packed among the ice."
              Foe = Some "wolf"
              Level = 1 }
            { Text = "A white bear that knows the way to the larder and has a grown cub to feed."
              Foe = Some "polar-bear"
              Level = 3 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.GetOut; AimKind.FindOut ]
                Has = [ Nature.Cold; Nature.Dark; Nature.FreshWater ]
                Never = [ Nature.Heat ]
                Troubles =
                  [ { Who = "the map maker"
                      Wants = "to have {person} walk the tunnel that never moves, and say what is at its end" }
                    { Who = "the buyer of odd blocks"
                      Wants = "to have {thing} sawn out whole, with the ice still round it" }
                    { Who = "the two who own the cake"
                      Wants = "to hear from {person} what the other one says about it" } ]
                Uses =
                  [ { Place = "straw sheds"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "glass map hut"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "ladder crossings"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "green melt lake"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "sawyers' hall"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "round drain"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "cutters' larder"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "last year's tunnel"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "house in the ice"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "raft-town-on-the-kelp"
        Name = "raft town"
        World = None
        Land =
          "A town of rafts moored over wide fields of kelp, where each street is tied to the next, and can be untied if its people agree to it."
        Tone = "Easy and loud, up to a point. Quarrels are settled by how far apart two houses are moored."
        Settings = [ Setting.Coast ]
        Needs = []
        Places =
          [ place
                "knot square"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "knot inspector"; "rope seller"; "fish frier" ]
                "Eight streets are tied to one great raft, each with a knot of its own, which is also the sign on its doors."
                "Each street has a board on the great raft that says when it last paid for the anchor chain, and all eight give the same year."
            place
                "kelp barns"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "kelp drier"; "soap boiler" ]
                "Kelp hangs in long brown curtains to dry, and rattles like leather when anybody walks through it."
                "The drier has bought back all the bales of last month's sale, and is cutting them open one by one."
            place
                "long line market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "stallholder"; "line hand"; "rowing boat hirer" ]
                "The market raft is let out on a long line with the ebb, and shoppers who talk too long go home by rowing boat."
                "On the day when the council measures how low each street sits in the water, the market is full of people carrying their own stoves."
            place
                "kelp fields"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "kelp cutter" ]
                "The kelp stands so thick that the cutters walk on it with boards tied to their feet."
                "Two streets have paid the cutters to leave the kelp under their houses alone, and say that it holds them as well as any chain."
            place
                "quarrel moorings"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "ferry rower"; "letter writer" ]
                "Houses whose owners have fallen out with their neighbours ride alone, each at the end of a long rope."
                "Two of the owners moved out here to get away from each other, and share a teapot that travels by a string between them."
            place
                "cast off street"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "Twelve empty houses float in a row at the edge of the kelp, with weed on their steps and gulls' nests in their sinks."
                "A bill for the row's share of the anchor chain is nailed to the end house, and all eight streets say that the row is not theirs."
            place
                "surf stage"
                PlaceKind.Road
                Terrain.Open
                true
                false
                Part.Here
                [ "carter"; "barrel roller" ]
                "Carts back down into the surf to be loaded, and the horses wear plaited kelp against the flies."
                "The carter has brought a new chain, link by link, and every street says that it was ordered by another."
            place
                "keel cellars"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "cellar keeper"; "cheese seller" ]
                "Tarred rooms hang under the rafts, each with one thick window, and fish look in at the cheeses."
                "The people of one street keep their anvils, stoves and largest cheeses in cellars under their neighbours, and pay a good rent for it."
            place
                "anchor shaft"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "chain keeper" ]
                "A ladder goes down inside a tarred wooden shaft, through the water, to the rock that holds the whole town."
                "The chain keeper has been told by the council to talk about the weather if anybody asks about the chain."
            place
                "ring caves"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "There is air in the caves under the anchor rock, and eight iron rings as big as doorways are set in the walls."
                "Beside the most worn ring is the name of the street that must mend it, and the name has been chiselled out and changed twice." ]
        BelowShut = Some "The hatch of the shaft is tied down by eight ropes, in the knots of all eight streets."
        Ways =
          [ { Text = "The surf stage, a mile off by rowing boat, and the cart road behind it."
              To = None
              Shut = None }
            { Text = "The kelp boats, which call at every town on the coast and are smelled before they are seen."
              To = None
              Shut = None }
            { Text = "The open sea, for any raft whose owner unties it."
              To = None
              Shut = Some "The kelp has grown thick across the way out, and gulls are walking about on it." } ]
        Dangers =
          [ { Text = "Loose kelp, which winds round a swimmer's legs."
              Foe = None
              Level = 1 }
            { Text = "House thieves, who tow a raft away while its owner is out at supper."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "A shark that follows the kitchen boat and has learned the sound of its bell."
              Foe = Some "hunter-shark"
              Level = 3 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.WinOver; AimKind.GetThing ]
                Has = [ Nature.Sea; Nature.Crowds ]
                Never = [ Nature.Heights; Nature.Dry ]
                Troubles =
                  [ { Who = "the street that sits highest in the water"
                      Wants = "to keep {thing} out of sight until the council has finished measuring" }
                    { Who = "the kelp drier"
                      Wants = "to find {thing}, which went into a bale by mistake, and never have to tell the buyers" }
                    { Who = "the chain keeper"
                      Wants = "to have {person} ask about the chain aloud, at a meeting where the council must answer" } ]
                Uses =
                  [ { Place = "knot square"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "kelp barns"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "long line market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "kelp fields"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "quarrel moorings"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "cast off street"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "keel cellars"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "anchor shaft"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "ring caves"
                      Does = [ PlaceUse.Hides ] } ] } }
      { Id = "nine-islands-one-mail-boat"
        Name = "mail islands"
        World = None
        Land =
          "A chain of nine small, cold islands, too far apart to shout across, which share one mail boat, one doctor and one bread oven."
        Tone = "Kind, nosy and short of firewood. A letter belongs to one person, and its news to everybody."
        Settings = [ Setting.Coast; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "mail landing"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "postmaster"; "boat hand"; "knitter" ]
                "The mail boat flies one flag for letters, one for salt and one for visiting relatives, and people come down according to the flag."
                "A parcel has been round all the islands four times, because everybody who gets it writes a new address on it."
            place
                "doctor's rock"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "doctor"; "coal boy" ]
                "The doctor hangs out a red blanket when she is at home, and patients row over with a bucket of coal as her fee."
                "She has begun to take driftwood instead of coal, and says that she has her reasons to be tired of coal."
            place
                "seal beach"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "seal watcher" ]
                "Hundreds of seals lie on the shingle, and leave one straight path clear from the water to the grass."
                "The path is as wide as a wheelbarrow, and the seals shuffle aside when they hear a squeaking wheel."
            place
                "bread oven house"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "baker"; "driftwood gatherer"; "egg seller" ]
                "The oven is fired once a week for all the islands, and each family's loaf has a shape of its own."
                "Every week somebody bakes a loaf in the shape of a key, which was the sign of a family that rowed away years ago."
            place
                "horsehair rope cliff"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "egg gatherer" ]
                "Egg gatherers go down the cliff on ropes of plaited horsehair, which are left to daughters in wills."
                "The best rope was left to a woman on another island, who has hung it in her parlour and never let it down a cliff."
            place
                "small fields island"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "sheep farmer"; "wall mender" ]
                "Stone walls divide the whole island into fields no larger than a room, because nobody knew what else to do with the stones."
                "One field has high walls and no gate, and the farmer throws a turnip over it at supper time."
            place
                "roofless green"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "Six houses without roofs stand round a green, and each has a stone by the door with the day on which the family left."
                "One house has its roof back, held down with new rope, and a stone by the door with no day on it yet."
            place
                "winter fish cave"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "fish salter"; "cook" ]
                "Split fish hang in a cave with a wind of its own, until they are so hard that people mend chairs with them."
                "Each island has its own row of hooks, and a tenth row has been put up in the corner."
            place
                "beach coal mine"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "coal digger" ]
                "A seam of coal comes out at the foot of a cliff, and the diggers go in at low water with their kettles."
                "The diggers have broken through into another tunnel, which is swept, and have agreed to call it a draught."
            place
                "tunnel under the sound"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A low tunnel runs under the sea from one island to the next, with a stone bench at the halfway mark."
                "A wheelbarrow is parked by the bench, and its wheel could do with a drop of oil." ]
        BelowShut = Some "The sea is in at the foot of the cliff, and the diggers' hats hang in a row above it."
        Ways =
          [ { Text = "The mail boat, which goes round the chain and then to the mainland, and has four seats to sell."
              To = None
              Shut =
                Some "The mail boat lies on the grass, with half of her bottom painted and the brush left in the pot." }
            { Text = "Fishing boats from the mainland, which put in for water and gossip."
              To = None
              Shut = None }
            { Text = "A rowing boat from island to island, with the longest gap left for the end."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Short, steep seas in the gaps, where two tides meet."
              Foe = None
              Level = 1 }
            { Text = "Sheep thieves in fast boats, who land while everybody is out on the cliffs."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Farm dogs that were left on the green, and have gone back to living as a pack."
              Foe = Some "mastiff"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.WinOver; AimKind.FindOut ]
                Has = [ Nature.Cold; Nature.Sea; Nature.Empty ]
                Never = [ Nature.Crowds; Nature.Heat ]
                Troubles =
                  [ { Who = "the postmaster"
                      Wants = "to hand {thing} over in person, because he has opened it and wants to say sorry" }
                    { Who = "the family with the one roof"
                      Wants = "to stay where they are, if {person} will tell the mainland that the island is empty" }
                    { Who = "the woman who was left the rope"
                      Wants = "to hear from {person} what the old egg gatherer owed her" } ]
                Uses =
                  [ { Place = "mail landing"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "doctor's rock"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "seal beach"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "bread oven house"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shows ] }
                    { Place = "horsehair rope cliff"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "roofless green"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "winter fish cave"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "beach coal mine"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "tunnel under the sound"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] } ] } }
      { Id = "ship-breakers-port"
        Name = "breakers' port"
        World = None
        Land =
          "A port where old ships are run up on the mud and taken apart, and whole streets are built from their hulls, decks and doors."
        Tone =
          "Practical and sentimental. People weep for a ship as she comes in, and will sell you her stairs in the same week."
        Settings = [ Setting.Coast; Setting.City ]
        Needs = []
        Places =
          [ place
                "breaking beach"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "breaker"; "ox driver" ]
                "Ships lie with their bows to the town, in every state from whole to ribs, and oxen walk round a winch to pull the planks free."
                "Planks with a small ring burnt into them are set apart from the rest, and sold for three times the price."
            place
                "upturned street"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "caulker"; "landlady"; "stove fitter" ]
                "The houses are hulls turned over, so every attic is a keel and no picture hangs flat on the wall."
                "Two neighbours have found that their houses are the front and the back of the same ship, and have begun to share their meals."
            place
                "nail market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "nail straightener"; "auctioneer"; "tea seller" ]
                "Old nails are straightened by the thousand, and sold in heaps by their length and by how far they have sailed."
                "An old branding iron in the shape of a ring lies among the nails, and three timber dealers are bidding for it."
            place
                "captains' lodging"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "lodging keeper"; "retired captain"; "cook" ]
                "Captains who came to see their last ship broken have stayed on, and stand watches in the dining room."
                "One captain laughed out loud at the costly ringed beams in the dining room, and has been asked to eat in the kitchen since."
            place
                "court in the hold"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "judge"; "clerk"; "usher" ]
                "The court sits in the hold of a grain ship, and the accused stands where the cargo did."
                "The clerk has sent abroad for the ship's papers, because a case depends on which country the court is in."
            place
                "copper yard"
                PlaceKind.Building
                Terrain.Open
                false
                false
                Part.Here
                [ "copper melter"; "gatekeeper" ]
                "Green copper from the bottoms of ships is rolled up like carpet, and stacked behind a fence with spikes."
                "Some of the sheets have a shipyard's notes on its marks hammered into the inner side, and the melter puts those under her bed."
            place
                "mast thicket"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "spar seller" ]
                "Old masts are stood upright in the mud until they sell, so close together that one has to go through sideways."
                "The three soundest masts have stood here for years because there is no ring on them, and the seller knocks on them for anybody who will listen."
            place
                "bilge lanes"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "pitch boiler" ]
                "The oldest street is a line of buried hulls, joined end to end, and one walks along it by stepping over the ribs."
                "The hulls with a ring on every plank are the only ones that sag, and they have been propped up from the inside."
            place
                "long pump cellar"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "pump hand"; "leather cutter" ]
                "Ships' pumps of every age stand in one long cellar to keep the town dry, and the crews race each other."
                "The pumps work hardest under the newest street, which was built of the dearest wood in the port."
            place
                "greased slip"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The first ships were hauled up this sloping tunnel, and its greased timbers still run from under the town down to the sea."
                "A heap of planks from those days lies at the bottom, thrown away unused, and each of them has the ring." ]
        BelowShut = Some "A prop has slipped in the lanes, and the hatch is shut with a barrel of pitch standing on it."
        Ways =
          [ { Text = "The timber road inland, worn into two deep grooves by the wagons."
              To = None
              Shut = None }
            { Text = "The towing boats, which bring old ships in and go out again with nothing behind them."
              To = None
              Shut = None }
            { Text = "The board path along the mud, to the fishing villages."
              To = None
              Shut = Some "The boards are under water, and a row of gulls shows where the handrail is." } ]
        Dangers =
          [ { Text = "Hulls that have been cut half through and are held up mostly by habit."
              Foe = None
              Level = 1 }
            { Text = "Copper thieves who carry long hooks and work in fours."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Ship's rats that came ashore with every wreck, and have the bilge lanes to themselves at night."
              Foe = Some "giant-rat"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.StopThing; AimKind.FindOut ]
                Has = [ Nature.Sea; Nature.Crowds ]
                Never = [ Nature.Empty ]
                Troubles =
                  [ { Who = "the captain who laughed"
                      Wants = "to tell what the ring once meant to {person}, who has paid for a house full of it" }
                    { Who = "the copper melter"
                      Wants = "to read {thing} to the end, though she is paid to melt it" }
                    { Who = "the clerk of the court"
                      Wants = "to have {person} stand in the stern, where the law of another country might hold" } ]
                Uses =
                  [ { Place = "breaking beach"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "nail market"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "captains' lodging"
                      Does = [ PlaceUse.Gathers; PlaceUse.Shelters ] }
                    { Place = "court in the hold"
                      Does = [ PlaceUse.Shows; PlaceUse.Betrays ] }
                    { Place = "copper yard"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "mast thicket"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "bilge lanes"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "long pump cellar"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "greased slip"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] } ] } }
      { Id = "sandbar-oyster-lagoon"
        Name = "oyster lagoon"
        World = None
        Land =
          "A wide, shallow lagoon with oyster beds and villages on sandbars, where every storm shifts the channels and gives people new neighbours."
        Tone =
          "Cheerful and barefoot. A person may own a boat, a bed of oysters and a set of poles, but would laugh at the idea of owning land."
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = []
        Places =
          [ place
                "pole painters' bar"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "pole setter"; "paint mixer"; "boat hirer" ]
                "The channels are marked with poles in the colour of the family that set them, and the village walls are splashed with all of them."
                "A post by the landing has a notch for every year that the carried village has owed the pole setters a debt, and a taller post has been ordered."
            place
                "shell mound"
                PlaceKind.Height
                Terrain.Open
                true
                false
                Part.Here
                [ "lime burner"; "lookout" ]
                "The shells of all the oysters ever eaten here have made the only hill for miles, with a bench on its top."
                "The lime burner is asked each year to weigh the payment of an old debt, and both sides like him to find it a little short."
            place
                "carried village"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "house mover"; "stew cook" ]
                "The houses have handles, and when the sand goes from under them the neighbours pick them up and walk to the next bar."
                "The village has been carried four times, and each time the same family has ended up beside the landing."
            place
                "oyster nursery"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "oyster farmer"; "tile layer" ]
                "Young oysters are raised in rows on sunken tiles, and the farmer goes along them feeling with his toes."
                "The oysters nearest the sandbar have grown a green blue shell, and the farmer sorts them out before anybody sees."
            place
                "auction barge"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "auctioneer"; "clerk"; "oyster buyer" ]
                "Buyers sit round the barge in their own boats and bid by lifting an oar, so a keen bidder goes round in circles."
                "One basket a year is put up for sale to settle an old debt, and the two villages concerned take turns to spoil the bidding."
            place
                "soft flats"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "bait digger" ]
                "The flats shine like a floor, and people cross them kneeling on a wooden tray and pushing with one foot."
                "The bait digger charges for showing the safe way over, and has never been seen to take the same way twice."
            place
                "red pole channel"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A deep channel with bright red poles winds off between the reeds, and comes back to the place where it began."
                "The pole setters repaint it every year for the carried village, which has not stood on that side of the lagoon for sixty years."
            place
                "stranded customs house"
                PlaceKind.Building
                Terrain.Rough
                false
                false
                Part.Here
                [ "customs officer" ]
                "A customs house stands on its piles in a mile of empty shallows, where the main channel used to run."
                "The officer keeps the paper of an old debt there, and two villages have each asked him not to mend the roof over it."
            place
                "rooms in the shells"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "vinegar maker"; "shell carver" ]
                "Cool rooms have been dug into the mound for storing vinegar, and their walls glitter when a lamp goes by."
                "A cask of wine is kept for the day on which an old debt is paid, and it turned to vinegar before the vinegar maker was born."
            place
                "barge under the sand"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A flat barge lies whole inside the sandbar, and one can walk her deck under a roof of sand and old sails."
                "Her cargo of copper pans has turned the puddles blue, and the notice nailed to her mast says that she is only borrowed." ]
        BelowShut = Some "Sand has slid down over the way in, and two spades are standing in it."
        Ways =
          [ { Text = "The sea gap between two bars, where boats go out with the ebb."
              To = None
              Shut = Some "Waves are breaking right across the gap, and the boats have turned round." }
            { Text = "The reed canal, inland to the market towns, in a boat that a mule pulls."
              To = None
              Shut = None }
            { Text = "The outer bar, on foot, with the sea on one side and the lagoon on the other."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Soft sand, in a place that was a path before the last storm."
              Foe = None
              Level = 1 }
            { Text = "Oyster thieves with long iron rakes, who work in fog and hit out at voices."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Water snakes in the reeds, as long as a boat and quick on warm days."
              Foe = Some "giant-venomous-snake"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.WinOver; AimKind.FindOut ]
                Has = [ Nature.Sea; Nature.FreshWater ]
                Never = [ Nature.Heights ]
                Troubles =
                  [ { Who = "the elders of both villages"
                      Wants = "to have {thing} put back under the sand, and the debt go on as it was" }
                    { Who = "the customs officer"
                      Wants = "to have one real cargo to write down again, and {thing} would do very well" }
                    { Who = "the farmer of the blue oysters"
                      Wants =
                        "to ask {person} what lies near the blue row, and be answered before the buyers notice the colour" } ]
                Uses =
                  [ { Place = "pole painters' bar"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "shell mound"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "carried village"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "auction barge"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "soft flats"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "red pole channel"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "stranded customs house"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "rooms in the shells"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "barge under the sand"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "stair-villages-of-the-inlet"
        Name = "inlet villages"
        World = None
        Land =
          "A long arm of the sea runs between rock walls, with villages on the ledges, a stair under each of them and a rowing ferry for a street."
        Tone = "Dry, patient and strong in the leg. Nobody goes down for one thing only."
        Settings = [ Setting.Coast; Setting.Mountain ]
        Needs = []
        Places =
          [ place
                "ferry steps"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "ferry rower"; "basket maker"; "pancake seller" ]
                "Six ferries tie up under a board of hooks, and a passenger hangs up a wooden fish to say which ledge they want."
                "The fish for the empty ledge has been hung up twice this month, and the rowers toss a coin for who must ask about it."
            place
                "goat roof village"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "goat keeper"; "weaver"; "stair sweeper" ]
                "The roofs are grassed and run back into the hill, so goats graze over the bedrooms on long strings."
                "The village has voted against a winch three times, and the one who speaks loudest against it has never used the stair."
            place
                "fish racks"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "rack keeper"; "fish buyer" ]
                "Split fish hang in thousands on frames as high as churches, and knock together when the wind gets up."
                "A buyer from abroad pays double for fish from the north rack, where the same boats hang the same fish."
            place
                "half way bench"
                PlaceKind.Road
                Terrain.Open
                true
                false
                Part.Here
                [ "plaster seller"; "retired porter" ]
                "The longest stair has one level place, with a bench, a shelf of books and a box of plasters for heels."
                "The couple who keep the bench stopped there for a rest eleven years ago, and each gives a different reason for staying."
            place
                "empty ledge"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "roofer" ]
                "Five houses stand on a ledge that lost its stair to a rock fall, and all their doors have fresh paint."
                "A long ladder leans in the gap where the stair was, and its rungs are made of ferry oars."
            place
                "four mill fall"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "miller"; "wheel mender" ]
                "A waterfall drops past four ledges, and each of them has pushed a mill wheel into the edge of it."
                "The lowest miller has plenty of water and no work, because the miller above has begun to grind for nothing."
            place
                "seal rocks"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "harbour pilot" ]
                "Flat rocks at the mouth of the inlet are so thick with seals that they look cobbled until one sneezes."
                "The pilot keeps a chair out there, and spends his days off in it with a notebook."
            place
                "boat hanging cave"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "boat builder"; "chain greaser" ]
                "Boats that need no work hang from the roof of this cave on chains, each with its owner's best shoes inside."
                "Two boats have swapped names since they were last hung up, and both owners say that it suits them."
            place
                "fish barrel tunnel"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "barrel roller" ]
                "A tunnel runs through the mountain to the next inlet, with a gutter worn down the middle by dripping barrels."
                "The people at the other end have bricked it up, and left a letter box in the wall."
            place
                "lead weight store"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "lead caster" ]
                "Lead weights from old fishing lines are stacked here by the ton, each stamped with the mark of a boat."
                "The fish buyer from abroad asked to be shown this room before the racks, and brought her own scales." ]
        BelowShut = Some "The way in is a cleft at the water line, and the swell is breaking white in it."
        Ways =
          [ { Text = "The rowing ferry to the mouth of the inlet, where big ships lie off and wait for fish."
              To = None
              Shut = None }
            { Text = "The longest stair to the tops, and a cart track over the moor from there."
              To = None
              Shut = Some "A rock as big as a house sits on the stair, and masons are eating their lunch against it." }
            { Text = "The fish barrel tunnel to the next inlet, for anybody who can settle matters at the far end."
              To = None
              Shut = Some "A brick wall fills the tunnel, with a letter box in the middle of it." } ]
        Dangers =
          [ { Text = "Stones that frost has loosened over the stairs."
              Foe = None
              Level = 1 }
            { Text = "Boat strippers who take whatever has been tied up with only one knot."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "An octopus as wide as a door in the flooded dip of the tunnel."
              Foe = Some "giant-octopus"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.WinOver ]
                Has = [ Nature.Sea; Nature.Heights; Nature.Cold ]
                Never = [ Nature.Dry ]
                Troubles =
                  [ { Who = "the lowest miller"
                      Wants = "to learn what {person} gave the miller above for a year of free grinding" }
                    { Who = "the ferry rowers"
                      Wants = "to hear from {person}, face to face, what there is to visit on an empty ledge" }
                    { Who = "the fish buyer from abroad"
                      Wants = "to get {thing} down to her ship as if it were one more bundle of fish" } ]
                Uses =
                  [ { Place = "ferry steps"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "goat roof village"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "half way bench"
                      Does = [ PlaceUse.Shows; PlaceUse.Shelters ] }
                    { Place = "empty ledge"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "four mill fall"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "seal rocks"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "boat hanging cave"
                      Does = [ PlaceUse.Shelters; PlaceUse.Hides ] }
                    { Place = "fish barrel tunnel"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "lead weight store"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "spice-island-of-boiling-springs"
        Name = "spice island"
        World = None
        Land =
          "A hot round island has a smoking hill in the middle, spice gardens up its sides, and springs that boil hard enough to cook a supper."
        Tone = "Slow at noon, loud in the evening and never short of food. Every quarrel ends in a kitchen."
        Settings = [ Setting.Coast; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "spice wharf"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "spice grader"; "porter"; "juice seller" ]
                "Graders walk along the sacks with their eyes shut, and call out the garden, the week and sometimes the picker."
                "The best grader sniffed one sack of turmeric, went red, and passed it without calling out a garden."
            place
                "clove gardens"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "clove picker"; "ladder carrier" ]
                "Pickers work on three legged ladders and sing all day, so that the owner knows that their mouths are empty."
                "The owner has sold next year's cloves and the year after's, and has started to give away her furniture."
            place
                "kitchen springs"
                PlaceKind.Water
                Terrain.Open
                true
                true
                Part.Here
                [ "cook"; "string bag maker"; "laundress" ]
                "Cooks lower rice, crabs and whole puddings into the boiling springs, in string bags of their own colours."
                "The cooks have given the best spring to a newcomer, who boils nothing in it but bed sheets."
            place
                "vanilla house"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "vanilla curer"; "box maker" ]
                "Vanilla pods are laid out in the sun on blankets and put to bed in boxes, and the curer tucks them in."
                "The curer is teaching all that she knows to her rival's son, and the rival sends her a duck every week."
            place
                "cinder top"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "smoke watcher" ]
                "The hill ends in black grit that slides back two steps for every three, with warm stones that people take home for their beds."
                "The smoke watcher sends down a report each day, and the last one was a recipe for soup."
            place
                "garden run wild"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "pepper seller"; "hedge guard" ]
                "A garden left alone for thirty years has climbed into the trees, and pepper hangs there as thick as curtains."
                "The heirs pay a guard to keep everybody out, and he has the best pepper stall on the wharf."
            place
                "black sand bay"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "salt boiler"; "canoe maker" ]
                "The sand is black, and so hot by noon that dogs cross it at a gallop."
                "Shallow pits have been dug above the tide line and lined with leaves, each just long enough for a sack."
            place
                "bakers' cracks"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "baker"; "tray carrier" ]
                "Bakers slide their trays into hot cracks in the rock, and each crack has its own loaf, from pale to black."
                "One crack now bakes a tray in half the time, and two bakers have fallen out over whether to tell the smoke watcher."
            place
                "old lava pipe"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "rope maker" ]
                "A round tunnel as smooth as a drain shows where melted rock ran, with a tide mark at the height of a chest."
                "Yellow dust lies at every narrow place, and the gardens say that it is turmeric and the wharf says that it is sulphur."
            place
                "sulphur room"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "sulphur digger" ]
                "Yellow crystals cover the walls like frost, and stain for good any coat that brushes against them."
                "The price list on the wall is in fresh chalk, though the island gave up the sulphur trade as bad for the pepper." ]
        BelowShut =
          Some "The air at the mouth of the pipe shivers with heat, and a dropped leaf curls up before it lands."
        Ways =
          [ { Text = "The spice boats from the wharf, which smell so good that people queue to join the crew."
              To = None
              Shut = None }
            { Text = "The canoe crossing to the next island, with a flat rock half way for picnics."
              To = None
              Shut = Some "The canoes lie upside down on the grass, with wet tar on every one." }
            { Text = "The shore path to a deep bay, where foreign ships come in for water."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Steam that comes up through new holes in old paths."
              Foe = None
              Level = 1 }
            { Text = "Pepper thieves with long picking hooks, who will use them on people."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "A long green snake in the wild garden, which likes to lie along a branch at head height."
              Foe = Some "giant-venomous-snake"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.GetThing ]
                Has = [ Nature.Heat; Nature.Sea; Nature.Heights ]
                Never = [ Nature.Cold ]
                Troubles =
                  [ { Who = "the best grader"
                      Wants = "to have somebody else smell {thing} before he says aloud where it has been" }
                    { Who = "the heirs of the wild garden"
                      Wants = "to agree on {person} as the one who will divide it between them" }
                    { Who = "the smoke watcher"
                      Wants = "to show {person} from the top what he does not dare to put in a report" } ]
                Uses =
                  [ { Place = "spice wharf"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "kitchen springs"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "vanilla house"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "cinder top"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "garden run wild"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "black sand bay"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "bakers' cracks"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "old lava pipe"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "sulphur room"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "city-of-fields-inside-the-walls"
        Name = "field city"
        World = None
        Land =
          "A great walled city has shrunk to a third of its people, and wheat, orchards and streets of hedges now fill the rest of it."
        Tone = "Proud of its walls and easy with its mud. People give directions by what used to stand there."
        Settings = [ Setting.City; Setting.Farm ]
        Needs = []
        Places =
          [ place
                "plough gate market"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "gate clerk"; "seed seller"; "silk seller" ]
                "Seed stalls and silk stalls stand side by side, with one long boot scraper for the customers of both."
                "The tax is on whatever comes into the city, and the gate clerk has begun to charge turnips that grew inside it."
            place
                "council barn"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "councillor"; "hay carter"; "usher" ]
                "Hay is stacked to the painted ceiling of the council hall, and forty councillors meet in the space that is left."
                "The hay is moved before each vote, and the same three members always end up behind it."
            place
                "lamp post orchard"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "pear grower"; "letter carrier" ]
                "Pear trees stand between old street lamps in two straight lines, because they were planted down the middle of a road."
                "The growers still have house numbers, and one of them answers the letters that come for the people who lived there."
            place
                "fountain pasture"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "cow keeper"; "cheese maker" ]
                "Cows drink at a marble fountain with twelve stone horses round it, and have licked the noses off."
                "The fountain runs as well as ever, though the city stopped paying for its water when the cows came."
            place
                "donkey wall"
                PlaceKind.Height
                Terrain.Open
                true
                false
                Part.Here
                [ "wall guard"; "donkey keeper" ]
                "The wall is eight miles long and has fourteen guards, who ride round the top of it on donkeys."
                "The guards asked for fewer miles, and the council sent them a plan with a piece of the wall left off."
            place
                "hedge streets"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "hedge cutter" ]
                "Hedges have grown up where the house walls were, with gaps for the doors, and one of the gaps has a doormat."
                "The hedge cutter was told to clear one street completely, and has asked to see who signed the order."
            place
                "roofless quarter"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "brick cleaner"; "timber buyer" ]
                "Whole streets have been sold for their roof beams, and cherry trees look out of the upstairs windows."
                "The timber buyer now pays for floors too, but only in houses that have a cellar."
            place
                "mushroom cellars"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "mushroom grower"; "barrow pusher" ]
                "Mushrooms grow in old wine racks, one sort to a bay, under houses that are no longer there."
                "One grower pays rent to the farmer who ploughs above her, and he has never asked what it is for."
            place
                "great conduit"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "pipe layer" ]
                "A water channel built for three times as many people runs a hand deep now, between ledges wide enough to walk on."
                "The pipe to the fountain has been patched with a silver tray, beaten flat, with half a coat of arms on it."
            place
                "siege granary"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "granary clerk" ]
                "Pits in the shape of bottles were cut to feed the city through a siege, each with a ladder down to old grey barley."
                "One pit is full to the neck with new wheat, and the farmers all told the council that it was a poor year." ]
        BelowShut = Some "The trapdoor is under a farmer's turnip heap, and the heap is taller than the farmer."
        Ways =
          [ { Text = "The south gate, built for ten carts side by side and used by one at a time."
              To = None
              Shut = None }
            { Text = "The road to the river port, an hour beyond the walls, which the city still calls a suburb."
              To = None
              Shut = None }
            { Text = "A gap in the wall behind the pig sheds, known to every child."
              To = None
              Shut = Some "A sow lies in the gap with a row of piglets, and lets nobody by." } ]
        Dangers =
          [ { Text = "House fronts that lean over the lanes with nothing behind them."
              Foe = None
              Level = 1 }
            { Text = "Beam strippers who take down roofs without asking who is underneath."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Half wild goats in the roofless quarter, which charge at anybody on a stair."
              Foe = Some "goat"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.WinOver ]
                Has = [ Nature.Crowds; Nature.Empty; Nature.FreshWater ]
                Never = [ Nature.Sea ]
                Troubles =
                  [ { Who = "the gate clerk"
                      Wants =
                        "to have {thing} weighed in front of witnesses, because he is tired of being called a thief" }
                    { Who = "the three members behind the hay"
                      Wants =
                        "to have {person} voted onto the council while the other members are looking at the ceiling" }
                    { Who = "the timber buyer"
                      Wants = "to buy the one cellar that has {thing} in it for no more than the price of an empty one" } ]
                Uses =
                  [ { Place = "plough gate market"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "council barn"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "lamp post orchard"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "donkey wall"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "hedge streets"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "roofless quarter"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "mushroom cellars"
                      Does = [ PlaceUse.Shelters; PlaceUse.Betrays ] }
                    { Place = "great conduit"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "siege granary"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "caravan-that-never-left"
        Name = "caravan town"
        World = None
        Land =
          "A caravan stopped to rest at the edge of the dunes a hundred years ago, and the town of tents that grew from it still says that it is leaving."
        Tone = "Cheerful, grand and half packed. It is rude to ask anybody when."
        Settings = [ Setting.City; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "caravan master's awning"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "caravan master"; "crier"; "tea pourer" ]
                "The caravan master reads out the order of march each morning, and everybody cheers and goes to open their shops."
                "The order has been changed for the first time in years, and a soap seller now goes ahead of the water carts."
            place
                "saddle street"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "spice dealer"; "saddler"; "tent mender" ]
                "The shop counters are camel saddles, strapped down and polished, and the customers sit on rolled beds."
                "One shopkeeper has bought a wardrobe, and the rest of the street is getting up a petition."
            place
                "camel lines"
                PlaceKind.Camp
                Terrain.Open
                true
                true
                Part.Here
                [ "camel drover"; "farrier"; "dung seller" ]
                "The camels are descended from the first ones, and most have never carried anything further than from the well."
                "The drover loads thirty of them each evening and walks them in a circle, and the circle is getting wider."
            place
                "carts on bricks"
                PlaceKind.Town
                Terrain.Open
                true
                false
                Part.Here
                [ "wheelwright"; "vine grower" ]
                "The carts of the first families stand on bricks with porches and upstairs rooms, and their wheels hang over the doors."
                "One family has sent its wheels to be mended, and the neighbours have stopped lending it sugar."
            place
                "melon hollow"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "melon grower" ]
                "Melons grow in a dip between two dunes, each behind its own small fence of palm leaf."
                "The grower dries most of the crop and packs it in saddle bags, and says that everybody else has forgotten how."
            place
                "scout's dune"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "scout" ]
                "A ladder laid flat on the sand goes up the tallest dune, to a stool, a flag and a sunshade."
                "The scout is paid to look out for the other half of the caravan, which went ahead to find a better place."
            place
                "first stop"
                PlaceKind.Camp
                Terrain.Rough
                false
                false
                Part.Here
                []
                "A day along the old route is the next camping place, with a ring of stones and firewood stacked for a hundred people."
                "The firewood is fresh, and it is from a tree that does not grow on this side of the dunes."
            place
                "baggage pits"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "baggage clerk"; "mat weaver" ]
                "Whatever was too heavy to unpack lies in pits under mats, with labels for a city at the far end of the road."
                "A wedding dress is aired there every spring by an old woman, who says that she is only minding it."
            place
                "milk holes"
                PlaceKind.Under
                Terrain.Open
                false
                false
                Part.Below
                [ "tiler" ]
                "Under the carpets of the best tents are tiled rooms with baths, which their owners call holes to keep the milk in."
                "A mason visits twice a year with a covered cart, and is introduced to everybody as a cousin."
            place
                "rest house under sand"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A walled rest house lies inside the dune, roofed with palm trunks, with stalls for two hundred camels."
                "The guest book stops on the day that the caravan did, and the last entry says that the road ahead is open." ]
        BelowShut = Some "The hatch is under the caravan master's own carpet, and he is sitting on it with six guests."
        Ways =
          [ { Text = "The north track, with a water jar in the shade at the end of each day."
              To = None
              Shut = None }
            { Text = "The old route east, marked by posts."
              To = None
              Shut = Some "Sand lies over the posts, and only the tip of the first one shows." }
            { Text = "The mail camel, which has room for one passenger at a time and complains about it."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Steep sand that slides and buries a walker to the neck."
              Foe = None
              Level = 1 }
            { Text = "Riders from the dunes who tax every camp, and say that this one owes for a hundred years."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Centipedes as long as a saddle, in any crate that has stood for a while."
              Foe = Some "giant-centipede"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.WinOver; AimKind.GetOut ]
                Has = [ Nature.Dry; Nature.Heat; Nature.Crowds ]
                Never = [ Nature.Sea ]
                Troubles =
                  [ { Who = "the caravan master"
                      Wants =
                        "to hear from {person} how the road ahead really is, and then to be the only one who knows" }
                    { Who = "the family with the mended wheels"
                      Wants = "to trade {thing} for two strong camels and a place near the front" }
                    { Who = "the owners of the tiled baths"
                      Wants = "to give {person} a hot bath, a good bed and no reason at all to talk about the open road" } ]
                Uses =
                  [ { Place = "caravan master's awning"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "camel lines"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "carts on bricks"
                      Does = [ PlaceUse.Shelters ] }
                    { Place = "melon hollow"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "scout's dune"
                      Does = [ PlaceUse.Bars; PlaceUse.Shows ] }
                    { Place = "first stop"
                      Does = [ PlaceUse.Hides; PlaceUse.Shows ] }
                    { Place = "baggage pits"
                      Does = [ PlaceUse.Hides; PlaceUse.Gathers ] }
                    { Place = "milk holes"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "rest house under sand"
                      Does = [ PlaceUse.Guards; PlaceUse.Bars ] } ] } }
      { Id = "city-of-painted-streets"
        Name = "theatre city"
        World = None
        Land =
          "A city that lives by plays and festivals, where whole streets are painted scenery and it takes a knock on the wall to be sure."
        Tone = "Quick, vain and kind to beginners. People rehearse their quarrels, and make them up in costume."
        Settings = [ Setting.City ]
        Needs = []
        Places =
          [ place
                "ticket square"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "ticket seller"; "nut roaster"; "critic" ]
                "Ticket sellers walk along the queue for a rival's play and act out its last scene, badly."
                "One play has been sold out for a year, and the ticket sellers have not managed to learn how it ends."
            place
                "canvas street"
                PlaceKind.Road
                Terrain.Open
                true
                false
                Part.Here
                [ "scene painter"; "frame carpenter" ]
                "Both sides of the street are cloth on frames, with painted shadows that are right only at four in the afternoon."
                "The flower pot in one painted window is real, and the flowers in it have been watered."
            place
                "thunder workshop"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "noise maker"; "tinsmith" ]
                "Thunder is made here with iron balls in long wooden gutters, and rain is sold by the tray."
                "A customer has ordered the noise of a large family at supper, to be played every evening in a private house."
            place
                "giants' shed"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "wicker weaver"; "giant bearer"; "paper paster" ]
                "Festival giants of wicker and paper wait for the next parade, with their heads in a row and their legs on pegs."
                "One giant came home from the last parade heavier than it went out, and its four bearers want more pay."
            place
                "understudies' lodging house"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "landlady"; "understudy"; "voice teacher" ]
                "Forty understudies live here, and whoever cries out in the night is answered with the next line."
                "One lodger has learned the mayor's voice and walk to perfection, and no play in the city has a mayor in it."
            place
                "last year's streets"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                [ "night watchman"; "canvas scraper" ]
                "Used scenery is stacked behind the theatres in layers, so that one walks from a palace through a harbour into a snow field."
                "The watchman says that the painted harbour has one boat more than the painter was paid for."
            place
                "firework yard"
                PlaceKind.Open
                Terrain.Open
                false
                false
                Part.Here
                [ "firework maker"; "powder grinder" ]
                "Low huts stand far apart behind banks of earth, and everybody who works here wears felt slippers."
                "The firework maker has been paid in full for a display over a field that has no road and no seats."
            place
                "under the great stage"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "trap worker"; "rope hand" ]
                "Wheels, lifts and ropes fill the dark under the stage, and six people in slippers can send up a forest."
                "The trap workers have voted not to raise one famous actor any more, and he takes the steps without a word."
            place
                "costume tunnels"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "wardrobe keeper"; "moth catcher" ]
                "Racks of clothes run under nine theatres, kings first and beggars last, and people come out dressed as somebody else."
                "Twelve guards' uniforms go out on hire each month, and come back with real mud on the boots."
            place
                "sea battle stage"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Below
                [ "ship painter" ]
                "A stage made for sea battles lies under the oldest theatre, still full of water, with two small warships at anchor."
                "The city has no money for the pumps, and pays a painter to keep both of the ships looking new." ]
        BelowShut = Some "The trap in the great stage is shut, and forty dancers are stamping on top of it."
        Ways =
          [ { Text = "The players' road, with a stage and a bad inn in every village."
              To = None
              Shut = None }
            { Text = "The scenery wagons, which carry palaces out to other towns and come back with planks."
              To = None
              Shut = None }
            { Text = "The plain gate, next to a much finer one that is painted on the wall."
              To = None
              Shut = Some "The plain gate is blocked by a wooden castle that was built a yard too wide for it." } ]
        Dangers =
          [ { Text = "Sandbags, lamps and lifts, over and under anybody who stands on the wrong mark."
              Foe = None
              Level = 1 }
            { Text = "Applauders for hire, who are also paid to stop other people's plays, with sticks."
              Foe = Some "tough"
              Level = 1 }
            { Text = "Rats by the hundred in the velvet of the costume tunnels."
              Foe = Some "swarm-of-rats"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindSomebody; AimKind.FindOut ]
                Has = [ Nature.Crowds; Nature.Dark ]
                Never = [ Nature.Empty ]
                Troubles =
                  [ { Who = "the writer of the sold out play"
                      Wants = "to have {person} sit through the last act and say honestly whether it is an ending" }
                    { Who = "the lodger who does the mayor"
                      Wants = "to borrow {thing} for one performance, and to put it back where it lives" }
                    { Who = "the firework maker"
                      Wants = "to keep {person} well away from that field without giving away who ordered the display" } ]
                Uses =
                  [ { Place = "ticket square"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "canvas street"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "giants' shed"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "understudies' lodging house"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "last year's streets"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "firework yard"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "under the great stage"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "costume tunnels"
                      Does = [ PlaceUse.Hides; PlaceUse.Bars ] }
                    { Place = "sea battle stage"
                      Does = [ PlaceUse.Guards; PlaceUse.Bars ] } ] } }
      { Id = "cheese-caves-and-herd-lift"
        Name = "cheese country"
        World = None
        Land =
          "High green pastures lie on top of a cliff, with a wooden lift big enough for thirty cows and caves in the rock where cheese is left to ripen."
        Tone = "Calm, broad and fond of sums. A person is trusted once a cow has leaned on them."
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = []
        Places =
          [ place
                "great lift yard"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "lift master"; "hay seller"; "carter" ]
                "Thirty cows ride up the cliff on one wooden floor, while barrels of water go down on the other side to balance them."
                "The lift stops for a moment half way up on every trip, and the lift master takes off his hat."
            place
                "cowbell street"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "bell founder"; "strap maker"; "cheese buyer" ]
                "Cowbells hang in rows by their notes, and a herder rings the whole herd in the shop before adding to it."
                "A customer wants a bell that cannot be heard beyond ten paces, and will not say what sort of animal it is for."
            place
                "horn huts"
                PlaceKind.Camp
                Terrain.Open
                true
                false
                Part.Here
                [ "herder"; "butter maker" ]
                "Herders in huts on far hillsides talk to each other with wooden horns twice as long as a person, mostly about food."
                "One hut answers every call very politely, a little out of tune, in a way that its owner never used to."
            place
                "tasting pastures"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "grass steward"; "milkmaid" ]
                "Each strip of grass has a board that tells what it does to the cheese, from walnut to wet dog."
                "The strip that tastes of wet dog has the best fence of them all, and a new lock on its gate."
            place
                "marmot slope"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "marmot catcher" ]
                "Marmots whistle from a hundred holes, and have dug so much out of the slope that cows go round it."
                "The cave keeper comes up here with a sieve, and goes through the earth that the marmots have thrown out."
            place
                "bull hill"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "bull herd" ]
                "The bulls of nine farms spend the summer on one stony hill, each on a rock of his own."
                "The bulls have stopped fighting and lie in a ring with their heads outwards, and the bull herd has moved his hut away."
            place
                "stuck lift"
                PlaceKind.Ruin
                Terrain.Rough
                false
                false
                Part.Here
                []
                "An older lift hangs half way up the cliff where it jammed, with a hay rack and a milking stool on it."
                "Grass has grown over its floor, and is kept as short as a lawn."
            place
                "ripening caves"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "cave keeper"; "cheese turner" ]
                "Ten thousand wheels of cheese lie on spruce boards, and each is turned, rubbed with salt and spoken to twice a week."
                "The keeper has cleared her coldest shelves of cheese, and tells the turners that the shelves are resting."
            place
                "cheese bank"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "bank clerk"; "plug borer" ]
                "Farmers pay what they owe in wheels of cheese, and a clerk bores a thin plug from each to see if it is honest."
                "The bank has lent money against two hundred wheels from one farm, and the clerk now visits them with a scarf over his nose."
            place
                "blue crack"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "mould scraper" ]
                "A split in the rock breathes cold air over a row of shelves, and whatever is left there turns blue."
                "A boot, a wooden spoon and a love letter have been put there to turn blue, each with a date on it." ]
        BelowShut =
          Some
              "Fresh wax seals the cave doors all the way round, with a notice that one draught would spoil the cheese."
        Ways =
          [ { Text = "The great lift, down to the valley road."
              To = None
              Shut = Some "The lift is at the top with a cow on it that will not get off." }
            { Text = "The ridge path to the next high valley, marked by cheese rinds nailed to posts."
              To = None
              Shut = None }
            { Text =
                "The hay wire, which carries bundles down to a far village, and now and then a person who can hold on."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Cloud that settles on the pasture and hides where it ends."
              Foe = None
              Level = 1 }
            { Text = "Cheese thieves with sledges, and wool tied over their boots."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Wolves that have learned which bells belong to calves."
              Foe = Some "wolf"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.FindSomebody ]
                Has = [ Nature.Heights; Nature.Cold ]
                Never = [ Nature.Sea ]
                Troubles =
                  [ { Who = "the lift master"
                      Wants = "to pass {thing} across to the stuck lift without his passengers asking who is there" }
                    { Who = "the clerk of the cheese bank"
                      Wants =
                        "to put {person} in charge of the two hundred wheels, and to go on a long visit to his aunt" }
                    { Who = "the bull herd"
                      Wants = "to get back {thing}, which he dropped in the place where the bulls now lie" } ]
                Uses =
                  [ { Place = "great lift yard"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "cowbell street"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "horn huts"
                      Does = [ PlaceUse.Shelters; PlaceUse.Shows ] }
                    { Place = "marmot slope"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "bull hill"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "stuck lift"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "ripening caves"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "cheese bank"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "blue crack"
                      Does = [ PlaceUse.Bars; PlaceUse.Guards ] } ] } }
      { Id = "berry-bogs-of-the-one-sluice"
        Name = "berry bogs"
        World = None
        Land =
          "Flat red bogs are flooded field by field to float the berries off, and one great sluice decides whose turn it is to be under water."
        Tone = "Wet footed and polite, with long memories. Thanks and grudges are both paid in jam."
        Settings = [ Setting.Farm; Setting.Water ]
        Needs = []
        Places =
          [ place
                "sluice green"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "sluice keeper"; "boot seller"; "jam taster" ]
                "The great sluice has a wheel with room for four people, and a bench on each side for the farms that are for and against."
                "The keeper listens to both benches with great care, and lately she has turned the wheel before they sit down."
            place
                "jam sheds"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "jam boiler"; "jar washer"; "wasp catcher" ]
                "Copper pans wide enough to bath in stand over the fires, and the boilers stir them with oars."
                "One shed has boiled no jam this season, and does well out of a dark red ink."
            place
                "house of turns"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "water clerk"; "map painter" ]
                "One wall is a painted map of all the fields, with a cork boat hung on whichever of them is flooded."
                "The book of turns is in the clerk's bad writing from end to end, but for one beautiful page."
            place
                "floating harvest"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "berry picker"; "punt hand" ]
                "Pickers in high boots walk through a field that looks like a red carpet, and pull it to the bank with a rope of planks."
                "The pickers have asked for gloves to work the east fields, though a berry picker is proud of red hands."
            place
                "onion farm"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "onion farmer"; "string maker" ]
                "One farm in the middle of the bogs has never been flooded, and grows onions in rows like ruled lines."
                "The farmer pays for his turn at the water every year, and asks each time to be passed over."
            place
                "duckboard mile"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "plank mender" ]
                "A path of single planks crosses the deep bog, and two people who meet on it must agree who walks backwards."
                "A side path leads to a field that has never grown a berry, and its planks wear out faster than those of the main one."
            place
                "field left under"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "eel fisher" ]
                "One field was never drained again, and water lilies grow round a gate that still opens and shuts with the ripples."
                "The family that farmed it left with four new carts, straight after the worst harvest of their lives."
            place
                "jar cellar"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "jar keeper"; "notary" ]
                "Jam from eighty harvests stands on brick shelves, bright red at one end and nearly black at the other."
                "Farms keep their bargains on paper under the lids, and one jar from long ago has a new cloth cover."
            place
                "berry pipes"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "drain digger" ]
                "Brick pipes as high as a door lead off under the bogs, each with a painted berry to show whose field it feeds."
                "One pipe has an onion painted on it, and a flap that is bolted on the farm's side."
            place
                "oak sluice chamber"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "An older sluice of black oak stands beneath the great one, with a fish carved on the post where the water ought to reach."
                "The turns of all the farms are cut in its beam, in an order that would surprise most of the people upstairs." ]
        BelowShut = Some "The hatch lies under a yard of red water, with berries turning slowly over it."
        Ways =
          [ { Text = "The jam road to the market towns, on a bank between two floods."
              To = None
              Shut = None }
            { Text = "Berry barges down the main drain, for anybody who does not mind pink trousers."
              To = None
              Shut = Some "The drain has been let down, and the barges sit in a row on the mud." }
            { Text = "The duckboards north, to dry heath and sheep."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Moss that looks like a lawn, with deep water under it."
              Foe = None
              Level = 1 }
            { Text = "Night men who open other people's sluices and are paid by the field."
              Foe = Some "tough"
              Level = 1 }
            { Text = "A water snake as long as a punt, which hunts frogs and is not good at telling a frog from a foot."
              Foe = Some "giant-venomous-snake"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.StopThing; AimKind.WinOver ]
                Has = [ Nature.FreshWater ]
                Never = [ Nature.Sea; Nature.Heights ]
                Troubles =
                  [ { Who = "the sluice keeper"
                      Wants =
                        "to have {person} take a turn at the wheel, so that both benches can be cross with somebody else" }
                    { Who = "the onion farmer"
                      Wants = "to dig up {thing} on a day when no neighbour is leaning on his fence" }
                    { Who = "the ink boiler"
                      Wants = "to buy back {thing}, which went out by mistake in a crate of ink bottles" } ]
                Uses =
                  [ { Place = "sluice green"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "jam sheds"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "house of turns"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "onion farm"
                      Does = [ PlaceUse.Hides; PlaceUse.Betrays ] }
                    { Place = "duckboard mile"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "field left under"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "jar cellar"
                      Does = [ PlaceUse.Hides; PlaceUse.Gathers ] }
                    { Place = "berry pipes"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "oak sluice chamber"
                      Does = [ PlaceUse.Guards; PlaceUse.Shows ] } ] } }
      { Id = "hive-carts-of-the-hedge-lanes"
        Name = "honey plain"
        World = None
        Land =
          "A windy plain is cut up by high hedges, and beekeepers move their hives by cart from flower to flower, on lanes kept for them alone."
        Tone = "Soft voiced and slow moving, because of the bees. Arguments are held in whispers and last for years."
        Settings = [ Setting.Farm ]
        Needs = []
        Places =
          [ place
                "hive cart halt"
                PlaceKind.Camp
                Terrain.Open
                true
                true
                Part.Here
                [ "beekeeper"; "veil sewer"; "cart driver" ]
                "Forty carts of hives stand in a ring with their shafts down, and everybody eats supper under a veil."
                "One keeper always asks for the lane with the fewest flowers, and always comes back with the most honey."
            place
                "candle town"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "candle maker"; "wick twister"; "honey buyer" ]
                "Candles are put out to whiten on every sill, and on a hot day the whole street bends the same way."
                "A buyer who takes candles by the hundred insists on the dear sort that has no smell of honey."
            place
                "flower lookout"
                PlaceKind.Height
                Terrain.Open
                true
                false
                Part.Here
                [ "flag hoister"; "seed merchant" ]
                "A lookout on a tall mast hoists a flag for each flower as it opens, so that the carts know which way to go."
                "The yellow flag went up last week for a field of turnips, and nine carts drove there and stayed."
            place
                "mead barn"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "mead brewer"; "fiddler"; "cooper" ]
                "The barn doors are tied back for the bees, who drink free, and a boy with a feather helps the drunk ones up."
                "The brewer is buying back every bottle of one year's mead, at three times what he sold it for."
            place
                "double hedge"
                PlaceKind.Road
                Terrain.Rough
                false
                false
                Part.Here
                [ "hedge layer" ]
                "Two thorn hedges run side by side for a mile, with a green passage between them that has grown a roof."
                "The hedge layer is the neatest on the plain, and leaves the outside of this one ragged on purpose."
            place
                "heather waste"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "turf cutter" ]
                "Purple heath runs off to the skyline, with old straw hives standing about on it like a village of hats."
                "The hives belong to nobody now, and whoever takes the honey leaves a fair price under a stone."
            place
                "leaning wood"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "firewood seller" ]
                "The wind has bent every tree to the east, and people come out of the wood with their heads on one side."
                "One large tree leans to the west, and the firewood seller always takes visitors round it by another way."
            place
                "wintering cellar"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "cellar keeper"; "hive mender" ]
                "Hives are brought down here for the cold months, and the hum comes up through the soles of one's boots."
                "The cellar keeper charges for every hive but one, which has its own shelf and a brass plate of thanks."
            place
                "sunk hive road"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "A paved road runs under the plain, out of the wind, with a niche for a light at every cart length."
                "The candle ends in the niches are white, new and have no smell at all."
            place
                "honey tank"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "honey dipper" ]
                "A brick tank as deep as a house holds a pool of black honey, with a walk round it and a ladle on a chain."
                "The honey in it was put by for a famine, and the dipper has a list of who may be told about it." ]
        BelowShut = Some "A swarm as big as a sack hangs over the cellar door, and the keepers will not hear of smoke."
        Ways =
          [ { Text = "The hive road south, which follows the flowers and gives way to nobody."
              To = None
              Shut = None }
            { Text = "The wool road across the plain, with a hedge on one side to walk behind."
              To = None
              Shut = None }
            { Text = "The sail carts, which go east very well and west hardly at all."
              To = None
              Shut = Some "The sail carts lie on their sides in the grass with their masts down." } ]
        Dangers =
          [ { Text = "A cart of hives that has gone over in a rut."
              Foe = None
              Level = 1 }
            { Text = "Hive rustlers who work in full veils, so that they have never been described."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "Mastiffs that guard the carts at night, and know only their own keeper."
              Foe = Some "mastiff"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.FindOut; AimKind.StopThing ]
                Has = [ Nature.Empty; Nature.Dark ]
                Never = [ Nature.Sea; Nature.Heights ]
                Troubles =
                  [ { Who = "the mead brewer"
                      Wants = "to find out why he was offered {thing} for the last bottle of that year" }
                    { Who = "the keeper of the poorest lane"
                      Wants = "to take on {person} as a partner, because black honey is too heavy for one" }
                    { Who = "the flag hoister"
                      Wants = "to be forgiven for the yellow flag, once {person} has explained who asked for it" } ]
                Uses =
                  [ { Place = "hive cart halt"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "candle town"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "flower lookout"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "mead barn"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "double hedge"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "heather waste"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "leaning wood"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "sunk hive road"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "honey tank"
                      Does = [ PlaceUse.Guards; PlaceUse.Hides ] } ] } }
      { Id = "plateau-of-the-egg-gatherers"
        Name = "bird plateau"
        World = None
        Land =
          "A bare stone plateau with wind, thin grass and a round observatory, which ends in cliffs so full of birds that the rock seems to move."
        Tone = "Spare, exact and dry. There is little up here, so everybody knows what each thing is for."
        Settings = [ Setting.Mountain; Setting.Wild ]
        Needs = []
        Places =
          [ place
                "egg gatherers' row"
                PlaceKind.Town
                Terrain.Open
                true
                true
                Part.Here
                [ "egg gatherer"; "rope twister"; "egg packer" ]
                "Low stone houses stand with their backs to the wind, and eggs of nine colours are sold from trays of bran."
                "The rule is to leave one egg in every nest, and one family has begun to put eggs back."
            place
                "round observatory"
                PlaceKind.Building
                Terrain.Open
                true
                true
                Part.Here
                [ "star watcher"; "lens grinder"; "mule driver" ]
                "The whole roof turns on stone balls, pulled by a mule that works at night and sleeps in the library."
                "The star watcher has turned the great tube away from the sky, and points it at the cliffs every clear night."
            place
                "down barn"
                PlaceKind.Building
                Terrain.Open
                true
                false
                Part.Here
                [ "down cleaner"; "quilt maker" ]
                "Down is sorted in a barn without a draught, where people wear scarves over their mouths and walk as if asleep."
                "One quilt has been on its frame for thirty years, and has been made longer twice."
            place
                "shadow posts"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "shepherd"; "post setter" ]
                "Stone posts mark where the shadow of a tall pillar falls, and people arrange to meet at the third post after noon."
                "The builder was never wrong by a finger, and set one of his posts two strides out of line."
            place
                "rope ledges"
                PlaceKind.Height
                Terrain.Rough
                false
                false
                Part.Here
                [ "rope holder"; "cliff climber" ]
                "Gatherers walk down the cliff on ropes, each with its own knots, so that nobody pulls up the wrong person."
                "A rope is let down each week at a stretch where no bird has ever nested, and the holder calls it practice."
            place
                "frost pools"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "water carrier" ]
                "A hundred round pools lie in the bare rock, each with moss of another colour and none with a stream."
                "The water carrier fills her jars at one pool only, and tells everybody that it is the worst of them."
            place
                "mushroom stones"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "goat herd" ]
                "Wind and sand have worn the boulders thin at the foot, so that they stand about like mushrooms."
                "The biggest one is propped up with a good oak chair, and the goat herd moves his goats if they go near."
            place
                "noon shaft"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "shaft keeper"; "pupil" ]
                "From the floor of a deep shaft under the observatory one sees a coin of sky, and a line on the floor where noon falls."
                "The shaft keeper has given his pupils a holiday, and goes down every day with two lunches."
            place
                "nest galleries"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "dung digger" ]
                "Tunnels open in the cliff among the nests, white to the knee with droppings that were once dug out and sold."
                "A hammock and a shelf of cups have been put up in the last gallery, where the only door is the cliff."
            place
                "egg drawers"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "egg collector" ]
                "Thousands of blown eggs lie in drawers cut in the rock, each with the date and the ledge in brown ink."
                "One drawer is labelled for a bird that the gatherers invented as a joke, and there is an egg in it." ]
        BelowShut = Some "The roof has jammed with its great beam across the stair, and the mule has sat down."
        Ways =
          [ { Text = "The zigzag track, down to the first trees and the first inn."
              To = None
              Shut = None }
            { Text = "The supply basket, which is wound up the cliff from the valley road."
              To = None
              Shut = Some "The basket is swinging in the wind like a bell, and the winder has gone in." }
            { Text = "Across the plateau by a line of posts, three days to the next roof."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Wind at the edge, which drops just when one has learned to lean on it."
              Foe = None
              Level = 1 }
            { Text = "Nest robbers who sell to collectors, and lower each other down by the heels."
              Foe = Some "scout"
              Level = 1 }
            { Text = "Hawks that dive at anybody who carries a basket."
              Foe = Some "hawk"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetThing; AimKind.FindOut ]
                Has = [ Nature.Heights; Nature.Empty; Nature.Cold ]
                Never = [ Nature.Sea; Nature.Crowds ]
                Troubles =
                  [ { Who = "the star watcher"
                      Wants =
                        "to swap places with {person} for one night, and to walk the cliffs with a lantern instead" }
                    { Who = "the family that puts eggs back"
                      Wants = "to carry {thing} down to the very ledge that it came from" }
                    { Who = "the quilt maker"
                      Wants = "to learn how tall {person} is without having to say why" } ]
                Uses =
                  [ { Place = "egg gatherers' row"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "round observatory"
                      Does = [ PlaceUse.Shows; PlaceUse.Gathers ] }
                    { Place = "shadow posts"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "rope ledges"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "frost pools"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "mushroom stones"
                      Does = [ PlaceUse.Hides; PlaceUse.Guards ] }
                    { Place = "noon shaft"
                      Does = [ PlaceUse.Betrays ] }
                    { Place = "nest galleries"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "egg drawers"
                      Does = [ PlaceUse.Guards ] } ] } }
      { Id = "log-river-and-long-jam"
        Name = "log river"
        World = None
        Land =
          "A brown river carries cut trees down through a great forest, past the camps of the log drivers, to a jam of timber four miles long."
        Tone = "Loud, wet and generous, with terrible singing. Whoever falls in buys the drinks."
        Settings = [ Setting.Wild; Setting.Water ]
        Needs = []
        Places =
          [ place
                "log drivers' camp"
                PlaceKind.Camp
                Terrain.Open
                true
                true
                Part.Here
                [ "log driver"; "camp cook"; "foreman" ]
                "Two hundred pairs of spiked boots hang on one line, and the tables are scarred from being danced on."
                "The foreman knows which log would free the jam, and has pointed out a different one to each driver."
            place
                "raft shop"
                PlaceKind.Water
                Terrain.Open
                true
                true
                Part.Here
                [ "shopkeeper"; "tooth puller"; "poleman" ]
                "A shop on a raft is poled from camp to camp, and sells boots, pies and false teeth."
                "The shopkeeper gives credit to one camp only, and that camp was struck when the jam began."
            place
                "log mark yard"
                PlaceKind.Open
                Terrain.Open
                true
                false
                Part.Here
                [ "log sorter"; "mark smith" ]
                "Each owner's mark is hammered into the end of the log, and sorters read them at a run from the bank."
                "The mark of a duck has begun to turn up on very good oak, and the smith never made a hammer with a duck."
            place
                "splash dam"
                PlaceKind.Water
                Terrain.Open
                true
                false
                Part.Here
                [ "dam keeper"; "axe hand" ]
                "A timber dam holds back a side stream, and when the gate is knocked out a whole hillside of logs leaves at once."
                "The dam keeper has two letters that tell him to keep the gate shut, from two people who hate each other."
            place
                "long jam"
                PlaceKind.Water
                Terrain.Rough
                false
                false
                Part.Here
                [ "jam picker" ]
                "Logs lie piled from bank to bank as high as a house, and young birches have taken root on top."
                "A path goes over the middle of it, and somebody has fitted a handrail at the steep part."
            place
                "stump hill"
                PlaceKind.Open
                Terrain.Rough
                false
                false
                Part.Here
                [ "shingle cutter"; "berry picker" ]
                "Stumps as wide as rooms cover a hill, and a few of them have been given a roof, a door and a chimney."
                "The widest stump is for rent, and the shingle cutter warns people off it by praising it too much."
            place
                "grove with permits"
                PlaceKind.Wood
                Terrain.Rough
                false
                false
                Part.Here
                [ "tree measurer" ]
                "The saws stopped at the edge of one grove, where a cart can drive through the hollow of a fallen trunk."
                "Every crew holds a paper that lets them cut it, and every crew has found a reason to go round."
            place
                "heavy log cave"
                PlaceKind.Under
                Terrain.Open
                true
                false
                Part.Below
                [ "cave boss"; "log hauler" ]
                "Logs too heavy to float are winched into a cave in the bank to dry, and are worth more than all the rest."
                "The cave boss sells planks by the cart load, and the pile at the back is as high as ever."
            place
                "under the jam"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                []
                "The river goes on beneath the jam through halls of wedged trunks, with green light and a steady drip."
                "Planks have been pegged over the worst gaps, with the square nails that only the raft shop sells."
            place
                "buried sawmill"
                PlaceKind.Under
                Terrain.Rough
                false
                false
                Part.Below
                [ "saw sharpener" ]
                "A sawmill that a landslip covered stands whole in the dark, with a log half way through the blade."
                "The log in the blade is oak with a duck on it, and the man who owns the new mill says that he never had an old one." ]
        BelowShut = Some "The gap between the logs is too narrow for a shoulder, and it creaks."
        Ways =
          [ { Text = "The river below the jam, by raft to the mill towns."
              To = None
              Shut = Some "The river below the jam is a trickle, and the rafts lie on the gravel." }
            { Text = "The split log road upstream, which is hard on the teeth."
              To = None
              Shut = None }
            { Text = "The carrying path round the jam, shared with people who have canoes on their heads."
              To = None
              Shut = None } ]
        Dangers =
          [ { Text = "Logs that roll underfoot, with cold water between them."
              Foe = None
              Level = 1 }
            { Text = "Log pirates who saw the marks off and sell the timber back to its owner."
              Foe = Some "bandit"
              Level = 1 }
            { Text = "A brown bear that fishes from the jam and shares it with nobody."
              Foe = Some "brown-bear"
              Level = 1 } ]
        Ties =
          Some
              { Aims = [ AimKind.GetOut; AimKind.StopThing ]
                Has = [ Nature.FreshWater; Nature.Empty ]
                Never = [ Nature.Sea; Nature.Dry ]
                Troubles =
                  [ { Who = "the foreman"
                      Wants =
                        "to be told by {person} which log it is, because he has forgotten and two hundred drivers think that he knows" }
                    { Who = "the keeper of the raft shop"
                      Wants =
                        "to send {thing} to the camp that owes her money, and to have a cup of tea brought back in return" }
                    { Who = "the owner of the new mill"
                      Wants = "to have {thing} sunk in the deepest pool of the river, and to be seen nowhere near it" } ]
                Uses =
                  [ { Place = "log drivers' camp"
                      Does = [ PlaceUse.Gathers; PlaceUse.Betrays ] }
                    { Place = "raft shop"
                      Does = [ PlaceUse.Gathers ] }
                    { Place = "log mark yard"
                      Does = [ PlaceUse.Shows ] }
                    { Place = "long jam"
                      Does = [ PlaceUse.Bars ] }
                    { Place = "stump hill"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "grove with permits"
                      Does = [ PlaceUse.Guards ] }
                    { Place = "heavy log cave"
                      Does = [ PlaceUse.Hides ] }
                    { Place = "under the jam"
                      Does = [ PlaceUse.Bars; PlaceUse.Hides ] }
                    { Place = "buried sawmill"
                      Does = [ PlaceUse.Guards ] } ] } } ]
