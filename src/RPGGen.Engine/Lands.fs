/// Our lands as places to begin (docs/design/somewhere-new.md): 16 openings written by hand, one for each of 16 rows of
/// `Tables.Regions`, by whose Id they are known. In about a third the heroes live there, in a third they have just come, and in
/// a third they sit in an inn or a market. The words tell of three places near by; what goes on there is the planner's.
module RPGGen.Engine.Lands

open RPGGen.Core

let private artStyle =
    "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate"

let private hero name pronouns key concept looks now skills expertise : Setup.PcSpec =
    let array = Creation.suggested key |> Option.get
    let kit = Creation.kit key |> Option.get

    // The background's increase goes to the class's two best scores.
    let best =
        [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]
        |> List.sortByDescending (Sheet.score array)

    { Name = name
      Pronouns = Some pronouns
      Concept = concept
      Visual = looks
      Description = now
      Class = key
      Abilities = array |> Creation.increase best[0] 2 |> Creation.increase best[1] 1
      Skills = skills
      Expertise = expertise
      Gear = kit.Gear
      GoldGp = kit.GoldGp }

let private near name description visual there back : Setup.NearbyPlace =
    { Name = name
      Description = description
      Visual = visual
      WayThere = there
      WayBack = back }

/// `magic` goes on from "In this world, magic is" (QuestionPrompts.noMagicRule).
let private land
    id
    title
    genre
    magic
    limits
    (start, description, visual)
    nearby
    weather
    hour
    party
    : string * Setup.OpeningSpec =
    id,
    { Bible =
        { Title = title
          Genre = genre
          Tone = (Tables.Regions.regions |> List.find (fun row -> row.Id = id)).Tone
          Magic = magic
          Limits = limits
          ArtStyle = artStyle }
      StartName = start
      StartDescription = description
      StartVisual = visual
      Nearby = nearby
      Party = party
      Weather = weather
      StartMinutes = hour * 60
      Brief = None
      Given = []
      Land = None }

