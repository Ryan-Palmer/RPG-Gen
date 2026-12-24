/// Kinds of place, each with something to see and something to ask about (#364).
module RPGGen.Core.Tables.Places

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let places: Place list =
    [ { Name = "joined mine workings"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under ]
        Trades = [ "mine surveyor"; "coal hewer"; "company lawyer" ]
        See =
          "Two rival mines broke into each other underground, and a door with a lock on each side now marks the border."
        Ask =
          "The owners have not spoken since, but the miners cut a hatch in the door and swap their dinners through it."
        Needs = [] }
      { Name = "bone house"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Under; Setting.City ]
        Trades = [ "sexton"; "sign painter"; "gravedigger" ]
        See =
          "Families paint the skulls of their dead with flowers and names, so the shelves look more like a row of china."
        Ask =
          "Two sisters-in-law take turns to visit, and each time the sexton finds that the same two skulls have been moved apart."
        Needs = [] }
      { Name = "sailors' lodging house"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City; Setting.Coast ]
        Trades = [ "landlady"; "ship's cook"; "sailmaker" ]
        See = "The chests of sailors who are away are stacked to the ceiling in the hall, each with a name in chalk."
        Ask =
          "A chest is sold when its rent runs out, and the landlady has been paying the rent on one of them herself."
        Needs = [] }
      { Name = "midstream island"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Water ]
        Trades = [ "bare knuckle boxer"; "ferryman"; "beer seller" ]
        See =
          "Prize fights are held on a trampled patch in the middle, where the constables of neither bank have the right to land."
        Ask =
          "The best boxer on the island has lost four fights running to the ferryman's son, and has just begun to build a house."
        Needs = [] }
      { Name = "hay cliff"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm ]
        Trades = [ "cliff mower"; "rope maker"; "goatherd" ]
        See =
          "Mowers roped to iron pins cut the grass on the ledges and drop it in bundles to people holding out bedsheets."
        Ask =
          "The best ledge belongs to a woman of seventy who mows it herself, and three families keep asking kindly after her knees."
        Needs = [] }
      { Name = "bark peelers' camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "bark peeler"; "tanner"; "camp cook" ]
        See =
          "Peeled oak trunks lie white as candles all down the slope, and the huts are walled with the bark that was too thin to sell."
        Ask =
          "A rich tanner's son came to check the weights and stayed to peel, and his father has sent three uncles to talk to him."
        Needs = [] }
      { Name = "almshouse row"
        Map = PlaceKind.Town
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "almshouse warden"; "retired seamstress"; "laundry worker" ]
        See =
          "Ten front doors have fresh green paint and the eleventh, where the founder's own sister lives, has been left bare."
        Ask = "Of everybody in the row, only the founder's sister is charged rent, and she pays it in buttons."
        Needs = [] }
      { Name = "sea burial jetty"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "burial boatman"; "sailmaker"; "undertaker" ]
        See = "Weights for the shrouds hang on pegs, from smooth stones up to a row of old flat irons."
        Ask = "A fisherman has booked a sea burial for his wife, and her sister says that she could not bear boats."
        Needs = [] }
      { Name = "built-over street"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City; Setting.Under ]
        Trades = [ "cobbler"; "lamplighter"; "rent collector" ]
        See =
          "A whole street of shop fronts stands under the new one, with its awnings still out and daylight coming through gratings above."
        Ask =
          "The last cobbler down here still pays the rent agreed before the town built on top, and the landlord wants the receipt book."
        Needs = [] }
      { Name = "digging out store"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "shovel keeper"; "rescue digger"; "rope maker" ]
        See = "Forty shovels hang on numbered pegs beside a slate that shows who has been dug out, and by whom."
        Ask =
          "The slate shows a household that has been dug out five times and has never lifted a shovel for anybody else."
        Needs = [] }
      { Name = "water carriers' cistern"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City; Setting.Under ]
        Trades = [ "water carrier"; "cistern keeper"; "bucket maker" ]
        See = "Every carrier pours the first cup from the bucket back in, and the spilling has worn a dip in the kerb."
        Ask =
          "That first cup is owed to the diggers who died making the cistern, and the new keeper has begun to charge for it."
        Needs = [] }
      { Name = "white clay diggings"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Farm ]
        Trades = [ "clay digger"; "potter" ]
        See = "The pits are shaped like bells, narrow at the top, and the diggers ride down with one foot in a bucket."
        Ask =
          "The best white seam runs under the high road, and the road mender comes down each week to see how much road is left."
        Needs = [] }
      { Name = "cliff edge row"
        Map = PlaceKind.Town
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "net mender"; "bricklayer"; "gardener" ]
        See =
          "The end house has half a kitchen left, and beans still grow in the strip of garden between its back step and the drop."
        Ask =
          "Neighbours draw lots each year for who lives nearest the edge, and one couple who drew a safe house have asked to stay put."
        Needs = [] }
      { Name = "harbour pilots' slip"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "harbour pilot"; "oar maker"; "lookout" ]
        See =
          "Two rowing boats lie ready with greased keels, a father's and his son-in-law's, since the first to touch a ship earns the fee."
        Ask =
          "Last time both boats touched the ship together, and the daughter was made to judge between her father and her husband."
        Needs = [] }
      { Name = "cockle sands"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast; Setting.Wild ]
        Trades = [ "cockle picker"; "sand guide"; "donkey driver" ]
        See = "The pickers rock a flat board on the wet sand until the cockles come up to see what is the matter."
        Ask = "The sand guide marks the safe way with a line of branches, and now there are two lines."
        Needs = [] }
      { Name = "half dug well"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Farm; Setting.Mountain ]
        Trades = [ "well digger"; "winch hand"; "carpenter" ]
        See =
          "A digger in a hard leather hat works at the bottom of the shaft while a helper winds up mud by the bucket."
        Ask =
          "The village voted on where to dig, and the well digger has put a peg in the ground where the water really is."
        Needs = [] }
      { Name = "burnt playhouse"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "out-of-work actor"; "night watchman" ]
        See = "The stage trapdoor still works, and opens on a cellar full of melted crowns and tin swords."
        Ask =
          "The fire came before the last act, and people still turn up with their ticket stubs to ask how the play ended."
        Needs = [] }
      { Name = "burnt record office"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "records clerk"; "surveyor"; "rag picker" ]
        See =
          "People kneel in the ashes with kitchen sieves, looking for the corner of a deed with their own name on it."
        Ask =
          "Everybody was asked to write down what land they owned before the fire, and the answers add up to two towns."
        Needs = [] }
      { Name = "barge gauging lock"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Water ]
        Trades = [ "lock keeper"; "bargeman"; "toll clerk" ]
        See =
          "Barges pay by how low they sit, so a whole crew and their stove are waiting on the bank while the clerk measures."
        Ask = "One barge sits lower in the water when it goes home empty than when it comes down full."
        Needs = [] }
      { Name = "sanctuary yard"
        Map = PlaceKind.Town
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City ]
        Trades = [ "tailor"; "almoner"; "cookshop keeper" ]
        See =
          "A tailor who may not be arrested inside the yard measures his customers across a chalk line, while they stand in the street."
        Ask = "Rents inside the line are three times those outside, and the landlord is wanted for debt as well."
        Needs = [] }
      { Name = "stilt village"
        Map = PlaceKind.Town
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Water ]
        Trades = [ "blacksmith"; "ladder maker"; "ferryman" ]
        See =
          "Cradles, hen coops and the blacksmith's anvil all hang on ropes, ready to be hauled up a floor when the river rises."
        Ask =
          "The blacksmith has asked three times to build on solid ground like other people, and the neighbours who haul the anvil have voted no."
        Needs = [] }
      { Name = "notice wall"
        Map = PlaceKind.Other
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = []
        Trades = [ "bill sticker"; "public reader"; "petty clerk" ]
        See =
          "Orders and bans have been pasted one over another until the paper is a foot thick and has to be propped with a beam."
        Ask =
          "A law only ends when its notice is taken down, and the bill sticker has started to peel the wall from one corner."
        Needs = [] }
      { Name = "flight of locks"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Water ]
        Trades = [ "lock keeper"; "bargee"; "barge horse leader" ]
        See =
          "A husband keeps the top lock and his wife the bottom one, with nine gates and a mile of water between their two chairs."
        Ask = "Bargees carry messages between the couple, and lately they soften the wording on the way."
        Needs = [] }
      { Name = "tool lending store"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "storekeeper"; "tool mender"; "apprentice" ]
        See =
          "The outline of each tool is painted on the wall behind its hook, so the empty shapes show what is out on loan."
        Ask =
          "One painted outline fits no tool that anybody can name, and the storekeeper is thinking of having one made to see what it does."
        Needs = [] }
      { Name = "shrimpers' stable"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "shrimp rider"; "net mender"; "shrimp boiler" ]
        See =
          "Heavy horses come up from the sea wet to the neck, with nets behind them and riders perched between two baskets."
        Ask =
          "The best horse has not gone into the water since its rider gave up work, and the rider lives in sight of the beach."
        Needs = [] }
      { Name = "hot spring laundry"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain ]
        Trades = [ "washerwoman"; "soap boiler"; "bath attendant" ]
        See = "Shirts and sheets steam in stone troughs among the snow, with nets of eggs boiling at the hot end."
        Ask =
          "The water has run cooler since a bath house opened further up the slope, and the washerwomen are no longer doing its towels."
        Needs = [] }
      { Name = "castle for sale"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild; Setting.Mountain ]
        Trades = [ "stonemason"; "cart driver"; "sales clerk" ]
        See =
          "Every stone in the standing wall has a number painted on it, and some of the lower ones have already gone."
        Ask =
          "The castle is being sold stone by stone, and a farmer who bought only the staircase wants to know how to get it home."
        Needs = [] }
      { Name = "blown field"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm ]
        Trades = [ "ploughman"; "hedge layer"; "land surveyor" ]
        See = "The wind has piled one farm's good soil against the next farm's hedge, in a bank as high as the gate."
        Ask = "The farm that lost the soil wants it carted home, and the farm that has it has already sown beans."
        Needs = [] }
      { Name = "pawned cheese cellar"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm; Setting.Under ]
        Trades = [ "cheese turner"; "money lender"; "dairy farmer" ]
        See = "Hundreds of cheeses sit on the racks under a lender's stamp, each one held against somebody's loan."
        Ask =
          "A farmer's oldest loan is now worth less than the cheese that was pledged for it, and he has not been told."
        Needs = [] }
      { Name = "slipped village"
        Map = PlaceKind.Town
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm ]
        Trades = [ "innkeeper"; "carpenter"; "rent collector" ]
        See =
          "The inn, the pond and nine houses slid down the hill together in the rains, and the inn is still open at a slant."
        Ask =
          "The villagers cannot tell whether they owe rent to their old landlord or to the farmer whose field they came to rest in."
        Needs = [] }
      { Name = "brick field"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.City; Setting.Farm ]
        Trades = [ "brick maker"; "clay digger"; "kiln stoker" ]
        See = "Raw bricks dry in long rows between the clay holes, and a cat has walked across about forty of them."
        Ask =
          "Somebody stamped a rude rhyme about the owner on one brick in each load, and the last load went into the new courthouse."
        Needs = [] }
      { Name = "cliff water channel"
        Map = PlaceKind.Water
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm ]
        Trades = [ "channel walker"; "vine grower" ]
        See =
          "The water turns a small wheel that knocks a hammer on a board, and the farms below know all is well while they hear it."
        Ask =
          "The channel walker hangs off the cliff on a rope to clear stones for nine farms, and eight of them have paid."
        Needs = [] }
      { Name = "unused gallows"
        Map = PlaceKind.Height
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Wild; Setting.Farm ]
        Trades = [ "hangman"; "laundress"; "beekeeper" ]
        See =
          "A washing line runs from the old gallows to a thorn tree, with sheets, stockings and one judge's robe on it."
        Ask = "The hangman still draws a yearly wage, and sends the town a careful letter each year on why he should."
        Needs = [] }
      { Name = "farrier's pitch"
        Map = PlaceKind.Camp
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "travelling farrier"; "carter"; "charcoal seller" ]
        See =
          "An anvil is bolted to the tail of a cart, and worn shoes from ponies, oxen and mules hang along its side."
        Ask = "The farrier refuses to shoe one carter's horse for any more work, and has offered to buy it instead."
        Needs = [] }
      { Name = "coffin road"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm; Setting.Wild ]
        Trades = [ "coffin bearer"; "hill farmer"; "path warden" ]
        See =
          "Flat stones stand along the track at the height of a bearer's hip, so that a coffin can be set down for a rest."
        Ask =
          "People here hold that any path a coffin takes is free to all, and one farmer saw his neighbours carry an empty one."
        Needs = [] }
      { Name = "flood kitchen"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = []
        Trades = [ "cook"; "relief clerk"; "bedding mender" ]
        See =
          "Families whose homes are under water eat in shifts at one long table, with their rescued chairs all of different heights."
        Ask =
          "The cooks are feeding eleven more families than there are flooded houses, and the clerk has asked them not to mention it."
        Needs = [] }
      { Name = "flood salvage yard"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Water ]
        Trades = [ "bargeman"; "timber dealer"; "salvage clerk" ]
        See = "Whole trees, gates and hen houses dragged from the river bend stand in rows with prices chalked on them."
        Ask = "A farmer has recognised his own gate in the second row, and is refusing on principle to pay for it."
        Needs = [] }
      { Name = "river source"
        Map = PlaceKind.Water
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Wild ]
        Trades = [ "goatherd"; "map maker" ]
        See = "A tin cup hangs on a chain where the river comes out of the turf, no wider than a boot."
        Ask =
          "There is a sign with an arrow to the true source, and a goatherd who is paid by the next valley to turn it round."
        Needs = [] }
      { Name = "mushroom quarry"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.City; Setting.Under ]
        Trades = [ "mushroom grower"; "dung carter"; "quarry surveyor" ]
        See = "Mushrooms grow by lamplight on long beds of dung in the tunnels that the city's own stone was cut from."
        Ask =
          "The growers have thinned a pillar to fit in one more bed, and have only now worked out that the courthouse stands on it."
        Needs = [] }
      { Name = "blocked mine tunnel"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under ]
        Trades = [ "miner"; "prop cutter"; "lamp cleaner" ]
        See =
          "Six polished lamps hang beside the rockfall, one for each miner behind it, and all six are kept full of oil."
        Ask =
          "The families want the rock cleared so that they can have six graves, and the miners who would dig are split."
        Needs = [] }
      { Name = "bell foundry"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City ]
        Trades = [ "bell founder"; "furnace hand"; "pattern maker" ]
        See =
          "Spoons, buckles and a brass trumpet given by the townspeople lie in a heap, ready to be melted into a bell."
        Ask = "Whoever gave the trumpet did not own it, and the trumpeter from next door has just seen it on the heap."
        Needs = [] }
      { Name = "salt lick"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "cattle herder"; "deer hunter"; "hide buyer" ]
        See = "Deer, goats and cattle have licked the clay bank into hollows deep enough for a cow to stand in."
        Ask =
          "Hunters and herders have always agreed that nothing is shot at the lick, and there is an arrow stuck in the bank."
        Needs = [] }
      { Name = "rain god's meadow"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm ]
        Trades = [ "shrine priest"; "tax clerk"; "haymaker" ]
        See =
          "The god of rain is the lawful owner of this meadow, and the tax bill is pinned to the shrine door in god's name."
        Ask = "The clerk needs the owner's own signature, and the page left out for it has come back wet every time."
        Needs = [ Need.Gods ] }
      { Name = "saffron field"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm ]
        Trades = [ "saffron grower"; "spice seller" ]
        See =
          "Kitchen tables stand in rows among the purple flowers, and whole families sit pulling three red threads from each."
        Ask =
          "A spice seller has a jar of dyed marigold with this farm's seal on it, and three cousins each hold a copy of the seal."
        Needs = [] }
      { Name = "printers' street"
        Map = PlaceKind.Road
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City ]
        Trades = [ "printer"; "ballad seller"; "ink maker" ]
        See = "Wet broadsheets hang on lines across the street, so people read as they duck."
        Ask =
          "Two shops have printed the same almanac with different dates for the autumn fair, and both have sold out."
        Needs = [] }
      { Name = "egg gatherers' cliff"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "egg gatherer"; "rope maker"; "feather buyer" ]
        See = "Each climbing rope has a tag with the name of the one person its owner trusts to hold the top end."
        Ask =
          "Two men who both want to marry the feather buyer have put her name on their ropes, and she has not agreed to hold either."
        Needs = [] }
      { Name = "taxed salt pans"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "salt boiler"; "excise officer"; "fish curer" ]
        See =
          "The officer presses a carved board into each heap of salt, so that a single stolen spoonful would spoil the pattern."
        Ask = "The tax book says that the nearest village has bought no salt in nine years, yet it sells bacon."
        Needs = [] }
      { Name = "figurehead carver's yard"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast; Setting.City ]
        Trades = [ "woodcarver"; "gilder"; "skipper" ]
        See = "A row of painted wooden women lean on the fence with their chins up, waiting for ships."
        Ask =
          "A skipper ordered a figurehead of his wife and will not collect it, because it has come out looking like the carver's wife."
        Needs = [] }
      { Name = "letter stone"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild; Setting.Mountain ]
        Trades = [ "shepherd"; "pedlar"; "peat carrier" ]
        See = "Letters lie in a tin under a flat stone at the fork, and whoever is going the right way takes one along."
        Ask =
          "One letter has been carried down to the same farm four times, and each time it comes back up with a cake but unopened."
        Needs = [] }
      { Name = "disputed mill pond"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Water; Setting.Farm ]
        Trades = [ "miller"; "water bailiff"; "cress grower" ]
        See =
          "A brass nail in a post marks the highest lawful water, and there are eleven old nail holes above and below it."
        Ask = "The miller and the cress grower each own a hammer, and each keeps a written list of the other's visits."
        Needs = [] }
      { Name = "naming pool"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Water ]
        Trades = [ "priest"; "midwife"; "lace seller" ]
        See = "Parents queue in the shallows with babies in their arms and their own boots hung round their necks."
        Ask = "A father mumbled at the pool six years ago, and his daughter has come to have her name put right."
        Needs = [] }
      { Name = "joiners' guildhall"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "joiner"; "guild clerk"; "apprentice" ]
        See =
          "Each joiner's test piece stands on a shelf, among them a staircase no taller than a cat with every tread dovetailed."
        Ask = "One of the finest test pieces carries a card that says failed, and its maker now sweeps the hall."
        Needs = [] }
      { Name = "mudflat guides' hut"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Coast ]
        Trades = [ "mudflat guide"; "cockle picker"; "shoe seller" ]
        See = "Odd shoes sucked off by the mud hang along the fence, free to anybody who can find their own."
        Ask =
          "Guides will not take a bride and a coffin over the flats on one tide, and two families have booked the same one."
        Needs = [] }
      { Name = "flood mound"
        Map = PlaceKind.Height
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm; Setting.Water ]
        Trades = [ "cowherd"; "ditch digger"; "boat mender" ]
        See = "A steep grass mound stands in the flat fields with a barn, a well and a rowing boat on top."
        Ask =
          "Each farm has its own place on the mound for its cattle in a flood, and one farm has sold its place to a dancing teacher."
        Needs = [] }
      { Name = "stone-making spring"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Under ]
        Trades = [ "spring keeper"; "hatter"; "sculptor" ]
        See =
          "Hats, boots and a teapot hang on strings under the dripping roof of the cave, all slowly growing a coat of stone."
        Ask =
          "A town shop sells the stone hats as fine carving, and a puzzled sculptor has come to find out who works so cheaply."
        Needs = [] }
      { Name = "wreck warden's yard"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "wreck warden"; "salvage diver"; "carpenter" ]
        See =
          "Cabin doors, wet hymn books and a ship's wheel stand in rows along the fence, each with a claim ticket tied to it."
        Ask = "By law a ship is no wreck while any creature from it lives, so its owners send money for the ship's cat."
        Needs = [] }
      { Name = "axeless wood"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "wood warden"; "firewood gatherer"; "basket maker" ]
        See =
          "No blade may be used here, so firewood gatherers sit under a rotten oak with their sacks open, hoping for wind."
        Ask =
          "Only fallen timber may be taken, and the warden has found a fallen beech with mud rubbed over the saw marks."
        Needs = [] }
      { Name = "shearing barn"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm; Setting.Mountain ]
        Trades = [ "shearer"; "wool packer"; "shepherd" ]
        See =
          "The shearers work in a row, and each whole fleece is thrown up in the air so that it lands flat on the table."
        Ask =
          "The fastest shearer here is on the beginners' rate, and the rest have put down their blades until the farmer explains it."
        Needs = [] }
      { Name = "rented burial vault"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City; Setting.Under ]
        Trades = [ "sexton"; "rent clerk"; "stone carver" ]
        See =
          "Each niche has a rent card on a hook, and the bones of those in arrears are stacked neatly by the stairs."
        Ask =
          "A tenant in good health has rented the driest niche in advance, and brings a chair down now and then to try the company."
        Needs = [] }
      { Name = "cattle burial field"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Farm ]
        Trades = [ "dairy farmer"; "fence mender"; "cattle doctor" ]
        See =
          "Long low mounds lie under the greenest grass in the parish, with a good fence round them and no beast inside."
        Ask = "The law now allows grazing here again, and each of the neighbours is waiting for another to go first."
        Needs = [] }
      { Name = "oyster shell limekiln"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "lime burner"; "oyster seller"; "mason" ]
        See = "The heap of oyster shells waiting to be burnt is taller than the kiln."
        Ask =
          "Mortar from this kiln went into both the harbour wall and the harbour master's house, and only the house is crumbling."
        Needs = [] }
      { Name = "moor pony pound"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "pony owner"; "tail cutter"; "pound keeper" ]
        See =
          "Half wild ponies are sorted by the shape cut into their tails, and each foal goes to the owner of the mare it runs to."
        Ask = "An unmarked stallion has been caught twice, and both times somebody lifted the gate off its hinges."
        Needs = [] }
      { Name = "millstone edge"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Wild ]
        Trades = [ "stone cutter"; "carter"; "heather cutter" ]
        See = "Dozens of finished millstones lie in the heather, left where they were cut when the price fell."
        Ask = "A lone cutter has gone back to work here on a millstone far too big for any mill in the region."
        Needs = [] }
      { Name = "charcoal burners' clearing"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Wild ]
        Trades = [ "charcoal burner"; "blacksmith" ]
        See = "The burner on watch sits on a stool with one leg, so that falling asleep means falling off."
        Ask =
          "Somebody leaves good split oak at the edge of the clearing, and the burners think it is payment for something they saw."
        Needs = [] }
      { Name = "slate splitters' sheds"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain ]
        Trades = [ "slate splitter"; "roofer"; "sled driver" ]
        See =
          "Slates are stacked by size under signs that say Duchesses, Countesses and Ladies, with a new thick sort chalked up as Aunts."
        Ask =
          "The foreman's aunt owns a share in the quarry and is coming to look round, and the splitters have not agreed what to tell her."
        Needs = [] }
      { Name = "underground canal"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Water ]
        Trades = [ "boat legger"; "ore loader"; "lock keeper" ]
        See = "The tunnel has no towpath, so two people lie on their backs on each boat and walk it along by the walls."
        Ask = "Two crews have met head on in the middle, and since they are paid by the trip, neither will go back."
        Needs = [] }
      { Name = "snow gate"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain ]
        Trades = [ "gatekeeper"; "mule driver"; "innkeeper" ]
        See =
          "A pole painted in feet shows how deep the snow lies on the pass, and somebody's hat is nailed to the very top."
        Ask =
          "The keeper has been shutting the pass under clear blue skies, and the inn just below the gate has never done better."
        Needs = [] }
      { Name = "ballast hill"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Coast; Setting.Water ]
        Trades = [ "ballast heaver"; "harbour inspector"; "herb seller" ]
        See =
          "Ships must empty their ballast here and nowhere else, and flowers from a dozen foreign shores grow in the stones."
        Ask =
          "A captain has hired ten labourers to dig his own load of stones out again, and they have been told what to look for."
        Needs = [] }
      { Name = "burnt roadside inn"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "goatherd"; "former innkeeper"; "stone salvager" ]
        See = "Only the chimney still stands, and travellers have left coins on the hearth in memory of the innkeeper."
        Ask = "The innkeeper is alive and living over the hill, and walks down once a week to collect the coins."
        Needs = [] }
      { Name = "public weigh house"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City ]
        Trades = [ "weighmaster"; "porter"; "butcher" ]
        See =
          "A bullock hangs in a canvas sling from the great beam scale while two porters add iron weights to the other side."
        Ask =
          "The town changed the size of its pound, so there are two sets of weights and a long bench of people disputing old debts."
        Needs = [] }
      { Name = "swallow hole"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Farm; Setting.Wild ]
        Trades = [ "well digger"; "shepherd"; "schoolteacher" ]
        See =
          "A brook crosses the grass and pours straight down a hole, and people drop in painted corks to learn where it goes."
        Ask =
          "The painted corks have been coming up in the bath of an inn that charges its guests for healing water from deep in the rock."
        Needs = [] }
      { Name = "quarantine house"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast; Setting.Water ]
        Trades = [ "port doctor"; "laundress"; "boatman" ]
        See = "Letters hang drying on a washing line above a tub of vinegar, because no paper may go ashore undipped."
        Ask =
          "A passenger was declared healthy in the spring, and has come back to the doctor twice to have something found."
        Needs = [] }
      { Name = "flooded village"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water ]
        Trades = [ "lake fisher"; "sluice keeper"; "gravedigger" ]
        See = "Gateposts stick out of the lake in two rows, and fishers tie their boats to what was once the baker's."
        Ask =
          "When the graves were moved uphill ahead of the water, two headstones were set over the wrong people, and only one family knows."
        Needs = [] }
      { Name = "smouldering coal hill"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain; Setting.Under ]
        Trades = [ "lettuce grower"; "collier"; "pipe layer" ]
        See =
          "The coal under the hill has been alight for years, so snow never settles and lettuces grow there all winter."
        Ask =
          "The colliers have found a way to flood the fire and get their coal back, and the lettuce growers have bought the stream."
        Needs = [] }
      { Name = "book bindery"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "bookbinder"; "paper seller" ]
        See = "Old sermons and account books are cut into strips here to stiffen the spines of new ones."
        Ask =
          "A cook found half of somebody's will in the spine of a recipe book, and the binder has a list of where the other half may be."
        Needs = [] }
      { Name = "crown hawk ledge"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain ]
        Trades = [ "hawk warden"; "rope climber"; "shepherd" ]
        See =
          "A guard's chair is bolted to the cliff beside a nest, since every hawk in the kingdom belongs to the crown."
        Ask = "The warden is paid for as long as the crown has hawks here, and the bird on the nest is plainly a crow."
        Needs = [] }
      { Name = "dry wharf"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Water; Setting.Farm ]
        Trades = [ "wharf keeper"; "cowherd"; "hay carter" ]
        See =
          "A stone wharf with a crane and mooring posts stands in a meadow, half a mile from where the river runs now."
        Ask =
          "The wharf keeper still charges a landing fee to anyone who crosses the meadow, and the cowherds have learned that the old paper allows it."
        Needs = [] }
      { Name = "sinking terrace"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "joiner"; "landlady"; "retired miner" ]
        See =
          "Every door in the row has been sawn crooked to fit its frame, and a marble set down in any parlour rolls to the same wall."
        Ask =
          "Householders pay a retired miner to listen under their kitchens, and he now wants to see them all together."
        Needs = [] }
      { Name = "boatbuilder's slip"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Coast ]
        Trades = [ "boatbuilder"; "caulker"; "skipper" ]
        See = "Names of sunken boats are painted along the slip wall so that no new boat will be given one."
        Ask = "A young skipper chose a name off the wall for her new boat, and she cannot find a crew for it."
        Needs = [] }
      { Name = "log raft camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water; Setting.Wild ]
        Trades = [ "raftsman"; "rope maker"; "camp cook" ]
        See = "When a raftsman drowns, his boots are nailed to the big pine above the rapids, soles outwards."
        Ask = "One pair of boots was nailed up for a raftsman who has since been seen selling hats in the next town."
        Needs = [] }
      { Name = "witness lodgings"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "lodging keeper"; "court usher"; "waiting witness" ]
        See =
          "A bedsheet hangs down the middle of the dining table, so that witnesses for the two sides cannot talk over the soup."
        Ask =
          "A witness has been fed at the court's expense for months, and remembers a little more whenever the case looks finished."
        Needs = [] }
      { Name = "cellar under seven houses"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Under; Setting.City ]
        Trades = [ "cooper"; "coal carrier"; "rat catcher" ]
        See = "One long cellar runs beneath seven houses, with a curtain hung across it wherever a wall ought to be."
        Ask =
          "A covered dinner passes through the curtains from the first house to the seventh each night, and the five between only sniff it."
        Needs = [] }
      { Name = "empty border strip"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "border patrolman"; "plant collector"; "tinker" ]
        See =
          "Two kingdoms swore to leave a mile of land unused between them, and orchard trees grow up through the old ploughs."
        Ask =
          "A family lives there in a house on wheels and moves it one length a day, since the treaty only forbids staying."
        Needs = [] }
      { Name = "hiring field"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Farm ]
        Trades = [ "dairymaid"; "shepherd"; "farm steward" ]
        See = "People wanting work stand in rows with a sign of their trade in their hats, such as wool or whipcord."
        Ask =
          "A dairymaid took a farmer's hiring penny, then met his last dairymaid, and is trying to give the penny back."
        Needs = [] }
      { Name = "border surveyors' camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Wild; Setting.Mountain ]
        Trades = [ "surveyor"; "pole carrier"; "map drawer" ]
        See =
          "A line of white poles crosses the moor dead straight, stops at a cottage door, and goes on from the back window."
        Ask = "The old couple in the cottage have been asked which country they want the bed in, and they differ."
        Needs = [] }
      { Name = "burnt wood"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "mushroom picker"; "charcoal dealer"; "forester" ]
        See =
          "Pickers with baskets kneel among the black trunks, because the dearest mushrooms come up in the ash the spring after a fire."
        Ask = "The pickers all tell the forester that it was lightning, in exactly the same words."
        Needs = [] }
      { Name = "pan menders' camp"
        Map = PlaceKind.Camp
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Wild; Setting.Farm ]
        Trades = [ "pan mender"; "knife grinder"; "basket maker" ]
        See =
          "Mended kettles that no owner has come back for hang from one tree, each with a village scratched on its base."
        Ask = "The menders charge nothing at one farm down the road, and the farmer has stopped asking them why."
        Needs = [] }
      { Name = "locked weaving mill"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.City; Setting.Water ]
        Trades = [ "weaver"; "mill owner"; "watchman" ]
        See =
          "The weavers sit knitting on benches outside the locked gate, and each has a loom shuttle stuck through the belt."
        Ask =
          "The owner has the key and the weavers have all the shuttles, and each side says the other one stopped work first."
        Needs = [] }
      { Name = "tar seep"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "tar gatherer"; "boat builder"; "cattle herder" ]
        See =
          "Black tar wells up through the grass, and gatherers skim it into barrels beside the horns of a cow that walked in."
        Ask =
          "The tar gatherers pull out stuck cattle for a fee, and the herders have noticed that the fence has a gap just wide enough for a cow."
        Needs = [] }
      { Name = "mule ledge"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain ]
        Trades = [ "mule driver"; "road mender"; "salt carrier" ]
        See = "Passing places are cut into the cliff, each with an iron ring to hold the animal that has to wait."
        Ask =
          "A loaded mule has the right of way over an empty one, so some drivers now load an empty mule with sacks of straw."
        Needs = [] }
      { Name = "city snow tip"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.City; Setting.Mountain ]
        Trades = [ "snow carter"; "street sweeper"; "rag picker" ]
        See =
          "Street snow is heaped higher than a house, and as it melts it gives back gloves, spoons and a whole handcart."
        Ask =
          "The carters lay out what the thaw uncovers on a plank, and two households have each described the same silver ladle perfectly."
        Needs = [] }
      { Name = "kelp burners' camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "kelp burner"; "seaweed gatherer"; "ash buyer" ]
        See =
          "White smoke rolls along the shingle at knee height, and the burners stir their pits with wet scarves over their faces."
        Ask = "The clifftop shrine will not have kelp smoke on feast days, and has just announced ten new feasts."
        Needs = [] }
      { Name = "lead smelting mill"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Mountain ]
        Trades = [ "smelter"; "lead carter"; "farmer" ]
        See =
          "The chimney lies along the ground, running up the hillside like a stone worm until it smokes at the very top."
        Ask = "The farmer below is paid every quarter to leave his meadow empty, and he has just bought six cows."
        Needs = [] }
      { Name = "drowned borough"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.Water; Setting.Coast ]
        Trades = [ "election officer"; "fisherman"; "boat hirer" ]
        See =
          "The town went under long ago but still elects a member, so a ballot box is rowed out and opened above the market square."
        Ask = "There are seven voters left, all living in one house ashore, and this time they do not agree."
        Needs = [] }
      { Name = "salt mine chapel"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Under ]
        Trades = [ "salt miner"; "chaplain"; "pony driver" ]
        See =
          "The altar, the candlesticks and the chaplain's chair are carved from salt, and ponies have licked the chair out of shape."
        Ask =
          "Behind the altar runs the thickest seam in the mine, and the owner has kindly offered to build the miners a chapel upstairs."
        Needs = [] }
      { Name = "healing shrine"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "shrine keeper"; "bone setter"; "candle seller" ]
        See = "Crutches left behind by the cured hang from the beams, and the bone setter lends them out again."
        Ask = "A man hung up his crutch in front of a cheering crowd, and would like it back without any fuss."
        Needs = [] }
      { Name = "beast healer's room"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = []
        Trades = [ "beast healer"; "pig keeper"; "bandage washer" ]
        See =
          "A shelf by the door holds things taken out of stomachs, among them a thimble, a hinge and half a hymn book."
        Ask =
          "A wedding ring has come out of a pig, and both of the households that feed it say the ring is not theirs."
        Needs = [] }
      { Name = "convict lead mine"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Mountain ]
        Trades = [ "convict miner"; "tally clerk"; "overseer" ]
        See =
          "A board at the shaft shows each convict's sentence in cartloads, with a chalk stroke rubbed out for each one hauled."
        Ask =
          "A miner worked off his full sentence last year, and has gone on hauling carts against another prisoner's name."
        Needs = [] }
      { Name = "gleaning field"
        Map = PlaceKind.Open
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm ]
        Trades = [ "gleaner"; "reaper"; "rake maker" ]
        See = "Families with sacks wait behind a rope while the farmer has the cut field raked a second time."
        Ask = "Whatever the harvest drops belongs to the poor, and the farmer keeps ordering rakes with closer teeth."
        Needs = [] }
      { Name = "mountain porters' rest"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain ]
        Trades = [ "porter"; "innkeeper"; "goods clerk" ]
        See = "Pack frames taller than their owners lean along the wall, one of them with an iron stove roped to it."
        Ask =
          "Every load weighs more on the scale up here than on the scale in the valley, and the porters are paid by the valley weight."
        Needs = [] }
      { Name = "honey tree wood"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "tree beekeeper"; "wax buyer"; "ladder maker" ]
        See = "Doors no bigger than a book are fitted high in the living pines, and bees go in and out over the sills."
        Ask =
          "The tree keeper tells the owners that a bear has been taking honey and latching the little doors behind it."
        Needs = [] }
      { Name = "forest glassworks"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Wild ]
        Trades = [ "glassblower"; "woodcutter"; "sand carter" ]
        See = "Stumps spread out all round the furnace, and bottles hang from the nearest living trees to cool."
        Ask =
          "The furnace moves on whenever it has burnt all the wood in reach, and the innkeeper next in its way has come to offer coal."
        Needs = [] }
      { Name = "miners' claim camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain; Setting.Wild ]
        Trades = [ "claims clerk"; "tin miner"; "camp cook" ]
        See =
          "The claims are pegged so close together that the miners tip their spoil on the only path and call it nobody's."
        Ask = "The richest ore runs under the claims clerk's own tent, and he may not enter a claim in his own book."
        Needs = [] }
      { Name = "burial club office"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = []
        Trades = [ "subscription collector"; "coffin maker"; "bookkeeper" ]
        See =
          "A half-size coffin stands on the counter with a different handle on each side, so that members can choose."
        Ask =
          "After thirty years of weekly pennies towards her funeral, a member is asking for a refund because she feels so well."
        Needs = [] }
      { Name = "truffle wood"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Wild; Setting.Farm ]
        Trades = [ "truffle hunter"; "dog trainer"; "cook" ]
        See =
          "Half of the oaks have a small cross cut in the bark, and most of the crosses were put there to mislead the neighbours."
        Ask =
          "An old hunter told each of his three daughters in private where the best tree is, and they have just compared notes."
        Needs = [] }
      { Name = "pawnbroker's shop"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.City ]
        Trades = [ "pawnbroker"; "clerk"; "joiner" ]
        See = "A ladder on wheels runs along a wall of pledged boots, fiddles and best coats, each with a paper ticket."
        Ask =
          "A joiner pawns the same saw every Saturday and redeems it every Monday, and the pawnbroker has never charged a penny for it."
        Needs = [] }
      { Name = "mule drivers' village"
        Map = PlaceKind.Town
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain ]
        Trades = [ "mule breeder"; "harness maker"; "road surveyor" ]
        See = "The only street is a staircase, and the stables have wider doors and better views than the houses."
        Ask =
          "The young people want a cart road, and their parents have offered the surveyor money to find it impossible."
        Needs = [] }
      { Name = "winter dead house"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain ]
        Trades = [ "sexton"; "sledge driver"; "carpenter" ]
        See = "Coffins wait on shelves here until the ground is soft enough to dig, and a chair stands beside each one."
        Ask =
          "The sexton sees who climbs up to sit with their dead, and one chair is used by somebody the family has never met."
        Needs = [] }
      { Name = "abandoned paint works"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild; Setting.Coast ]
        Trades = [ "rag picker"; "wallpaper seller" ]
        See = "The walls, the window sills and even the nettles are covered in bright green dust."
        Ask =
          "The green made here gave people headaches in their own bedrooms, and somebody has been scraping it off the walls into jars."
        Needs = [] }
      { Name = "fasting caves"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Under ]
        Trades = [ "cave warden"; "water carrier"; "broth cook" ]
        See =
          "Outside each curtained cave hangs a slate where the person fasting has chalked the dish that they miss most."
        Ask = "The warden weighs people on the way in and on the way out, and one man has gained half a stone."
        Needs = [] }
      { Name = "dune village"
        Map = PlaceKind.Town
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Coast ]
        Trades = [ "baker"; "sand digger"; "grass planter" ]
        See = "The baker serves from an upstairs window, because the sand has reached the top of the shop door."
        Ask =
          "Half the village is digging the houses out and half is building new ones inland, and there is only one set of shovels."
        Needs = [] }
      { Name = "flooded quarry"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under ]
        Trades = [ "stonecutter"; "pump hand" ]
        See =
          "The water in the lower gallery is so clear that a cart can be seen on the bottom with the blocks still loaded."
        Ask = "The owner will sell everything that lies under the water, and wants the buyer to sign before looking."
        Needs = [] }
      { Name = "ice cutters' barn"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Water ]
        Trades = [ "ice cutter"; "sawdust carter"; "fishmonger" ]
        See =
          "Blocks of lake ice are stacked in sawdust up to the rafters, and one has a bride's flowers frozen in the middle."
        Ask = "A baker pays storage on the block with the flowers, though his wife believes that he threw them away."
        Needs = [] }
      { Name = "sailors' pay office"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Coast; Setting.City ]
        Trades = [ "pay clerk"; "ship's purser"; "sailor's wife" ]
        See =
          "The bench is full of wives come for their husbands' half wages, and two of them hold notes signed by the same sailor."
        Ask =
          "The two wives share a flask of tea while they wait, and the clerk would love to know what they have agreed."
        Needs = [] }
      { Name = "wall of letters"
        Map = PlaceKind.Other
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = []
        Trades = [ "wall sweeper"; "letter writer"; "paper seller" ]
        See = "People push letters to their dead into the gaps between the stones, and a few of them are bills."
        Ask = "The sweeper reads the letters that fall out, and has found one addressed to somebody who is still alive."
        Needs = [] }
      { Name = "pay office"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = []
        Trades = [ "paymaster"; "pay clerk"; "labourer" ]
        See =
          "The counter has a dip worn in it by elbows, and a small brass scale stands ready for anyone who thinks a coin is light."
        Ask = "Everybody's pay is short by one penny for the band, and nobody in the queue has ever heard the band."
        Needs = [] }
      { Name = "scenery painters' barn"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "scene painter"; "carpenter"; "actor" ]
        See = "A whole painted street leans against the wall, with real washing hung from one window."
        Ask =
          "The villain's house on the new backcloth has the mayor's front door, down to the knocker, and the mayor has booked the front row."
        Needs = [] }
      { Name = "customs shed"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Coast ]
        Trades = [ "customs officer"; "porter"; "shipping agent" ]
        See = "A stuffed walrus has been held here for unpaid duty so long that the officers hang their hats on it."
        Ask = "The same sealed barrel comes in every month, pays full duty, and goes out again on the next ship."
        Needs = [] }
      { Name = "water sharing house"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm ]
        Trades = [ "water steward"; "terrace farmer"; "coppersmith" ]
        See =
          "A copper bowl with a hole in it floats in a tub, and when it sinks the stream is turned to the next farm."
        Ask =
          "The coppersmith has been asked in private, by four different farmers, how hard it is to make a hole smaller."
        Needs = [] }
      { Name = "plank bog path"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water; Setting.Wild ]
        Trades = [ "path warden"; "peat cutter"; "moss gatherer" ]
        See = "The planks are laid on nothing but moss, so the path sinks under each step and rises again behind it."
        Ask =
          "Planks from the path keep turning up as shelves in the nearest village, and the warden now invites himself to tea there."
        Needs = [] }
      { Name = "repeating oath stone"
        Map = PlaceKind.Other
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Wild; Setting.Mountain ]
        Trades = [ "oath clerk"; "shepherd"; "marriage broker" ]
        See = "The stone says aloud the last promise made on it, over and over, until somebody makes another."
        Ask =
          "For four years it has repeated one couple's marriage vow, and both of them live nearby with somebody else."
        Needs = [ Need.Magic ] }
      { Name = "hired mourners' hall"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "hired mourner"; "choir leader"; "veil maker" ]
        See =
          "Two women practise weeping on a bench while a third marks them out of ten without looking up from her knitting."
        Ask = "The fee goes up for a person nobody liked, and one such person has called in to get a quote for himself."
        Needs = [] }
      { Name = "debtors' gaol"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = false
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "gaoler"; "stocking knitter"; "bailiff" ]
        See =
          "Prisoners sell knitted stockings through a grating at the height of the street, and passers-by have to kneel to try the size."
        Ask = "The gaoler has borrowed so much from one prisoner that the prisoner now holds the keys."
        Needs = [] }
      { Name = "half-drowned lead mine"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Mountain ]
        Trades = [ "pump keeper"; "well digger" ]
        See =
          "A water wheel as tall as a house turns underground, lifting water out of tunnels that have no miners in them."
        Ask =
          "The mine closed long ago, but four farms up above pay the keeper to go on pumping, and each has a different reason."
        Needs = [] }
      { Name = "exiles' inn"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = true
        Hub = true
        Settings = [ Setting.Mountain; Setting.Wild ]
        Trades = [ "innkeeper"; "banished lawyer"; "border guard" ]
        See = "The banished are marched to a white stone on the border, and the inn's front door is one step beyond it."
        Ask =
          "One guest has been banished for twenty years, and has dinner every week with a wife who sits on the other side."
        Needs = [] }
      { Name = "timber raft landing"
        Map = PlaceKind.Water
        Land = Terrain.Open
        Safe = true
        Hub = true
        Settings = [ Setting.Water; Setting.Wild ]
        Trades = [ "raft pilot"; "log sorter"; "raft cook" ]
        See =
          "Rafts of whole pines lie nose to tail along the bank, and on the longest one a cook is frying onions in a floating hut."
        Ask =
          "The pilots sell the raft at the end and walk home, but one of them lives aboard and will not let the buyers saw up the hut."
        Needs = [] }
      { Name = "street boat loft"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City ]
        Trades = [ "boatwright"; "flood warden" ]
        See =
          "Twelve rowing boats hang from the rafters a mile from the river, each with the name of a street on its bow."
        Ask =
          "The people of a street near the river have stopped paying for their flood boat, and the boatwright is too embarrassed to say which street."
        Needs = [] }
      { Name = "village seed loft"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Farm; Setting.Mountain ]
        Trades = [ "seed keeper"; "rat catcher"; "thresher" ]
        See =
          "Every family's seed corn hangs from the beams in its own sealed sack, out of reach of mice and hungry relations."
        Ask =
          "A family who left to look for work still have their sack here, and after a poor harvest the whole village keeps looking up at it."
        Needs = [] }
      { Name = "damp weaving cellar"
        Map = PlaceKind.Under
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.City; Setting.Under ]
        Trades = [ "linen weaver"; "thread seller" ]
        See = "The looms stand below the street because dry thread snaps, and the high windows show only passing shoes."
        Ask =
          "Weavers hear every word said on the pavement, and they now put the best of it into the borders of tablecloths."
        Needs = [] }
      { Name = "chair leg workshop"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Wild ]
        Trades = [ "wood turner"; "mule driver"; "furniture dealer" ]
        See =
          "Chair legs are stacked shoulder high round a hut in the trees, and there is no chair anywhere, only a log to sit on."
        Ask =
          "The turner has never seen what a finished chair sells for in town, and the mule driver goes red when the subject comes up."
        Needs = [] }
      { Name = "terraced vineyard"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = true
        Hub = false
        Settings = [ Setting.Mountain; Setting.Farm ]
        Trades = [ "vine dresser"; "wine presser"; "mule driver" ]
        See =
          "The top terrace is one row wide and was left to four brothers in equal parts, so each has nine vines and his own gate."
        Ask =
          "One brother presses his nine vines apart from the rest, and sends the only jug it makes to a house in the valley."
        Needs = [] }
      { Name = "winter bear's gallery"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Mountain ]
        Trades = [ "silver miner"; "prop setter"; "mine owner" ]
        See = "Claw marks run down the pit props from a height that no miner can reach."
        Ask =
          "A bear sleeps each winter in the richest gallery, and the owner pays double to anybody who will dig quietly beside her."
        Needs = [] }
      { Name = "underwater crawl"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Water ]
        Trades = [ "cave swimmer"; "lamp seller" ]
        See =
          "The passage dips under water, and a rope goes in with knots tied along it to tell a swimmer how far is left."
        Ask =
          "Five knots bring a swimmer up in a dry hall, and the woman who found it has refused to take her own brother."
        Needs = [] }
      { Name = "great slate cavern"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Mountain ]
        Trades = [ "roof tapper"; "slate blaster"; "quarry owner" ]
        See = "A quarryman hangs from a chain eighty feet up and knocks on the roof to hear whether it is sound."
        Ask =
          "He has chalked a cross on a slab as big as a barn, and the owner has told the crew that it means nothing."
        Needs = [] }
      { Name = "siege tunnel"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under ]
        Trades = [ "garrison cook"; "sapper"; "castle steward" ]
        See =
          "Besiegers dug under the castle wall, which still stands on their props, packed round with dry brushwood and lard."
        Ask =
          "The garrison wants the brushwood carried out by hand, without a lamp, and so far the only volunteer is the cook."
        Needs = [] }
      { Name = "bat dung pit"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Wild ]
        Trades = [ "dung digger"; "ladder hand"; "garden supplier" ]
        See = "Bats pour out of the pit in a column so thick that newcomers shout fire."
        Ask =
          "The dung at the bottom sells well, but a snake as long as a cart lives on the bats and likes to lie along the ladder."
        Needs = [] }
      { Name = "hanging house pit"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.City ]
        Trades = [ "roofer"; "street paver"; "householder" ]
        See =
          "The ground has opened under a street, and one house hangs over the hole by its back wall with the table still laid."
        Ask = "The family's savings are in the upstairs cupboard, and the roofers have been weighing one another."
        Needs = [] }
      { Name = "echo river landing"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Under; Setting.Water ]
        Trades = [ "cave boat pilot"; "torch maker" ]
        See =
          "The river runs on through black caves, and the pilot steers by barking like a dog and listening to what comes back."
        Ask =
          "The echo has changed at the third bend, and the pilot has stopped barking there in case it is something that answers."
        Needs = [] }
      { Name = "great beaver dam"
        Map = PlaceKind.Water
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water; Setting.Wild ]
        Trades = [ "beaver trapper"; "ditch clearer"; "village elder" ]
        See = "A dam of sticks as long as a street holds back a whole lake, with a village sitting in the valley below."
        Ask =
          "The village pulls out a few sticks each day to let the lake down gently, and each night the beavers put back more."
        Needs = [] }
      { Name = "ice road"
        Map = PlaceKind.Road
        Land = Terrain.Rough
        Safe = false
        Hub = true
        Settings = [ Setting.Water; Setting.Mountain ]
        Trades = [ "sledge driver"; "ice tester"; "soup seller" ]
        See = "Sledge drivers cross the frozen lake standing up with the reins loose, ready to jump."
        Ask =
          "The ice tester has moved the road a mile north, and one driver still brings the heaviest loads along the old line."
        Needs = [] }
      { Name = "cracked dam"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water; Setting.Mountain ]
        Trades = [ "dam keeper"; "estate agent"; "plasterer" ]
        See = "Ferns grow in a crack that runs down the dam from top to bottom, with slips of glass glued across it."
        Ask =
          "A slip of glass breaks whenever the crack widens, and the landowner has ordered the dam keeper to use something that bends."
        Needs = [] }
      { Name = "gorge rope slide"
        Map = PlaceKind.Water
        Land = Terrain.Rough
        Safe = false
        Hub = true
        Settings = [ Setting.Water; Setting.Mountain ]
        Trades = [ "rope keeper"; "pedlar"; "hook carver" ]
        See =
          "People cross high above the river hanging from a wooden hook, one at a time and mostly with their eyes shut."
        Ask =
          "The post on the far side has begun to lean, and the rope keeper slides over with his lunch every day to show that it has not."
        Needs = [] }
      { Name = "lake prison"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Water ]
        Trades = [ "prison governor"; "warder"; "goose keeper" ]
        See = "The prison fills its island to the edge, and geese on the shore scream at every boat that comes near."
        Ask = "A prisoner escaped by swimming the lake, then swam back and asked for a stronger door."
        Needs = [] }
      { Name = "wave-washed lighthouse"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "lighthouse keeper"; "engineer"; "supply rower" ]
        See = "The door is thirty feet up the tower, and winter waves still leave seaweed on the knocker."
        Ask =
          "The old keeper says that the rock moves in a gale, and an engineer has come to stay through the storms and prove him wrong."
        Needs = [] }
      { Name = "lifeboat house"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Safe = true
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "lifeboat rower"; "coxswain"; "ship owner" ]
        See = "The lifeboat sits at the top of a greased slope, pointing at the worst of the waves."
        Ask =
          "A captain saved in the last storm has sent the crew a bill for his cargo, and half of them say his ships can swim."
        Needs = [] }
      { Name = "pearl divers' raft"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "pearl diver"; "shell opener"; "knife seller" ]
        See =
          "Divers sink with a heavy stone in their arms, and an old woman on the raft hums one long note until each is back."
        Ask =
          "The best shells lie under a ledge where a huge octopus has moved in, and it has taken eleven knives and hurt nobody."
        Needs = [] }
      { Name = "ship breakers' beach"
        Map = PlaceKind.Open
        Land = Terrain.Rough
        Safe = false
        Hub = true
        Settings = [ Setting.Coast ]
        Trades = [ "ship breaker"; "nail sorter"; "customs sailor" ]
        See = "Old ships are sailed on to the sand at full speed and taken apart, down to the door handles."
        Ask =
          "The next to be broken is a ship that no customs boat ever caught, and somebody has offered double to sail her once more."
        Needs = [] }
      { Name = "lamp oil hulk"
        Map = PlaceKind.Building
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast; Setting.City ]
        Trades = [ "oil keeper"; "anchor smith"; "harbour watchman" ]
        See =
          "The ship that stores the town's lamp oil is moored far out by itself, and the crew go barefoot and eat cold dinners."
        Ask =
          "She has dragged her anchor in two gales, both times towards the town, and a new watchman has been caught with a pipe."
        Needs = [] }
      { Name = "upright wreck"
        Map = PlaceKind.Ruin
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "naval paymaster"; "wreck climber"; "boat owner" ]
        See =
          "A tall ship stands upright on the reef with her sails still set, and leans a little further after each gale."
        Ask = "The wages of a whole fleet are bolted to her cabin floor, and the paymaster on the beach cannot swim."
        Needs = [] }
      { Name = "eagle's sea tower"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "steeplejack"; "ship's navigator"; "harbour painter" ]
        See = "Sea eagles have built a nest as big as a hay cart over the white mark that ships steer by."
        Ask =
          "Every steeplejack sent up to shift the nest has come down without his ladder, and the next one is asking about armour."
        Needs = [] }
      { Name = "drift ice camp"
        Map = PlaceKind.Camp
        Land = Terrain.Rough
        Safe = false
        Hub = false
        Settings = [ Setting.Coast ]
        Trades = [ "ice fisher"; "camp cook"; "sled builder" ]
        See =
          "Fishers camp where the frozen sea meets the open water, with a boat tied beside every tent in case the ice parts."
        Ask = "A white bear keeps pace with the camp at a distance, and the cook has just admitted to feeding it."
        Needs = [] } ]
