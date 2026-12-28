/// Places off the road with something in the way, each with the place behind it (#459, docs/design/shut-ways.md). Written by
/// hand; nothing in play reads them yet.
module RPGGen.Core.Tables.ShutWays

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let private way deed gear text =
    { Deed = deed
      Text = text
      Gear = gear }

let shutWays: ShutWay list =
    [ { Id = "spouting-spring"
        Place = "spouting hot spring"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Settings = [ Setting.Mountain; Setting.Wild ]
        See =
          "A ledge path runs past a hole in the rock, and again and again boiling water leaps from the hole right across it. Beyond the spray is a row of stone bathtubs, each with a view of the valley."
        Effect = "the party can go past the hole without being scalded"
        Note =
          "The water leaps each time the pool inside the hole has filled, and then the hole is quiet for as long as it takes to walk ten steps. It always gurgles and falls silent just before it leaps. With big stones in the hole the water only splashes and does not reach across. A board, a wet hide or a shield held over the hole turns the water aside. Cold water poured in does nothing, for the rock is hot, and noise does nothing either. Above the path the cliff leans out and cannot be climbed."
        Clues =
          [ "The hole gurgles, falls silent for a breath, and only then does the water leap."
            "A loose stone has rolled into the hole, and the next leap is only half as high." ]
        Ways =
          [ way Deed.Wait [] "counts how long the hole stays quiet, and leads everybody past right after a leap"
            way Deed.Block [] "rolls the biggest loose stones into the hole until the water hardly comes, and goes by"
            way
                Deed.Cover
                [ "shield" ]
                "holds a shield slantwise over the hole, so that the water flies off into the valley while the others pass" ]
        Vain =
          [ "pours a skin of cold water into the hole to cool it, and walks past"
            "shouts at the hole to make the water leap early, and runs through the spray" ]
        Beyond = "row of stone bathtubs"
        BeyondMap = PlaceKind.Open
        BeyondSee =
          "The tubs are dry, and in one of them somebody has put a chair, a table and a game of draughts, half played."
        Find = "a draughts piece carved as a fat bather"
        Past =
          "Two old bathers played one game for nine summers, and the one who still lives keeps the other pieces in a sock."
        Needs = [] }
      { Id = "swarm-gate"
        Place = "walled pear orchard"
        Map = PlaceKind.Other
        Land = Terrain.Open
        Settings = [ Setting.Farm ]
        See =
          "A high wall runs round a pear orchard, and a swarm of bees as big as a sheep hangs on its only gate. Through the bars one sees a low house with barrels lying on its roof."
        Effect = "the party can get into the orchard without being badly stung"
        Note =
          "The gate is not locked, but its latch is under the swarm, so whoever opens it shakes the bees. They sting when they are struck, crushed or shaken about in the open. Smoke makes them sleepy. A dark, dry box, basket or bag held close under them is what they are looking for, and they move into it, or drop into it in one lump if the gate gets a single hard knock. The swarm flies off by itself the next morning. The wall is twelve feet high and smooth, with a pear tree close behind it that holds a rope. Songs, words and sweet things do not move them."
        Clues =
          [ "A few bees fly to a hollow in a dead pear tree, look into it, and come back."
            "Smoke drifts over from a field, and the humming on the gate drops to a murmur." ]
        Ways =
          [ way
                Deed.Light
                [ "tinderbox" ]
                "burns damp grass under the gate until the smoke has made the bees sleepy, and opens it slowly"
            way
                Deed.Lure
                []
                "holds an empty pack close under the swarm and knocks once on the gate, so that the bees drop into it in one lump"
            way
                Deed.Climb
                [ "rope" ]
                "gets up on the wall from a friend's shoulders and lets a rope down for the others" ]
        Vain =
          [ "beats the bees off the gate with a cloak"
            "smears honey on a tree close by and waits for the bees to go to it" ]
        Beyond = "perry press house"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "The barrels were put on the roof to dry in the sun, and swallows have since nested in most of them."
        Find = "a tasting book with its last pages in another hand"
        Past =
          "The old presser had lost all taste, and the kitchen boy who tasted for him now sells perry in town under the old man's name."
        Needs = [] }
      { Id = "seal-steps"
        Place = "cliff steps under seals"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Settings = [ Setting.Coast ]
        See =
          "Steps lead up from the beach to a signal house, and forty seals lie asleep on them, side by side, with the heaviest on the lowest step. Something in many colours hangs at every window above."
        Effect = "the party can go up the steps without being bitten"
        Note =
          "The seals lie there because the sun has warmed the stone. They follow fish, and they leave when the stone grows wet and cold. In the evening it cools by itself, and they all go. They bite whoever steps among them or touches them, and they are too heavy to drag. They have lived beside a signal gun for years, so no noise moves them. The cliff beside the steps is sheer and crumbles."
        Clues =
          [ "The one step in the shade has no seal on it."
            "The wind turns and brings a smell of herring from the nets, and a row of noses goes up." ]
        Ways =
          [ way Deed.Lure [ "fish" ] "throws fish down the beach, one after another, further from the steps each time"
            way Deed.Water [] "carries sea water up in a hat and pours it over the steps until the stone is cold"
            way
                Deed.Wait
                []
                "sits down on the beach until evening, when the stone has gone cold and the seals have left" ]
        Vain =
          [ "takes the heaviest seal by its flippers and drags it off the lowest step"
            "claps and yells from below until the seals make room" ]
        Beyond = "signal house"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "The colours are quilts, sewn from cut-up flags, and only the flag that means 'all is well' is still whole."
        Find = "a log of signals from ships that never sailed"
        Past =
          "The signaller made them up so that the post would not be closed, and she still draws a pension for them."
        Needs = [] }
      { Id = "floating-island"
        Place = "jetty by the reeds"
        Map = PlaceKind.Water
        Land = Terrain.Rough
        Settings = [ Setting.Water ]
        See =
          "A jetty ends in open water, and a stone's throw past it an island of reeds floats slowly about with a hut on it. Something made of black iron shows through the hut's open door."
        Effect = "the party can step on to the floating island"
        Note =
          "The island is a mat of roots, thick enough to walk on, and so light on the water that two people can pull it. The wind pushes against the hut as if it were a sail, so the island goes to and fro, and now and then it bumps against the jetty. The water is deep and cold with a soft floor: nobody can wade, but anybody who swims can cross. The boards of the jetty are loose and would make a raft. A hook or a loop holds well in the roots. Paddling with hands from the jetty and calling to it do nothing."
        Clues =
          [ "The posts of the jetty are rubbed bare on the side towards the island."
            "A gust fills the hut's open door, and the whole island turns and comes closer." ]
        Ways =
          [ way
                Deed.Swim
                [ "rope" ]
                "swims across with the end of a rope, ties it to the hut, and has the others pull the island in"
            way
                Deed.Move
                [ "rope"; "hook" ]
                "throws a hook on a rope into the roots at the edge and pulls the island to the jetty"
            way Deed.Wait [] "waits at the end of the jetty until the wind has brought the island back against it" ]
        Vain =
          [ "wades out towards the island, feeling for the bottom with a stick"
            "lies down on the jetty and paddles with both hands to draw the island in" ]
        Beyond = "hut on the floating island"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "The iron thing is a small printing press, and beside it lies one page of type that was never printed."
        Find = "a page of metal type tied up with string"
        Past =
          "It lists who was paid to vote for draining the marsh, and the printer's brother has never dared to ask if his name is on it."
        Needs = [] }
      { Id = "drowned-gallery"
        Place = "drowned mine gallery"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Settings = [ Setting.Under ]
        See =
          "A mine gallery dips into water, and for the length of a cart only a finger's breadth of air is left under the roof. Through that gap one sees daylight fall on a great stack of hats."
        Effect = "the party can get through the low part of the gallery to the hats"
        Note =
          "A thin stream runs in from a crack on the left. It used to run out through a grating at the lowest point, which is choked with clay. If the grating is cleared, the water sinks to the ankles in a few minutes. Bailing works only if the stream is turned aside too. The way under water is short and straight, and one breath is enough for it, but those who cannot swim need a rope to pull themselves along. The rock is too hard to dig, and the daylight comes in by a crack no wider than a hand."
        Clues =
          [ "A few bubbles come up from the lowest point, always at the same spot."
            "A line of dried clay on the wall shows that the water once stood much lower." ]
        Ways =
          [ way Deed.Move [] "feels about at the lowest point, finds the grating, and claws the clay out of it"
            way
                Deed.Swim
                [ "rope" ]
                "dives through with a rope, ties it on the far side, and the others pull themselves along it"
            way Deed.Block [ "bucket" ] "stuffs the crack where the stream runs in, and then has everybody bail" ]
        Vain =
          [ "bails with a helmet while the stream runs in as before"
            "digs at the roof with a sword to make room for a head" ]
        Beyond = "hat store of the mine"
        BeyondMap = PlaceKind.Under
        BeyondSee =
          "Each of the hats has the stub of a candle on its brim and a name inside, and they are stacked as neatly as plates."
        Find = "a miner's hat with a letter folded into the band"
        Past =
          "The whole shift left on one day to dig for a rival, and the owner's daughter still asks why nobody told her father."
        Needs = [] }
      { Id = "wedged-wardrobe"
        Place = "stair with a wardrobe"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Settings = [ Setting.City ]
        See =
          "On the turn of a public stair a wardrobe as big as a cart lies tilted, stuck fast between the wall and the handrail. Over its top one sees into an attic, where painted shop signs lean against the rafters."
        Effect = "the party can get past the wardrobe into the attic"
        Note =
          "The wardrobe is stuck because one of its feet has caught under the handrail. With that foot off, or with its lower end lifted, two people can stand it upright in the corner and walk past. Pushing it up the stair or pulling it down only wedges it tighter. Its doors face down the stair and are not locked, and its back is thin boards held by small nails. The gap over the top is wide enough for anybody who takes off their pack. It would take an axe an hour to chop it up. Nobody in the house misses it."
        Clues =
          [ "A push makes the wardrobe groan, and one of its feet bites deeper into the handrail."
            "One of its doors swings open, and the thin back rattles." ]
        Ways =
          [ way Deed.Break [] "opens the doors, climbs into the wardrobe and knocks the boards out of its back"
            way
                Deed.Move
                []
                "lifts the lower end with a friend until the foot comes free, and stands the wardrobe upright"
            way Deed.Climb [] "passes the packs over the top and helps everybody through the gap after them, one by one" ]
        Vain =
          [ "sets a shoulder to the wardrobe and heaves it up the stair"
            "ties a rope to it and has everybody pull it down" ]
        Beyond = "sign painter's attic"
        BeyondMap = PlaceKind.Building
        BeyondSee = "None of the shops on the signs was ever opened, and one was to sell nothing but cakes for sailors."
        Find = "a small shop sign with two owners' names on it"
        Past =
          "Two friends ordered it and fell out before the paint was dry, and both still slow down when they pass the empty shop."
        Needs = [] }
      { Id = "beech-platform"
        Place = "beech with a platform"
        Map = PlaceKind.Wood
        Land = Terrain.Rough
        Settings = [ Setting.Wild ]
        See =
          "High in a great beech somebody has built a platform, and its rope ladder lies rolled up at the edge. A brass spyglass on a stand up there points down at the path."
        Effect = "the party can get up to the platform"
        Note =
          "The ladder is held by a loop at the end of a thin grey cord, which runs down the far side of the trunk and is hard to see against the bark. A pull on the cord, or a good knock against the roll, lets the ladder fall. The trunk is smooth for fifteen feet and then has strong branches. A young ash stands close by, and a branch of it reaches the platform. A rope over the lowest strong branch holds a climber. The beech is far too thick to shake or to fell, and nobody is up there."
        Clues =
          [ "Something thin and grey taps against the far side of the trunk in the wind."
            "Fresh leaves of the ash next to it lie all along the edge of the platform." ]
        Ways =
          [ way Deed.Move [] "feels round the trunk until the grey cord is in hand, and pulls it"
            way Deed.Break [] "throws stones at the rolled ladder until one knocks it off the edge"
            way Deed.Climb [] "climbs the young ash next to it and goes over to the platform along the branch" ]
        Vain =
          [ "shakes the beech with both arms until the ladder falls down"
            "calls up to the platform and asks for the ladder" ]
        Beyond = "platform in the beech"
        BeyondMap = PlaceKind.Height
        BeyondSee = "The spyglass is screwed fast, so that it shows one bend of the path and nothing else."
        Find = "a notebook of everybody who took the path, and what they carried"
        Past =
          "A miller's clerk kept it to learn when nobody would see her leave, and her mother has asked about her on the road ever since."
        Needs = [] }
      { Id = "wheel-door"
        Place = "mill behind its wheel"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Settings = [ Setting.Farm; Setting.Water ]
        See =
          "Somebody has set a water wheel right in front of the only door of an old mill, and it turns so fast that nobody can slip through. Through a window high up one sees shelves full of wooden shoes."
        Effect = "the party can get into the mill without being struck by the wheel"
        Note =
          "The wheel turns as long as the channel feeds it. The board that should close the channel is gone, but the channel is only knee-deep and its banks are earth. The wheel stops if the water is dammed or let out into the meadow, or if something as strong as a fence beam is stuck between its spokes. Once it stands still, anybody can step between its spokes to the door. Hands, spears and branches snap or are torn away. The window is ten feet up, unlocked, and over dry ground."
        Clues =
          [ "A clump of turf falls into the channel, and for a moment the wheel turns more slowly."
            "A branch drifts into the wheel and comes out in four pieces." ]
        Ways =
          [ way Deed.Block [] "dams the channel above the mill with stones and turf until the wheel stands still"
            way Deed.Move [] "pulls a beam out of the fence and drives it between the spokes"
            way
                Deed.Climb
                []
                "leans a fence beam against the wall, climbs it to the high window and helps the others in" ]
        Vain =
          [ "takes hold of a paddle with both hands to stop the wheel"
            "pushes a spear between the spokes and leans on it" ]
        Beyond = "shoe loft of the mill"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "The millstones are gone, and the wheel now drives a carving bench that has made a hill of shoes, nearly all for the left foot."
        Find = "a finished pair of wooden shoes in two sizes"
        Past =
          "They are for a laundress whose feet do not match, who has paid for them and been told that they were stolen."
        Needs = [] }
      { Id = "loaded-slope"
        Place = "path under loose snow"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Settings = [ Setting.Mountain ]
        See =
          "The path crosses under a steep slope with a thick lip of snow at its top, and fresh cracks run all along the lip. On the far side stands a post hut with letters nailed all along its wall."
        Effect = "the party can cross under the slope without being buried"
        Note =
          "The lip comes down when something heavy lands on it, or when several people tread on the path at once, because the path cuts into the foot of the slope. It comes down only once, and after that the path is deep in snow and safe. One person at a time, who treads softly, does not disturb it. A ridge of bare rock goes round above the slope, slow and windy but sound. Noise does nothing, and nothing that anybody ties or props will hold the lip up. The hut stands where no snow can reach it."
        Clues =
          [ "A goat trots across under the lip, light and alone, and nothing falls."
            "Further along, where the snow has already fallen, a crow walks about on it." ]
        Ways =
          [ way
                Deed.Break
                []
                "goes up on to the ridge of rock and rolls a boulder down on the lip, so that it falls while the path is empty"
            way Deed.Wait [] "sends the party across one at a time, on soft feet, each waiting until the last is over"
            way Deed.Climb [] "leads everybody up and round along the ridge of bare rock above the slope" ]
        Vain =
          [ "shouts from a safe distance until the snow comes down"
            "runs across with everybody together, as fast as they can" ]
        Beyond = "letter hut on the pass"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "The letters wait for whoever goes down the other side, and some have waited so long that the rain has washed off the names."
        Find = "a letter addressed to anybody with cold hands"
        Past =
          "A shepherd wrote it to give away his second pair of gloves, and he would still like to hear who came for them."
        Needs = [] }
      { Id = "stuck-tub"
        Place = "tunnel with a stuck tub"
        Map = PlaceKind.Under
        Land = Terrain.Rough
        Settings = [ Setting.Under ]
        See =
          "An iron mine tub heaped with stone stands on its rails in a sloping tunnel, and fills it from wall to wall. Over the heap one sees into an old stable, whose ceiling is painted as a blue sky with clouds."
        Effect = "the party can get past the tub into the stable"
        Note =
          "The tunnel slopes down towards the party, and a rusty brake holds the tub. A few hard blows free the brake, and then the tub rolls down over whatever is in its way. Twenty steps back the rails fork, and a lever there sends it into a dead end. The stones in it are no bigger than a head and can be lifted out. The end of the tub is a plate on two pegs: with the pegs out, the stones pour down and one can crawl through. Full, it is too heavy to push, pull or lift. The rock round it is sound."
        Clues =
          [ "A pebble falls from the heap and rolls down past the party, a long way."
            "Two rusty pegs hold the end plate of the tub, and one of them has worked half out." ]
        Ways =
          [ way Deed.Climb [] "lifts stones off the heap until there is room under the roof, and climbs over the tub"
            way Deed.Break [] "knocks out the two pegs with a stone, stands aside, and crawls through the empty tub"
            way
                Deed.Move
                []
                "throws the lever at the fork, hammers the brake loose, and lets the tub roll away into the dead end" ]
        Vain =
          [ "sets a shoulder to the full tub and heaves it up the slope"
            "ties a rope to the tub and has everybody pull, with the brake as it is" ]
        Beyond = "stable under a painted sky"
        BeyondMap = PlaceKind.Under
        BeyondSee =
          "On the end wall, as low as a pony's eyes, somebody has painted a meadow with its gate standing open."
        Find = "a pony's blinker with a daisy painted inside it"
        Past =
          "A stable boy made it for a pony that feared the dark, and her new owner cannot think why she will not walk at night."
        Needs = [] }
      { Id = "cliff-basket"
        Place = "winch on the cliff"
        Map = PlaceKind.Height
        Land = Terrain.Rough
        Settings = [ Setting.Coast ]
        See =
          "A basket big enough for two hangs over a cliff from a winch, and the winch has no handle. In the cove below lies a boat full of earth, with beans climbing up its mast."
        Effect = "the party can get down to the cove without a fall"
        Note =
          "The rope reaches the beach. The winch has a square iron end where the handle belongs, and any strong bar with a loop or a crook that grips it will turn the winch. A small iron catch stops it from running back. With the catch lifted and nothing to slow it, the basket falls like a stone, though it comes down whole. A rope wound twice round the post beside the winch lets it down gently. The cliff is sixty feet high and crumbles, so nobody can climb it with bare hands. A rope of that length holds a climber, the winch's own once the basket is down, or another tied to the post. The same way leads back up."
        Clues =
          [ "The post beside the winch has a smooth groove worn round it."
            "The iron end of the winch is square, and scratched as if by many different tools." ]
        Ways =
          [ way Deed.Move [ "crowbar" ] "fits the crook of a crowbar over the square end and turns the winch with it"
            way
                Deed.Block
                []
                "winds the winch rope twice round the post, lifts the catch, and pays the rope out by hand"
            way Deed.Climb [] "lets the empty basket drop first, and then climbs down along the winch rope" ]
        Vain = [ "gets into the basket and knocks the catch loose"; "turns the square iron end with bare fingers" ]
        Beyond = "cove with a garden boat"
        BeyondMap = PlaceKind.Water
        BeyondSee =
          "The boat has not been afloat for years, and its cabin is full of seed trays, each marked with a wind instead of a month."
        Find = "a winch handle with a name burnt into it"
        Past =
          "One gardener threw it down there to end a quarrel over the beans, and the other has been carving a new one ever since."
        Needs = [] }
      { Id = "floorless-hall"
        Place = "hall without a floor"
        Map = PlaceKind.Building
        Land = Terrain.Open
        Settings = [ Setting.City ]
        See =
          "The floor of an old counting house has been taken up, and only bare joists run across a cellar two storeys deep. On the far side is a room whose walls are hung with hundreds of keys."
        Effect = "the party can cross the hall to the room of keys"
        Note =
          "Every second joist is rotten and breaks under a child. A sound one rings when it is knocked, a rotten one gives a dull thud, and nobody can tell them apart by eye. The boards of the floor are stacked in the yard, and two of them laid across the sound joists bear anybody. Strong iron coat hooks run along the side wall at the height of a shoulder, all the way over, with a ledge below them. The cellar has no stair, but with a rope one can go down and up again. The hall is far too long to jump."
        Clues =
          [ "Plaster drops from the ceiling on to two joists, and one of them rings."
            "The mud in the yard is marked where something long and flat was dragged through it." ]
        Ways =
          [ way Deed.Sound [] "knocks on each joist with a stick and steps only on those that ring"
            way
                Deed.Move
                []
                "carries the old boards in from the yard and lays them over the sound joists, tried with a boot first"
            way
                Deed.Climb
                []
                "goes along the side wall from coat hook to coat hook, with a toe on the ledge, and shows the others how" ]
        Vain =
          [ "spreads a blanket over the joists and walks across on it"
            "goes quickly over the joists, one after the next, so that none has time to break" ]
        Beyond = "room of house keys"
        BeyondMap = PlaceKind.Building
        BeyondSee =
          "Each key has a street and a number on its tag, and there are more keys on the hooks than there are houses in the town."
        Find = "a door key tagged for a house that burnt down"
        Past =
          "The counting house kept a key to every house it lent on, and the family of the burnt one is still paying."
        Needs = [] } ]