let private atHome =
    [ land
          "berry-bogs-of-the-one-sluice"
          "Whose Turn at Redwater"
          "bog-country mystery of water, jam and old bargains"
          "a matter of water, which keeps its word: a bargain made over it binds, and whoever breaks it has wet feet for life"
          "no spell moves more water than a bucket holds; nobody can be cursed twice"
          ("Sluice Green",
           "The village green beside the great wooden sluice, where two benches face each other and everybody knows which is theirs. The lane to the jam sheds smells of sugar. The House of Turns stands across the grass, and a punt lies ready on the ditch to the East Fields.",
           "village green beside a great wooden sluice with a wheel for four people, two benches face to face")
          [ near
                "The Jam Sheds"
                "Long steaming sheds where berries are boiled in copper pans as wide as a cart and stirred with oars."
                "steaming sheds with wide copper pans, boilers stirring with oars, red jars"
                "the lane that smells of sugar"
                "the lane back to the green"
            near
                "The House of Turns"
                "One plain room with the red fields painted on its wall, and a small cork boat on a hook for each farm."
                "room with one wall a painted map of red fields, small cork boats on hooks"
                "straight across the grass"
                "back across the grass"
            near
                "The East Fields"
                "Flooded fields where the ripe berries float in one red sheet and pickers draw them in with a rope of planks."
                "flooded field covered in red berries, pickers in high boots pulling a rope of planks"
                "a punt along the east ditch"
                "the punt back along the ditch" ]
          "low sun and a thin white mist on the water"
          8
          [ hero
                "Odda"
                Pronouns.She
                "druid"
                "a human druid who has kept the ditches of Redwater clean for forty years; she lives over the jam sheds, and is owed fourteen jars by people who hope she has forgotten"
                "broad woman of sixty-one, brown weathered face, white hair pinned under a straw hat, green waxed coat, bare muddy feet"
                "sitting on her own bench, wringing out a sock"
                [ Nature; Medicine ]
                []
            hero
                "Corrie"
                Pronouns.They
                "fighter"
                "a halfling fighter from the dry onion farm, home since spring after six years of soldiering; they can turn the sluice wheel alone, and have been asked not to"
                "sturdy young halfling with cropped black curls, dark brown skin, a broken nose, old mail under a patched yellow scarf"
                "eating an onion like an apple"
                [ Athletics; Perception ]
                [] ]
      land
          "ladder-town-in-the-quarry"
          "The Ladders of Marrowmount"
          "quarry-town adventure on the ledges of a marble pit"
          "asleep in marble: a carved likeness has a little of whoever it shows"
          "no flying; a broken carving has no magic left"
          ("Middle Ledge",
           "A broad marble ledge half way down the quarry, where forty painted ladders meet between the inn tables. The longest ladder goes up to the carts of Rim Market. At the north end hang the ropes to the cutting face, and two ladders down lies the Unpaid Yard, full of statues and washing.",
           "broad marble ledge with forty painted ladders, inn tables, a deep pit below")
          [ near
                "Rim Market"
                "A market of carts and cranes along the edge of the pit, where everything is sold by the basket and lowered on a rope."
                "carts and cranes at the edge of a huge white quarry, baskets on ropes"
                "the longest ladder, up"
                "the longest ladder, down"
            near
                "The Cutting Face"
                "A sheer white wall where cutters hang in rows on ropes and tap out blocks as big as wardrobes."
                "sheer white marble wall, cutters hanging on ropes"
                "the ropes at the north end"
                "back along the ropes to the ledge"
            near
                "The Unpaid Yard"
                "A yard of marble statues that nobody came to pay for, with washing lines strung from arm to arm."
                "rows of weathered marble statues with washing lines between them"
                "two ladders down, past the washing"
                "two ladders up to the ledge" ]
          "bright and windy, with white dust in the air"
          11
          [ hero
                "Marn"
                Pronouns.She
                "barbarian"
                "a dwarf barbarian who hauls stone on the north ropes and was born on this ledge; she knows each rung that creaks, and sings as she climbs so that people below can move their dinner"
                "very broad dwarf woman of forty-four, white dust in her red plaits, freckled bare arms, leather harness, chalked hands"
                "leaning back in her chair over a drop of ninety feet"
                [ Athletics; Survival ]
                []
            hero
                "Iven"
                Pronouns.He
                "cleric"
                "a human cleric who blesses the ropes and sets the bones of people who fell off them; he came for one winter eight years ago, and still will not use the third ladder"
                "thin man of thirty-three, light brown skin, shaved head, large ears, grey robe tucked into climbing boots, a coil of blue rope"
                "holding on to the table with one hand"
                [ Medicine; Insight ]
                [] ]
      land
          "ship-breakers-port"
          "The Last Harbour of Keelmarket"
          "harbour intrigue in a town built from broken ships"
          "the luck that ships keep: old timber holds the oaths and curses sworn aboard, and hull readers sell what they hear in it"
          "nothing made of new wood holds magic; no spell raises a wreck"
          ("Upturned Street",
           "A street of old ships turned over to make houses, with round windows, and smoke coming out along the keels. It runs down to the Nail Market under its great beams. A plank road goes out over the mud to the Breaking Beach, and steps with a rope for a rail climb to the Dry Dock Inn.",
           "street of houses made from ships' hulls turned over, round windows, smoke")
          [ near
                "The Nail Market"
                "A roofed market of old ship's nails in heaps, where straighteners tap at small anvils and shout their prices."
                "crowded market of old nails in heaps, straighteners at small anvils, ship timbers overhead"
                "the lane downhill under the keels"
                "the lane uphill under the keels"
            near
                "The Breaking Beach"
                "Grey mud where great ships stand half taken apart, and oxen walk in a ring to turn the winch."
                "great wooden ships on grey mud, half taken apart, oxen turning a winch"
                "the plank road over the mud"
                "the plank road back to the houses"
            near
                "The Dry Dock Inn"
                "A tall inn built of five ships' decks, with a balcony where old captains share one telescope."
                "tall lodging built of ship decks, old captains on a balcony with a telescope"
                "the steps with a rope for a rail"
                "down the steps by the rope" ]
          "a grey morning, with a warm wind that smells of tar"
          10
          [ hero
                "Tovey"
                Pronouns.They
                "bard"
                "a human bard born in a captain's cabin that lies upside down in this street; they collect the songs of ships that come here to be broken, and know six hundred verses about bad food"
                "lanky person of thirty, olive skin, long black hair tied with tarred string, wide striped trousers, a lute hung with ship's tags"
                "tuning a string to the creak of a door"
                [ Performance; Persuasion; History ]
                []
            hero
                "Halda"
                Pronouns.She
                "fighter"
                "an orc fighter who was mate of three ships and then helped to break up all three; she kept a plank of each, and is building a very small boat in her front room"
                "heavy orc woman of fifty, grey-green skin, one short tusk, white cropped hair, blue sailor's coat over mail, sawdust on her sleeves"
                "planing a board across her knees"
                [ Athletics; Intimidation ]
                [] ]
      land
          "raft-town-on-the-kelp"
          "Eight Streets on the Water"
          "sea-town intrigue on rafts tied together over kelp"
          "in knots: a bargain, a wind or a grudge can be tied, and whoever unties it lets it go"
          "no magic breathes for people under water; a cut knot is only a cut rope"
          ("Knot Square",
           "The great raft square of the town, where eight floating streets are tied on by eight knots as big as haystacks. Two gangplanks lead over the first street to the kelp barns. The ferry raft rides out to Ebb Market when the tide pulls it, and past the edge the Kelp Fields lie gold on the sea.",
           "great raft square with eight huge knotted ropes leading to eight floating streets")
          [ near
                "The Kelp Barns"
                "Tall airy sheds on a raft of their own, hung from roof to floor with brown curtains of drying kelp."
                "tall airy sheds on a raft, long brown curtains of drying kelp"
                "the first street, over two gangplanks"
                "over the two gangplanks to the square"
            near
                "Ebb Market"
                "A market raft at the end of a rope a mile long, with bright awnings and boats tied up all round it."
                "market raft at the end of a long rope on open water, bright awnings"
                "the ferry raft along the mile of rope"
                "the ferry raft hauled home along the rope"
            near
                "The Kelp Fields"
                "Gold-brown kelp so thick on the water that cutters walk about on it with boards tied to their feet."
                "thick golden-brown kelp on the sea's surface, cutters walking with boards on their feet"
                "off the edge, with boards on one's feet"
                "back over the kelp to the edge of the square" ]
          "blue sky, a slow swell, and gulls"
          14
          [ hero
                "Fitch"
                Pronouns.They
                "rogue"
                "a human rogue who unties things for a living: nets, knots and now and then a marriage; they keep their house moored exactly as far from their sister's as both can bear"
                "small quick person of thirty-five, sunburnt, sandy hair cut with a knife, rope-scarred fingers, a vest with twenty pockets"
                "picking at a knot that belongs to somebody else"
                [ SleightOfHand; Acrobatics; Persuasion; Perception ]
                [ SleightOfHand; Perception ]
            hero
                "Garrow"
                Pronouns.He
                "cleric"
                "a dwarf cleric who keeps the town's sea shrine and has never learned to swim; in seventy years on the water nobody has noticed"
                "round dwarf man of seventy-two, brown bald head, white beard in a fishing net, oilskin robe, a cork float on a cord"
                "standing in the exact middle of the raft"
                [ Religion; Persuasion ]
                [] ]
      land
          "tide-farms-and-drowned-lane"
          "The Isles of Halfday"
          "tidewater mystery among low farming islands"
          "small and salt-bound: charms are drawn in wet salt and hold from one tide to the next"
          "nothing magical outlasts two tides; nobody can command the sea"
          ("Causeway Green",
           "A low green village where each house keeps a boat on one side and a cart on the other, and the lane runs straight down into the sea. Oyster Steps lie along the shore, past the last carts. The north lane goes over the wet sand to Woolholm, and a rowing boat goes out to the Turning Lamp.",
           "low green island village, each house with a boat on one side and a cart on the other, wet lane into the sea")
          [ near
                "Oyster Steps"
                "Broad stone steps that go down into the water, each with its own price painted on it and baskets of oysters to match."
                "broad stone steps going down into the sea, prices painted on each, baskets of oysters"
                "the shore path past the last carts"
                "the shore path back to the green"
            near
                "Woolholm"
                "A low windy island where the sheep stand in the surf and look pleased with it."
                "low windy island, sheep standing in the surf, a crooked new fence"
                "the north lane, over the wet sand"
                "the north lane back over the sand"
            near
                "The Turning Lamp"
                "A small house on a moored raft with a tall lamp on its roof, all of it turning slowly on one chain."
                "small house on a moored raft with a tall lamp, turning on its chain"
                "a rowing boat from the green"
                "the rowing boat back to the green" ]
          "a mild wind, high cloud, and the tide half out"
          9
          [ hero
                "Merrin"
                Pronouns.They
                "wizard"
                "a halfling wizard who writes the tide table that all the islands live by; it has never been wrong, and only they know how much of it is guessed"
                "neat halfling of thirty-one, golden-brown skin, round spectacles mended with wire, ink on their chin, blue wool robe wet to the knee"
                "checking the sea against a small notebook"
                [ Nature; Investigation ]
                []
            hero
                "Brida"
                Pronouns.She
                "ranger"
                "a human ranger who walks the wet lanes at low water and brings home sheep, carts and visitors; she has outlived two husbands, and knows by name each cart that the sea has kept"
                "long-legged woman of sixty-six, deep brown skin, long grey locks, a red cap, sealskin coat, a tall staff notched in feet"
                "wringing sea water out of her red cap"
                [ Survival; AnimalHandling; Perception ]
                [] ]
      land
          "cider-valley-cellars"
          "The Cellars of Merrow Vale"
          "orchard-country comedy of feuds, cider and joined cellars"
          "of the kitchen and the orchard: grafts, brews and promises sworn on a tree, which the tree remembers"
          "no magic for war; the dead stay buried under their own trees"
          ("Pressing Yard",
           "A busy farm yard over deep cellars, with one giant press and a queue of apple carts that nobody quite agrees about. A lane between the orchards goes to the old tree at Applecourt. The south lane hums all the way to the Bee Wall, and a gate of odd wood opens on Grafters' Hill.",
           "busy farm yard with one giant wooden cider press, carts of red apples in a queue")
          [ near
                "Applecourt"
                "A ring of benches under one huge old apple tree, where the valley holds its court and eats its lunch."
                "huge old apple tree with benches in a ring round it, a judge's chair, fallen apples"
                "the lane between the orchards"
                "the orchard lane back to the yard"
            near
                "The Bee Wall"
                "A warm brick wall a mile long, with a painted hive in each of its hollows."
                "mile-long sunny brick wall with painted hives in its hollows"
                "the south lane, toward the humming"
                "the south lane, toward the press"
            near
                "Grafters' Hill"
                "A steep hill of experiments, where one branch may carry apples, plums and something that has no name yet."
                "steep hillside of strange trees with three colours of fruit on one branch"
                "the path through the gate of odd wood"
                "down the hill and out by the odd gate" ]
          "warm and golden, with wasps"
          15
          [ hero
                "Rosamund"
                Pronouns.She
                "druid"
                "a human druid who grafts fruit trees and is cousin to both sides of most quarrels in the valley; she has sworn eleven promises on trees, and walks the long way round past two of them"
                "plump woman of thirty-seven, rosy pale skin, brown hair full of twigs, green apron with a grafting knife, purple-stained hands"
                "splitting an apple to look at its pips"
                [ Nature; Insight ]
                []
            hero
                "Thorold"
                Pronouns.He
                "paladin"
                "a dwarf paladin who came to keep the peace at one harvest and married into the valley; he is a widower now, looks after the queue at the press, and has been seen to weep at good cider"
                "square dwarf man of ninety, tan skin, grey beard parted in two, polished old mail, a sprig of apple leaves in his belt"
                "walking up and down the line of carts with his hands behind him"
                [ Persuasion; Insight ]
                [] ] ]

let private justCome =
    [ land
          "city-on-the-bridge"
          "Neither Bank"
          "river-city intrigue on one enormous bridge"
          "tied to the banks: a spell holds near either end of the bridge, and fails where nobody can say which side they are on"
          "no magic works below the water line; no spell can tell whose the city is"
          ("Left Gate",
           "The stone gate where the road ends and the great bridge begins, with a customs table, a flag and a bored brass band. The street runs on over the river between tall houses to the market at Middle Arch. A crane marks the tavern called the Hoist, and small mills turn on the roofs of Windmill Row.",
           "stone gate with a customs table, a flag and a bored brass band")
          [ near
                "Middle Arch"
                "A narrow market street on the highest arch of the bridge, with tall houses on both sides and one cart that is stuck."
                "crowded narrow market street on a great bridge, tall houses both sides, one stuck cart"
                "the street out over the river"
                "the street back to the bank"
            near
                "The Hoist"
                "A tavern with a hole in its floor, through which its beer, its fish and some of its guests come up by crane."
                "tavern with a hole in its floor, a crane and a hanging crate, river below"
                "along the street to the crane"
                "along the street to the gate"
            near
                "Windmill Row"
                "A row of small windmills on the crowded roofs, with plank paths between them and flour on everything."
                "small windmills on crowded roofs, plank paths between them"
                "up any stair to the roofs"
                "down a stair to the street" ]
          "a fresh wind up the river and quick clouds"
          12
          [ hero
                "Joss"
                Pronouns.He
                "bard"
                "a human bard born on the bridge and gone for twenty years; he has come back to see who remembers him, and the brass band is playing his one famous tune, too slowly"
                "stout man of forty-six, dark brown skin, silver-streaked beard, plum velvet coat worn at the elbows, a travel-stained lute case"
                "tapping the right speed on the customs table"
                [ Performance; Persuasion; Deception ]
                []
            hero
                "Ketterin"
                Pronouns.She
                "wizard"
                "a gnome wizard who draws bridges for a living and has walked ten days to measure this one; she uses her own string, because she trusts nobody else's numbers"
                "tiny gnome woman of eighty, wrinkled brown face, white hair in a bun stuck with pencils, long grey coat, a ball of knotted string"
                "pacing out the gate, heel to toe"
                [ Investigation; History ]
                [] ]
      land
          "cheese-caves-and-herd-lift"
          "Over the Edge at Highmilk"
          "high-pasture adventure above and inside a great cliff"
          "slow and homely: bells, wax and salt carry charms, and beasts feel them before people do"
          "no spell lasts after the milk has soured; no talking beasts"
          ("Liftyard",
           "The cliff-top yard where the great wooden lift has just come up, with cows, crates and travellers all on one floor. Behind the lift house the bells of Cowbell Street ring in the wind. Gates lead out to the Tasting Strips, and a herders' path goes over the pasture to the Horn Huts.",
           "cliff-top yard with a vast wooden lift floor full of cows, thick ropes and water barrels")
          [ near
                "Cowbell Street"
                "A short street hung with bronze bells of all sizes, where a buyer brings the cow along to try them."
                "short street hung with rows of bronze bells of every size"
                "the street behind the lift house"
                "round the lift house to the yard"
            near
                "The Tasting Strips"
                "Long strips of grass, each a different green, with a painted board that says what the milk will taste of."
                "long strips of different green, each with a painted board and a gate"
                "through the gates above the cliff"
                "through the gates to the yard"
            near
                "The Horn Huts"
                "Small wooden huts on the far slopes, where herders talk to each other all day on very long horns."
                "small wooden huts on far green hillsides, a herder blowing a very long horn"
                "the herders' path over the pasture"
                "the herders' path back to the cliff" ]
          "clear and cold, with snow on the far peaks"
          10
          [ hero
                "Pell"
                Pronouns.They
                "monk"
                "an elf monk from a silent house, sent up the cliff to buy it a new bell; they have leave to talk for one summer, and are enjoying it very much"
                "slight elf with pale gold skin, a shaved head, long eyebrows, undyed wool robe with a rope belt, walking sandals and thick red socks"
                "telling a cow their whole life"
                [ Insight; Acrobatics ]
                []
            hero
                "Dorrin"
                Pronouns.He
                "paladin"
                "an orc paladin whose saint looks after farm beasts; he goes from village to village to help at hard calvings, comes from flat country, and has never met a cow he could not calm"
                "huge young orc man, moss-green skin, long black braid, kind heavy face, plain mail under a leather apron, a coil of soft rope"
                "letting a calf chew his sleeve"
                [ Medicine; Athletics ]
                [] ]
      land
          "college-warm-tunnels"
          "The Eleven Colleges of Aldermoot"
          "winter intrigue in a quarrelling college town"
          "learned and argued over: a spell works only when its caster can defend it aloud, so every mage is a debater"
          "nobody can read minds; no spell makes heat, so all the colleges share one furnace"
          ("The Debating Steps",
           "Broad snowy steps between tall colleges, where the coach has just set down its passengers in the middle of somebody's argument. The Lending House stands across the square, under the clock. An alley that smells of supper leads to Crumb College, and skaters go by on the canal called Skate Street.",
           "broad snowy stone steps between tall colleges, a crowd in patched gowns")
          [ near
                "The Lending House"
                "A tall library where the books are chained to the desks and the readers are wrapped in blankets."
                "tall library with books chained to desks, frost on the windows"
                "across the square under the clock"
                "across the square to the steps"
            near
                "Crumb College"
                "The smallest and shabbiest college, with the best kitchen, and a wall that students from the others climb at supper."
                "small shabby college with a warm lit kitchen, students climbing over its wall"
                "the alley that smells of supper"
                "the alley back to the steps"
            near
                "Skate Street"
                "A frozen canal between old houses, with lanes for the fast and the slow and lanterns on poles."
                "frozen canal between old houses, skaters in lanes, lanterns on poles"
                "down the bank at the foot of the steps"
                "up the bank to the steps" ]
          "light snow and hard frost"
          16
          [ hero
                "Barnaby"
                Pronouns.He
                "sorcerer"
                "a gnome sorcerer whose magic stops here as soon as somebody asks him how it works; he has come to study, with one good coat and six of his grandmother's pies"
                "round-faced young gnome man, ruddy skin, a shock of orange hair, an overlong brown coat, a basket under one arm"
                "wondering whether anybody would like a pie"
                [ Persuasion; Arcana ]
                []
            hero
                "Maud"
                Pronouns.She
                "monk"
                "a human monk who taught wrestling to princes until she was tired of princes; two colleges here have offered her the same post, and each thinks that she has accepted"
                "lean woman of fifty-five, brown skin, iron-grey plait, flat scarred knuckles, quilted black coat, all her things in one neat roll"
                "reading two short letters side by side"
                [ Athletics; History ]
                [] ]
      land
          "slate-mountain-cartway"
          "The Slate Choirs of Harrowslate"
          "hill-country adventure among slate towns and a deep quarry"
          "a matter of song: a true note can wake slate, open it or crack it; singers are licensed as carefully as powder men"
          "no flying; no spell lasts longer than the breath that sang it"
          ("Railfoot",
           "A wet grey town at the bottom of the hill, where the road ends and wooden rails begin, and ponies look out of the last cart. Up the street is the round roof of Four Hundred Hall. Chisels ring in the splitting sheds beside the yard, and the rails go on up Bess's Incline into the cloud.",
           "wet grey town at the bottom of a hill, wooden rails, slate roofs and fences, ponies in a cart")
          [ near
                "Four Hundred Hall"
                "A great round hall of dark slate with a seat for each of four hundred singers, where a whisper goes all the way round."
                "great round hall of dark slate, tiers of benches, narrow windows, rain outside"
                "up the wet street to the hall"
                "down the wet street to the rails"
            near
                "The Splitting Sheds"
                "Long open sheds where splitters on low stools turn one block of slate into thirty sheets, and talk all the time."
                "long open sheds, stacks of thin grey slates, splitters on low stools with chisels"
                "the yard road beside the rails"
                "the yard road back to the town"
            near
                "Bess's Incline"
                "A slope too steep for ponies, where the carts go up and down on wooden rails by one brake at the top."
                "steep wooden rails up a bare hill, a brake lever and a small hut at the top"
                "up the steep rails"
                "down beside the steep rails" ]
          "steady fine rain"
          13
          [ hero
                "Ottoline"
                Pronouns.She
                "paladin"
                "a tiefling paladin whose order has a leaking roof and sent her to ask the price of slate; she would rather mend it herself, and has brought her own hammer"
                "tall tiefling woman of forty-five, dusky red skin, short curled horns, black hair in a net, wet mail, a very large umbrella"
                "holding the umbrella over a pony"
                [ Persuasion; Religion ]
                []
            hero
                "Linnet"
                Pronouns.They
                "wizard"
                "a human wizard who has twice failed the test for a singer's licence in other towns; they say that they have come for the damp air, which is good for the throat"
                "slim person of twenty-six, freckled light skin, fair hair stuck flat by rain, three scarves, a satchel of sheet music"
                "humming, and stopping when anybody looks round"
                [ Arcana; Insight ]
                [] ]
      land
          "hanging-houses-cave"
          "Windfall and Chandelier"
          "cavern-city comedy of the rich above and the poor below"
          "a matter of height: charms made on the roof only hold while they hang, and what falls has lost its spell"
          "nobody can fly or float; nothing that has fallen can be charmed again"
          ("Basket Square",
           "A square on the floor of a vast cave, where the road from outside comes in and forty baskets on ropes go up into the dark. High overhead shine the hanging houses of Chandelier Row. A street of dented roofs leads to Windfall Market, and hammering comes from the Chain Works.",
           "cavern floor square with forty baskets on ropes going up into the dark, lamps far above")
          [ near
                "Windfall Market"
                "A market with very thick roofs, which sells whatever has dropped from the houses above, mended or in pieces."
                "market stalls with thick roofs on a cave floor, broken fine crockery for sale"
                "the street with the dented roofs"
                "the dented street back to the baskets"
            near
                "The Chain Works"
                "A forge as big as a church, where the chains that hold up half the city are made one link at a time."
                "forge hall, huge new chains, glowing iron"
                "toward the hammering"
                "away from the hammering, to the square"
            near
                "Chandelier Row"
                "A line of fine houses hung from the roof of the cave on chains, with a net under each doorstep."
                "elegant houses hung in a line from a cave roof on chains, nets under the doorsteps"
                "the basket with the cushion, up"
                "the basket with the cushion, down" ]
          "cool still air that smells of lamp oil"
          11
          [ hero
                "Hollis"
                Pronouns.They
                "fighter"
                "a goliath fighter who hates heights and left the mountains to live in a cave; nobody had told them that the better half of this town hangs from the ceiling"
                "enormous person with stone-grey skin and dark markings, bald, thirty-four, mended mail, a tiny bundle on a stick"
                "looking up, and then quickly at their boots"
                [ Athletics; Insight ]
                []
            hero
                "Cassimer"
                Pronouns.He
                "rogue"
                "an elf rogue who mends clocks and opens whatever has stuck; a letter has promised him work here, at an address that is either very high up or written upside down"
                "narrow elf man, dark skin, white hair tied back, long clever hands, moss-green coat, a brass eyeglass on a ribbon"
                "turning a letter the other way up"
                [ SleightOfHand; Investigation; Deception; Perception ]
                [ SleightOfHand; Investigation ] ] ]

let private atAnInn =
    [ land
          "charcoal-forest"
          "The Fires of Oldcoppice"
          "smoky forest folk tale of old manners and buried villages"
          "owned by fires and trees, which must be asked politely; a fire remembers who lit it"
          "iron stops every charm; nothing here grants wishes"
          ("The Good Evening",
           "A low forest inn, where guests say good evening to the hearth before they say it to the landlady. From the door you can see the smoking turf domes of Burners' Ring. The sled track goes down to the sawyers of Sawpit, and a forester's path leads off to the Numbered Oaks.",
           "low forest inn of curved boards, wide hearth, smoke-dark beams, long tables, lamplight")
          [ near
                "Burners' Ring"
                "A clearing where twelve turf domes smoke day and night, and a burner sits by each on a one-legged stool."
                "clearing with twelve smoking turf domes, a figure on a one-legged stool beside each, dusk"
                "out of the door and toward the smoke"
                "back toward the lit windows of the inn"
            near
                "Sawpit"
                "A small village of houses made from the boards that nobody would buy, so that no wall is quite straight."
                "small village of houses made from odd curved boards, a saw pit in the middle"
                "the sled track to the smell of sawdust"
                "the sled track up to the inn"
            near
                "The Numbered Oaks"
                "A stand of huge old oaks, each with a small brass number, polished by whoever passes."
                "ancient oaks, each with a small brass number plate, mist"
                "the forester's path, by the brass plates"
                "the forester's path back to the inn" ]
          "a still, cool evening with smoke lying low"
          18
          [ hero
                "Edrick"
                Pronouns.He
                "ranger"
                "a human ranger who carries letters between the forest villages; he reads them aloud to people who cannot read, and has learned to say bad news slowly"
                "wiry man of fifty-two, tawny skin, grey stubble, a crooked smile, brown hooded coat, a flat leather bag of letters"
                "sorting letters by the light of the hearth"
                [ Survival; Insight; Perception ]
                []
            hero
                "Ansa"
                Pronouns.They
                "sorcerer"
                "a tiefling sorcerer who gives off sparks when they laugh; they work in the inn's kitchen for their bed, and have said sorry to each fire in the house by name"
                "thin tiefling of nineteen, plum-coloured skin, small straight horns, singed white hair, a scorched apron over a green shirt"
                "carrying soup and trying not to be amused"
                [ Persuasion; Arcana ]
                [] ]
      land
          "valley-of-the-long-bones"
          "The Old Dear of Ribbonvale"
          "gentle strange farm-country tale under a giant skeleton"
          "the gift of the bones: things planted, buried or promised near them grow"
          "nobody can speak with the bones and be answered in words; no spell harms them"
          ("The Left Eye",
           "An inn in the left eye hole of a skull as big as a hill, with a stove, a round window and a view. Stairs go down inside the bone to Skull Hall, where the town meets. The head lies turned, so the window looks back on Rib Road under its white arches, and on the green Finger Farms.",
           "cosy round inn room inside the eye hole of an enormous skull, iron stove, curved bone walls, one great round window")
          [ near
                "Skull Hall"
                "The town's hall, inside the great skull, with benches in rows and warm lamps hung from the bone."
                "town hall inside an enormous skull, one window in the right eye hole, benches, warm lamps"
                "down the stairs inside the bone"
                "up the stairs inside the bone"
            near
                "Rib Road"
                "A road that runs under giant ribs like the arches of a church, with a farm bell hung on each."
                "road under giant ribs like church arches, a farm bell on each"
                "out through the jaw and down the road"
                "up the road and in through the jaw"
            near
                "The Finger Farms"
                "Five long low mounds in the shape of a fan, green with early barley."
                "long low mounds in a fan shape, early green barley"
                "the farm track across the valley"
                "the farm track back toward the skull" ]
          "a soft spring morning after rain"
          9
          [ hero
                "Wilmot"
                Pronouns.He
                "rogue"
                "a human rogue who has retired from other people's houses and taken the small room over the stove; he mends locks for the town now, and tells people which of them are no good"
                "tall stooped man of sixty-eight, light brown skin, white side-whiskers, darned grey jersey, soft shoes, long clean hands"
                "oiling a padlock on a sheet of newspaper"
                [ Stealth; SleightOfHand; Investigation; Insight ]
                [ Stealth; SleightOfHand ]
            hero
                "Sunniva"
                Pronouns.She
                "warlock"
                "a dragonborn warlock whose patron is a very old river that asks only for news; she stops at inns to collect some, and reads it aloud to the first water she comes to"
                "tall dragonborn woman of twenty-seven, copper scales, amber eyes, blue travelling cloak with a wet hem, a fat notebook on a string"
                "writing down what the next table is saying"
                [ History; Investigation ]
                [] ]
      land
          "caravan-that-never-left"
          "The Town of Tomorrow Morning"
          "desert comedy and mystery in a caravan that never left"
          "carried on roads: charms are bells, maps and packed bags, and they are strongest for people who are going somewhere"
          "no magic brings water; nobody can be moved from place to place by a spell"
          ("Saddle Street",
           "A market street of striped tents, with camel saddles for counters and rolled beds for seats. At its top is the Great Awning, where the caravan master reads out the plan to leave. The camel lines lie the other way, by the dunes, and old carts stand on bricks in Wheelhouse Row.",
           "street of tents with camel saddles for counters, spice heaps, rolled beds for seats")
          [ near
                "The Great Awning"
                "A huge striped awning where the caravan master reads the order of march from a scroll, and people cheer and fill their cups."
                "huge striped awning on the sand, a man reading from a scroll, a cheering crowd with cups"
                "the lane of striped tents, toward the cheering"
                "the lane of striped tents, toward the spices"
            near
                "The Camel Lines"
                "Long rows of camels at the edge of the dunes, loaded with nothing, chewing."
                "long rows of resting camels at the edge of dunes, evening light"
                "toward the smell and the bells"
                "back toward the striped tents"
            near
                "Wheelhouse Row"
                "The oldest corner of the camp, where carts stand on bricks and have grown porches and upstairs rooms."
                "old carts raised on bricks with porches and upstairs rooms, wheels over the doors"
                "past the tents to the oldest corner"
                "past the porches to the market" ]
          "dry heat, with a little wind off the dunes"
          17
          [ hero
                "Nerith"
                Pronouns.She
                "ranger"
                "an elf ranger hired to guide this caravan on a journey that has not begun; that was twelve years ago, she is paid each week, and her boots are as good as new"
                "tall elf woman, bronze skin, long dark hair under a sand-coloured headcloth, sun lines round her eyes, spotless high boots"
                "trying on a hat for a road she does not expect to see"
                [ Survival; Nature; Perception ]
                []
            hero
                "Cobb"
                Pronouns.He
                "barbarian"
                "a goliath barbarian who carries other people's trunks and guesses from the weight what is inside; he is right more often than they like"
                "giant young man with sandstone-coloured skin, a shaved head, blue tattooed forearms, a red sash, a leather pad on one shoulder"
                "sitting on two saddles, weighing a small box in his hand"
                [ Athletics; Perception ]
                [] ]
      land
          "mushroom-terraces-rented-light"
          "The Lamps of Dimmerhold"
          "underground farm-country mystery where light is rented"
          "made of light: it lasts as long as a lamp burns and belongs to whoever paid for the hour"
          "no magic in the dark; nobody here has seen the sun"
          ("Halfway Market",
           "A dim market on a terrace under the rock, where each stall has one rented lamp and a knotted string along its edge for the fingers. The marked string leads up to the Lamp House, where light is paid for by the hour. A drier path goes on to the Great Caps, and a long ladder climbs to the Bat Loft.",
           "dim market stalls with knotted strings along their edges, one lamp each")
          [ near
                "The Lamp House"
                "A tall room of shelves with hundreds of glass lamps, where a clerk writes down who has which and for how long."
                "tall room of shelves with hundreds of glass lamps, a clerk at a desk"
                "along the marked string, up"
                "along the marked string, down"
            near
                "The Great Caps"
                "Beds of mushrooms as wide as cartwheels, and people who eat their dinner underneath them."
                "rows of mushrooms as wide as cartwheels, people sitting beneath"
                "the drier path past the market"
                "the drier path back to the stalls"
            near
                "The Bat Loft"
                "The roof of the cavern, thick with bats, where scrapers go along narrow ledges with baskets."
                "cavern roof thick with bats, narrow ledges, scrapers with baskets"
                "the long ladder to the roof"
                "the long ladder down to the market" ]
          "cool and damp, with a slow drip from the roof"
          12
          [ hero
                "Dib"
                Pronouns.They
                "druid"
                "a gnome druid who saves their one rented lamp for magic and knows each of their mushroom beds by its smell; they come to market for salt, string and gossip"
                "small stooped gnome of ninety, chalk-pale skin, huge dark eyes, grey hair to the waist, a coat with string tied to each button"
                "smelling the salt before they pay for it"
                [ Nature; Perception ]
                []
            hero
                "Marrec"
                Pronouns.He
                "warlock"
                "a dwarf warlock whose patron is the small flame in his lamp; it likes a good joke, he told it his last one a month ago, and he comes to market to buy more"
                "stocky dwarf man of fifty-seven, umber skin, black beard tied in three, leather coat with brass buttons, a dented lamp at his chest"
                "paying a mushroom seller two coppers for a joke"
                [ Arcana; Deception ]
                [] ]
      land
          "city-of-painted-streets"
          "Nine Theatres of Vellamy"
          "theatre-city intrigue where half the streets are scenery"
          "stagecraft that goes a little too far: an illusion holds for as long as somebody is watching"
          "no illusion can hurt or heal; nothing false survives a knock"
          ("The Seven Doors",
           "A crowded inn with seven doors, three of them painted on, where actors come to eat between plays. Outside lies Ticket Square with its queue and its playbills. One turning leads to Canvas Street, which looks a little too good, and past the tinsmiths the thunder workshop rumbles.",
           "crowded theatre inn, many doors in one wall, actors in half costume at long tables, playbills on the beams")
          [ near
                "Ticket Square"
                "A busy square where the ticket sellers stand on boxes and act the best part of each play, to sell the rest."
                "busy city square with a long queue, ticket sellers acting on boxes, playbills everywhere"
                "out of the front door, a real one"
                "in at the inn's front door"
            near
                "Canvas Street"
                "A street of painted cloth houses on wooden frames, with painted shadows and one real flower pot."
                "street of painted cloth houses on wooden frames, painted shadows, one real flower pot"
                "the turning that looks too good"
                "out from behind the painted houses, to the inn"
            near
                "The Thunder Workshop"
                "A long workshop that makes weather: iron balls in gutters for thunder, and trays of dried peas for rain."
                "workshop with long wooden gutters, iron balls and trays of dried peas"
                "follow the noise, past the tinsmiths"
                "past the tinsmiths, toward the smell of dinner" ]
          "a fine evening, with paint drying in the air"
          18
          [ hero
                "Perpetua"
                Pronouns.She
                "bard"
                "a dragonborn bard who came to the city to play queens and has so far played two dragons and a stove; she has kept all three playbills"
                "graceful young dragonborn woman, pearl-white scales, violet eyes, a paper crown, a yellow gown pinned up over walking boots"
                "straightening her paper crown in the back of a spoon"
                [ Performance; Acrobatics; Deception ]
                []
            hero
                "Ambry"
                Pronouns.They
                "warlock"
                "a human warlock who whispers forgotten lines from a box below the stage; their patron is an audience that nobody else can see, and it claps at odd times"
                "pale stooped person of forty-eight, short grey hair, dust on black velvet, ink-blue gloves, a candle stub behind one ear"
                "whispering the next word to somebody who has lost it"
                [ Deception; Arcana ]
                [] ] ]

/// How a land's story begins.
type Start =
    | AtHome
    | JustCome
    | AtAnInn

let starts: (Start * (string * Setup.OpeningSpec) list) list =
    [ AtHome, atHome; JustCome, justCome; AtAnInn, atAnInn ]

/// The 16 openings, by the Id of their row in `Tables.Regions`.
let openings: Map<string, Setup.OpeningSpec> = starts |> List.collect snd |> Map.ofList

/// Which of these lands (key and title) a surprise begins in, given the titles of the worlds already told, the newest first: any
/// that has not been told, and once all have been, the one told longest ago. Each counts the same, ours or known (#516).
let draw (rng: Rng) (told: string list) (lands: (string * string) list) : string =
    let lastTold (land: string) = told |> List.tryFindIndex (fun title -> Slug.ofName title = Slug.ofName land)

    let ages = lands |> List.map (fun (key, title) -> key, lastTold title)

    match ages |> List.filter (snd >> Option.isNone) with
    | [] -> ages |> List.maxBy snd |> fst
    | untold -> fst untold[rng.Next untold.Length - 1]
