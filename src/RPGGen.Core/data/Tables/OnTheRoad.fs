/// What stops a journey (#364, for #348).
module RPGGen.Core.Tables.OnTheRoad

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let met: OnRoad list =
    [ { Id = "cowshed-mansion"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "The front of a fine house faces the road, with three floors of curtained windows. Behind it is only a cowshed holding it up, and a new board on the door offers rooms to let."
        Told =
          Some
              "The front of a fine house faced the road, three floors of curtained windows, with only a cowshed behind to hold it up. A new board on the door offered rooms to let."
        Choice = "The next lodger may pay for a room that is not there."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "breathing-drift"
        Kind = MetKind.Weather
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Snow has drifted to the top of the wall, and a line of small yellow holes shows in it. They are melted by breath, for there are sheep under there."
        Told = None
        Choice = "The sheep are alive, but digging them out will be long and cold."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "jetty-of-doors"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A jetty begins in the grass, far from the lake that has shrunk away from it. It has been made longer again and again to reach the boats, and the last stretch is built of front doors."
        Told =
          Some
              "Beside the road a jetty began in the grass, far from the lake that had shrunk away from it. It had been made longer again and again to reach the boats, and the last stretch of it was built of front doors."
        Choice = "It is a dry walk to the water, over other people's front doors."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "fourteen-crosses"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A wage sheet has blown against the bank, with fourteen labourers' crosses to show they were paid. All fourteen crosses are in the same neat hand."
        Told =
          Some
              "A wage sheet had blown against the bank, with fourteen labourers' crosses on it to show that they had been paid. All fourteen were in the same neat hand."
        Choice = "Proof for fourteen labourers, or trouble for the foreman who dropped it."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "blue-clay"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Two archers sit above a bank of fine blue clay, bows strung, while a potter stands below with an empty bucket. They want everyone who passes to promise to tell nobody it is there."
        Told = None
        Choice = "An easy promise to two archers, or a potter's only chance at good clay."
        People =
          [ { Look = "an archer with blue clay on his boots"
              Pronouns = Pronouns.He }
            { Look = "a potter who will not put down her bucket"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "scout"
        Needs = [] }
      { Id = "collies-plot"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Seven dogs are buried beside the road, each under a board that says what it was good at. Another hole is dug and ready, and an old collie is asleep in it."
        Told =
          Some
              "Seven dogs lay buried beside the road, each under a board that said what it had been good at. Another hole was dug and ready, and an old collie was asleep in it."
        Choice = "The old dog may be saying something, or only enjoying the shade."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "paid-water-finder"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A water finder sits on the bank with a landowner's purse, given to her for telling some tenants that their hill is dry. She drank from its spring this morning, and has not gone a step further."
        Told =
          Some
              "A sunburnt water finder sat on the bank with a forked hazel stick and a landowner's purse, given to her for telling some tenants that their hill was dry. She had drunk from its spring that same day, and had not gone a step further."
        Choice = "Water for the tenants, or a poor woman's best wage in years."
        People =
          [ { Look = "a sunburnt woman with a forked hazel stick and a full purse"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "halved-house"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A stone house beside the road has been sawn in two, with a gap a cow could walk through. Each half has a new end wall, a front door and smoke from its own chimney."
        Told =
          Some
              "A stone house beside the road had been sawn in two, with a gap between the halves that a cow could have walked through. Each half had a new end wall, a front door of its own and smoke from its own chimney."
        Choice = "Whichever half is visited first, the other half will be watching."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "wrong-cow"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A cow doctor has been sitting on a farm gate all morning. She gave the strong purge to the healthy cow instead of the sick one, and wants somebody else to go up and ask after them both."
        Told =
          Some
              "On a farm gate, hugging her bag, sat a cow doctor who had been there for hours. She had given the strong purge to the healthy cow instead of the sick one, and wanted somebody else to go up and ask after them both."
        Choice = "News of two cows, and a farmer who may shout at the messenger."
        People =
          [ { Look = "a cow doctor hugging her bag on a gate"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "scarlet-puddles"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Heavy rain has flooded a dyer's yard, and every puddle on the road is scarlet. The only dry way round goes through a field of young beans."
        Told = None
        Choice = "The bean field is dry, but somebody planted every row."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "two-months-each"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "An old man is going from the third of his six children to the fourth, three weeks early. He asks the party to say he was turned out by a leaking roof."
        Told =
          Some
              "An old man came by with a bedroll and his own cup, on his way from the third of his six children to the fourth, three weeks early. He wanted a stranger to back up his excuse, which was that the roof had leaked."
        Choice = "A small lie would spare him, but his daughter would believe it."
        People =
          [ { Look = "an old man with a bedroll and his own cup"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "goats-fine"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "One small white goat stands in the village pound. The fine for taking it out is painted on the gate, and has been crossed out and made larger five times."
        Told =
          Some
              "The road ran by a village pound with one small white goat in it. The fine for taking it out was painted on the gate, and had been crossed out and made larger five times."
        Choice = "Who is so determined that this goat should stay?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "inherited-door"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A man is carrying a front door on his back. His father left the house to his sister and the door to him, and he is looking for a buyer."
        Told =
          Some
              "A man came sweating along with a green front door on his back. His father had left the house to his sister and the door to him, and he was looking for a buyer."
        Choice = "His lawful share, or a sister and her children with a hole for a door."
        People =
          [ { Look = "a sweating man with a green door on his back"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "chained-anchor"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A ship's anchor taller than a man leans against an oak, a long way from any harbour. It is chained to the trunk, and the padlock is new and freshly oiled."
        Told =
          Some
              "A ship's anchor taller than a man leaned against an oak, a long way from any harbour. It was chained to the trunk, and the padlock was new and freshly oiled."
        Choice = "Who would come so far from the sea to steal an anchor?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "falcon-order"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A hawk catcher has a wild falcon on her fist and a rich man's order for it. Her apprentice has seen the bare patch on its breast, which means eggs, and wants it let go."
        Told =
          Some
              "A hawk catcher with a scratched face had a wild falcon on her fist and a rich man's order for it. Her apprentice, who was carrying the nets and not speaking to her, had seen the bare patch on its breast that meant eggs, and wanted it let go."
        Choice = "The nest will go cold, but the bird is worth a year's wages."
        People =
          [ { Look = "a hawk catcher with a scratched face"
              Pronouns = Pronouns.She }
            { Look = "an apprentice carrying the nets and not speaking to her"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "guests-of-honour"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A messenger is sitting on a wall with a gilt invitation. It asks the ferry family to be guests of honour at the opening of the bridge that will put them out of work."
        Told =
          Some
              "On a wall sat a messenger, turning a gilt card over and over. It asked the ferry family to be guests of honour at the opening of the bridge that would put them out of work."
        Choice = "Must the family learn it from a gilt card?"
        People =
          [ { Look = "a messenger turning a card over and over"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "honey-shrine"
        Kind = MetKind.Threat
        Land = None
        Ends = []
        Text =
          "Ahead, a brown bear is working through the honey cakes left at a wayside shrine. The keeper is on the roof with the last basket, and the bear has noticed it."
        Told = None
        Choice = "The bear wants the last basket, and the roof is not high."
        People =
          [ { Look = "a shrine keeper on a roof, hugging a basket"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "brown-bear"
        Needs = [] }
      { Id = "bridge-without-river"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Beside the road a bridge with three good arches stands in a field, where the river used to run. The toll box is still nailed to it, and there are bright new coins inside."
        Told =
          Some
              "A bridge with three good arches stood in a field, where the river used to run. The toll box was still nailed to it, and there were bright new coins inside."
        Choice = "Who empties the box, and why do people still pay?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "dead-taxpayer"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A weaver walking from {place} has learned from a clerk there that the tax roll has listed her as dead for seven years. She cannot decide whether to correct it."
        Told =
          Some
              "On a milestone sat a cheerful weaver, eating an apple, and dead for seven years by the tax roll, as a clerk at {place} had told her. To put it right would cost her seven years of tax, and to leave it meant owning nothing."
        Choice = "Alive, she owes seven years of tax. Dead, she owns nothing."
        People =
          [ { Look = "a cheerful weaver eating an apple on a milestone"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "three-ferry-signs"
        Kind = MetKind.Sight
        Land = None
        Ends = [ PlaceKind.Water ]
        Text =
          "A signpost has three arms, all pointing down one lane, each in different paint. They say Ferry, The Proper Ferry, and Do Not Use Either."
        Told =
          Some
              "A signpost held out three arms, all pointing down the same lane, each in a different paint. They said Ferry, The Proper Ferry, and Do Not Use Either."
        Choice = "The lane leads to the water, and also into somebody's quarrel."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "market-sums"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A market clerk's takings never agree with her book, so she has been making up the difference from her own pocket. She needs a traveller who is good at sums to find out why."
        Told =
          Some
              "With a pen behind each ear, a market clerk was waiting for a traveller who was good at sums. She had been making up the difference between her takings and her book from her own pocket, and she wanted to know why the two never agreed."
        Choice = "The mistake may be in the book, or it may be a person."
        People =
          [ { Look = "a market clerk with a pen behind each ear"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "half-a-ship"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A reed cutter who has come by way of {place} says a grain ship has run aground across a parish boundary. Each parish is emptying its own half, and the ship has begun to tip."
        Told =
          Some
              "A reed cutter came by way of {place} with a hook over her shoulder, telling of a grain ship that had run aground across a parish boundary. Each parish was emptying its own half, and the ship had begun to tip."
        Choice = "There is grain for two parishes, but the ship may roll over."
        People =
          [ { Look = "a reed cutter with a hook over her shoulder"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "clay-pit-ice"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Frost has put a lid of ice on the flooded clay pits inside a long bend of the road. Brick makers have laid planks across, and the third plank is wet."
        Told = None
        Choice = "A short way over young ice, or a long cold bend on firm ground."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "three-buyers"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A dealer has sold the same mule three times, and each buyer came back bruised. He wants a person it has never met to ride it ten yards while he watches its ears."
        Told =
          Some
              "A dealer with a bruise the shape of a hoof was holding a mule at arm's length. He had sold it three times, and each buyer had come back bruised; he wanted somebody it had never met to ride it ten yards while he watched its ears."
        Choice = "It may show what frightens the mule, and it may break somebody's arm."
        People =
          [ { Look = "a mule dealer with a bruise the shape of a hoof"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "lamplit-graves"
        Kind = MetKind.Weather
        Land = None
        Ends = []
        Text =
          "Fog has swallowed the road. The graveyard beside it has a lamp on every stone, left for the dead, and they light a clear path through to the far gate."
        Told = None
        Choice = "The lit way crosses the graves, and the road itself cannot be seen."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "cottage-on-runners"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A whole cottage comes along the road on log runners behind twelve oxen, because the river has eaten its garden. The owner is frying onions inside and offers seats at the table as far as she is going."
        Told =
          Some
              "A whole cottage came along the road on log runners behind twelve oxen, because the river had eaten its garden. The owner, a broad woman, leaned out of the window with a frying pan full of onions, and offered seats at her table as far as she was going."
        Choice = "The dinner is hot and the oxen are slow."
        People =
          [ { Look = "a broad woman with a frying pan, leaning out of a cottage window"
              Pronouns = Pronouns.She } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "last-line"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A notary has spread a deed on a tree stump and needs a witness who can write. The farmer selling the field has not read the last line, which also sells her house."
        Told =
          Some
              "A notary with a quick smile had spread a deed on a tree stump, and needed a witness who could write. The farmer selling the field was wiping her hands clean to sign, and had not read the last line, which also sold her house."
        Choice = "The farmer trusts the notary, and nobody has warned her."
        People =
          [ { Look = "a notary with a travelling inkwell and a quick smile"
              Pronouns = Pronouns.They }
            { Look = "a farmer wiping her hands clean to sign"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "chandlers-dinner"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A kitchen maid says candles cost double because the chandlers agreed on it over dinner. She was carrying the plates, and wants to know whom she could safely tell."
        Told =
          Some
              "A kitchen maid was waiting with a basket of dear candles. They cost double because the chandlers had agreed on it over dinner; she had been carrying the plates, and wanted to know whom she could safely tell."
        Choice = "Cheaper candles for everybody, or a kitchen maid who keeps her place."
        People =
          [ { Look = "a kitchen maid with a basket of dear candles"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "fevered-constable"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A prisoner is carrying the constable she is chained to, who has a fever. She asks for help getting him to a bed, and mentions which of his pockets holds the key."
        Told =
          Some
              "A muddy prisoner came along with a constable over her shoulder: she was chained to him, and he had a fever. She asked for help getting him to a bed, and mentioned which of his pockets held the key."
        Choice = "The key is in reach, and the constable is too ill to object."
        People =
          [ { Look = "a muddy prisoner with a constable over her shoulder"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "wedding-boards"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Rain has turned the road to glue. Somebody has laid a long row of clean boards across the worst of it and painted on the first: 'Bride only.'"
        Told = None
        Choice = "Dry boots now, or clean boards for a bride."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "marsh-water-sick"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A woman is propping up her brother, who drank from the marsh and can no longer stand. She needs clean water for him, and somebody to sit with him while she fetches help."
        Told =
          Some
              "Against a gatepost leaned a man who had drunk from the marsh and could no longer stand, and his sister was holding him upright. She needed clean water for him, and somebody to sit with him while she fetched help."
        Choice = "He needs clean water badly, but his sickness may be catching."
        People =
          [ { Look = "a woman holding a man upright against a gatepost"
              Pronouns = Pronouns.She }
            { Look = "a grey faced man with his eyes shut"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "muffled-bell"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A cow bell lies in the ditch, packed tight with wool so that it cannot ring. Fresh hoof marks turn off the road beside it."
        Told =
          Some
              "A cow bell lay in the ditch, packed so tight with wool that it could not ring. Beside it, fresh hoof marks turned off the road."
        Choice = "Somebody wanted a quiet cow, and somebody else is still listening for her."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "salt-search"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Up ahead, guards are emptying every bag on to the road to look for untaxed salt. They have found a pound of it in a fishwife's apron and are asking who else knew."
        Told = None
        Choice = "Speaking up for the fishwife may turn the guards on the speaker."
        People =
          [ { Look = "a guard tasting something off his finger"
              Pronouns = Pronouns.He }
            { Look = "a fishwife with her apron turned out"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "guard"
        Needs = [] }
      { Id = "returned-blessing"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A fisherman paid for a blessing on his boat, and it sank at its mooring. He is taking the blessing back to the priest, and is looking for company that can argue."
        Told =
          Some
              "A fisherman came by with a piece of plank under his arm. He had paid for a blessing on his boat and it had sunk at its mooring, so he was taking the blessing back to the priest, and was looking for company that could argue."
        Choice = "A poor man's money is at stake, and so is a priest's good name."
        People =
          [ { Look = "a fisherman with a piece of plank under his arm"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "paid-eel-traps"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "Between here and {place}, an eel catcher says, somebody has been emptying other people's traps and leaving a fair price in each. The puzzle is who pays so well and never asks."
        Told =
          Some
              "An eel catcher with wet sleeves sat puzzling aloud: somewhere between that spot and {place}, somebody had been emptying other people's traps and leaving a fair price in each. The puzzle was who paid so well and never asked."
        Choice = "Who pays a fair price for eels and will not ask first?"
        People =
          [ { Look = "an eel catcher with wet sleeves and a full purse"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "sealed-mutton"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Wolves lie in the road ahead round a cart of salt mutton that a bailiff has seized and sealed. They have chewed the seal off, and have not yet worked out the lid."
        Told = None
        Choice = "The wolves want the mutton, and the way past is within their reach."
        People = []
        Ride = false
        Risk = true
        Foe = Some "wolf"
        Needs = [] }
      { Id = "moved-river"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A midwife says that the river has cut a new bed and put her village in the next county. She has a new baby to register, and each county's clerk has told her to ask the other."
        Told =
          Some
              "A midwife stood with a register that nobody would sign. The river had cut a new bed and put her village in the next county, and when she went to register a new baby, each county's clerk had told her to ask the other."
        Choice = "Until one clerk gives way, the baby belongs to no county."
        People =
          [ { Look = "a midwife with a register nobody will sign"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "straw-burners"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Soldiers at a bonfire are stopping carts to burn all straw and seed, because of a blight on the wheat. A carter has sat down on her seed sacks, and the soldiers have begun to lift her."
        Told = None
        Choice = "The valley may lose its wheat, but she will lose everything she has."
        People =
          [ { Look = "a sergeant with sooty eyebrows and a pitchfork"
              Pronouns = Pronouns.He }
            { Look = "a carter sitting on a heap of sacks with her arms folded"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "guard"
        Needs = [] }
      { Id = "bogged-verdicts"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A gust has emptied a court clerk's satchel over a bog. He has the bills and the lunch list back, but the verdicts have gone farthest out, and he cannot swim."
        Told =
          Some
              "A young court clerk was up to his knees in a bog, where a gust had emptied his satchel. He had got back the bills and the lunch list, but the verdicts had gone farthest out, and he could not swim."
        Choice = "Some of those papers say who goes free."
        People =
          [ { Look = "a young clerk up to his knees in a bog, holding a lunch list"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "chained-trough"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Weeks of heat have dried the ditches and the pond. One trough still has clean water, with an order from the magistrate that it is for cattle only."
        Told = None
        Choice = "The water is good, but the law gives it to the cows."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "collector-scarecrow"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text = "The scarecrow in the barley wears a tax collector's coat, with the badge and every button still on it."
        Told =
          Some "In the barley stood a scarecrow in a tax collector's coat, with the badge and every button still on it."
        Choice = "The farm may know where the coat came from, and where the collector went."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "lock-nine-key"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "An iron handle as long as an arm lies in the ditch. These words are stamped on it: Lock Nine, do not lend."
        Told =
          Some
              "An iron handle as long as an arm lay in the ditch. Stamped on it were the words: Lock Nine, do not lend."
        Choice = "Somewhere, boats may be stuck without it."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "company-coffin"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A carter is hauling a coffin with nobody walking behind it. The dead man left orders that he must go to his grave in company, so she is offering free seats."
        Told =
          Some
              "A coffin was going by on a cart, with nobody walking behind it. The dead man had left orders that he must go to his grave in company, so the carter, who had a black ribbon on her whip, was offering free seats."
        Choice = "He asked not to go alone, and so far nobody has come."
        People =
          [ { Look = "a carter with a black ribbon on her whip"
              Pronouns = Pronouns.She } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "her-whistle"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A shepherd's dog has done no work since his wife died, because the whistle it knew was hers. He asks everybody who passes to try a few notes while he watches the dog."
        Told =
          Some
              "A shepherd stood with his dog lying on his boots. It had done no work since his wife died, because the whistle it knew was hers, and he asked everybody who passed to try a few notes while he watched the dog."
        Choice = "The dog might work again, but he would hear her whistle every day."
        People =
          [ { Look = "a shepherd with a dog lying on his boots"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "early-release"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A man in prison boots is walking back to the gaol, because a clerk's mistake let him out a month early. He has stopped at the crossroads, and would be glad of company one way or the other."
        Told =
          Some
              "At the crossroads stood a thin man in prison boots, with his blanket rolled under one arm. A clerk's mistake had let him out a month early, and he had been walking back to the gaol until he stopped there, hoping for company one way or the other."
        Choice = "Is a clean name worth another month in a cell?"
        People =
          [ { Look = "a thin man in prison boots with his blanket rolled under one arm"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bought-sins"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A man paid to make a pilgrimage for a rich brewer has to confess the brewer's sins at the shrine. He cannot read the list, and asks what is on it."
        Told =
          Some
              "A pilgrim stood in the road, holding a folded list at arm's length. A rich brewer was paying him to confess the brewer's sins at the shrine, but he could not read the list, and asked what was on it."
        Choice = "Can he confess for another man without somebody learning the brewer's shame?"
        People =
          [ { Look = "a paid pilgrim holding a folded list at arm's length"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "unpaid-fares"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A slate of unpaid ferry fares hangs on a thorn bush by its string. The longest debt by far belongs to the magistrate."
        Told =
          Some
              "A slate of unpaid ferry fares hung by its string from a thorn bush. The longest debt by far was the magistrate's."
        Choice = "The ferry is owed the money, but a magistrate makes a bad enemy."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "mothers-headshake"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Guards ahead are stopping everybody to find a deserter, and have brought his mother to point him out. She has just shaken her head, very quickly, at a young man in a new hat."
        Told = None
        Choice = "Will anybody tell the sergeant what the mother is hiding?"
        People =
          [ { Look = "a guard sergeant with a list"
              Pronouns = Pronouns.She }
            { Look = "a mother with her shawl held tight"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "guard"
        Needs = [] }
      { Id = "bad-hay"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A horse doctor says that horses are coughing in three inns, and all three bought hay at {place}. The doctor wants to know what other travellers' beasts have been eating before accusing anybody."
        Told =
          Some
              "A horse doctor was stopping travellers, with hay seeds in a paper. Horses were coughing in three inns, and all three had bought hay at {place}; before accusing anybody, the doctor wanted to know what other travellers' beasts had been eating."
        Choice = "A wrong guess would ruin an honest hay seller."
        People =
          [ { Look = "a horse doctor with hay seeds in a paper"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "thumb-thick-rope"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A boulder as big as a barn leans over the road, tied to a pine by a rope no thicker than a thumb. A notice asks travellers not to laugh at the rope, signed by the families below."
        Told =
          Some
              "A boulder as big as a barn leaned over the road, tied to a pine by a rope no thicker than a thumb. A notice, signed by the families below, asked travellers not to laugh at the rope."
        Choice = "The families below may know the truth about the rope, and still sleep there."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "mattress-uphill"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "An old man with a mattress on his back is walking home to a village that was emptied because its slope is sliding. His daughter follows ten paces behind with his other shoes."
        Told =
          Some
              "An old man bent under a rolled mattress was walking home to a village that had been emptied because its slope was sliding. His tired daughter followed ten paces behind with his other shoes."
        Choice = "The hill is still moving, and he knows it."
        People =
          [ { Look = "an old man bent under a rolled mattress"
              Pronouns = Pronouns.He }
            { Look = "a tired woman carrying a pair of old shoes"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "fined-verse"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A ropemaker says the hands at {place} have stopped singing while they work. The new overseer fined them for a verse about him, and now everything takes twice as long."
        Told =
          Some
              "A ropemaker came by, humming with his mouth shut. The hands at {place} had stopped singing while they worked, he said, because the new overseer had fined them for a verse about him, and now everything took twice as long."
        Choice = "Whoever learns the verse and sings it may be fined too."
        People =
          [ { Look = "a ropemaker humming with his mouth shut"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "inland-tide-tables"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A pedlar sells tide tables to hill farmers, who hang them up for luck. Now one has invited her to dinner to explain his, and she has never seen the sea either."
        Told =
          Some
              "A pedlar stood frowning at her own wares. She sold tide tables to hill farmers, who hung them up for luck; now one had invited her to dinner to explain his, and she had never seen the sea either."
        Choice = "Will she invent an answer, or own up before the soup?"
        People =
          [ { Look = "a pedlar frowning at her own wares"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bull-in-hayloft"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "During the flood a farmer led her bull up into the hayloft to save him. The water has gone, the bull likes it there, and the floor has begun to bend over her kitchen."
        Told =
          Some
              "In a barn by the road, a farmer was looking up at her bull through a hole in the floor above. During the flood she had led him into the hayloft to save him, and now the water was gone, the bull liked it there, and the floor had begun to bend over her kitchen."
        Choice = "The floor will not last, and the bull likes his new home."
        People =
          [ { Look = "a farmer looking up through a hole in a barn floor"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "widened-village"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A map of the district is cut into a white chalk hillside, with a square for each village. One square has lately been cut wider, taking a corner from each neighbour, and the spade is still standing in it."
        Told =
          Some
              "A map of the district was cut into a white chalk hillside above the road, with a square for each village. One square had lately been cut wider, taking a corner from each of its neighbours, and the spade was still standing in it."
        Choice = "The neighbours may not have looked up at the hill yet."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "silent-ladder"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Two brothers are carrying a long ladder, one at each end, and have not spoken for nine years. Each asks the party to tell the other to slow down."
        Told =
          Some
              "Two brothers were carrying a long ladder, one at each end, and had not spoken for nine years. Each of them wanted somebody else to tell the other to slow down."
        Choice = "One bad step on this slope will hurt them both."
        People =
          [ { Look = "the brother at the front of the ladder"
              Pronouns = Pronouns.He }
            { Look = "the brother at the back of the ladder"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "digger-down-well"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A well digger is sitting at the bottom of a dry well and will not come up until he is paid by the foot, as agreed. The woman at the top agreed to pay for water, and has the ladder."
        Told =
          Some
              "A woman sat on a ladder beside a dry new well. The digger, small and loud at the bottom of it, would not come up until he was paid by the foot, as agreed; she had agreed to pay for water, and she had the ladder."
        Choice = "Wages for a hole, or money kept for a hole with water."
        People =
          [ { Look = "a woman sitting on a ladder beside a new well"
              Pronouns = Pronouns.She }
            { Look = "a well digger, small and loud at the bottom of a shaft"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "fussy-mare"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Three horse thieves sit round a stolen mare that will not go another step for them. They have cudgels ready, and they want somebody who knows horses, willing or not."
        Told = None
        Choice = "The mare deserves better, but the thieves will not let her go."
        People =
          [ { Look = "a horse thief holding out a carrot"
              Pronouns = Pronouns.She }
            { Look = "a horse thief nursing a bitten arm"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = Some "bandit"
        Needs = [] }
      { Id = "widows-cairn"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "Every traveller adds a stone to the cairn here, and it is taller than a horse. A board in front, signed by his widow, says: 'Please stop, he was not that good.'"
        Told =
          Some
              "By the road stood a cairn taller than a horse, to which every traveller added a stone. A board in front of it, signed by the dead man's widow, said: 'Please stop, he was not that good.'"
        Choice = "The custom of the road kept, or the widow's wishes."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "empty-bowls"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Skeletons stand along the road ahead, each holding out an empty bowl. A ploughman behind his ox says the valley stopped laying supper for its dead this year, to save money."
        Told = None
        Choice = "A supper for the dead, or hungry bones along the valley road."
        People =
          [ { Look = "a ploughman crouched behind his ox"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = Some "skeleton"
        Needs = [ Need.Magic ] }
      { Id = "six-feet"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A new fence runs along the edge of the common grazing. Six feet behind it, on the owner's side, is a neat row of filled holes where the old posts stood."
        Told =
          Some
              "A new fence ran along the edge of the common grazing. Six feet behind it, on the owner's side, was a neat row of filled holes where the old posts had stood."
        Choice = "Somebody is taking the common land, six feet at a time."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "two-names"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A godmother is walking to a naming feast, where she must speak the baby's name aloud. Each parent has privately made her promise a different one."
        Told =
          Some
              "A godmother in her best hat was muttering two names in turn. She was walking to a naming feast, where she must speak the baby's name aloud, and each parent had privately made her promise a different one."
        Choice = "One parent's trust broken, or a quarrel carried to the cradle."
        People =
          [ { Look = "a godmother in her best hat, muttering two names in turn"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "ram-behind-wall"
        Kind = MetKind.Weather
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "The wind on this ridge is strong enough to throw gravel. There is one low wall to walk behind, and a large ram is already lying along it with his eyes shut."
        Told = None
        Choice = "A face full of gravel, or a wall shared with a ram."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "slate-under-common"
        Kind = MetKind.News
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A quarryman says that frost has split the hill above his village and shown good blue slate under the common. The young want a pit, the old want their grass, and both have asked him how deep it goes."
        Told =
          Some
              "A quarryman stood turning a piece of blue slate in his hands. Frost had split the hill above his village and shown good slate under the common; the young wanted a pit, the old wanted their grass, and both had asked him how deep it went."
        Choice = "Work for the young, or grazing for the old."
        People =
          [ { Look = "a quarryman turning a piece of blue slate in his hands"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "heather-hives"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "Eight beehives are going up to the heather on a cart, plugged with moss. The beekeeper offers a seat to anybody who will keep a finger on the plug that is working loose."
        Told =
          Some
              "Eight beehives, plugged with moss, were going up to the heather on a cart. The thin beekeeper had honey on his cuffs, and offered a seat to anybody who would keep a finger on the plug that was working loose."
        Choice = "One finger stands between the bees and everybody on the cart."
        People =
          [ { Look = "a thin beekeeper with honey on his cuffs"
              Pronouns = Pronouns.He } ]
        Ride = true
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "cell-two-key"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "An iron key lies in the ditch with a paper tag tied to it. The tag says: please return to the prisoner in cell two."
        Told =
          Some "Tied to an iron key in the ditch was a paper tag. It said: please return to the prisoner in cell two."
        Choice = "Is it a prisoner's joke, or a way out of cell two?"
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "trestle-coffin"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Two families with pitchforks are shouting across the road ahead, a coffin on trestles between them. Her children and her second husband's children each want the old woman in their own graveyard."
        Told = None
        Choice = "Both families loved her, and both have brought pitchforks."
        People =
          [ { Look = "a daughter with a pitchfork and a black hat"
              Pronouns = Pronouns.She }
            { Look = "a stepson with his hand on the coffin"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = Some "commoner"
        Needs = [] }
      { Id = "blue-door"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "An old man in polished boots cannot say which village his daughter lives in. He knows she has three children, a blue door and a dog he does not care for."
        Told =
          Some
              "An old man in polished boots stood holding a cabbage, unable to say which village his daughter lived in. He knew that she had three children, a blue door and a dog he did not care for."
        Choice = "How many doors will he knock at before one is blue?"
        People =
          [ { Look = "an old man in polished boots, holding a cabbage"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "waterskin-search"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Eight farmers with mattocks stand round a sluice gate ahead, tipping out a pedlar's waterskin. Somebody has been letting their water through to the farm below, and they want a name."
        Told = None
        Choice = "A name would calm eight angry farmers, and ruin somebody else."
        People =
          [ { Look = "a sunburnt farmer with a mattock and an empty waterskin"
              Pronouns = Pronouns.He }
            { Look = "a pedlar sitting on her pack with wet feet"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "commoner"
        Needs = [] }
      { Id = "wool-under-hole"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Wind has peeled a strip of thatch from a barn beside the road, and rain is falling straight on a winter's worth of stacked wool. A ladder and a sheet of sailcloth lie by the wall."
        Told = None
        Choice = "Nobody else is near, and the wool is getting wetter."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "toll-keeper-pots"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "An old potter drives a cart of chamber pots, each painted with the face of the local toll keeper. She offers seats to anyone who will sit on top of the load while she passes his gate."
        Told =
          Some
              "An old potter, trying not to laugh, was driving a cart of chamber pots, each painted with the face of the local toll keeper. She offered seats to anyone who would sit on top of the load while she passed his gate."
        Choice = "The ride is free until the toll keeper sees his own face."
        People =
          [ { Look = "an old potter who is trying not to laugh"
              Pronouns = Pronouns.She } ]
        Ride = true
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "graves-for-boats"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A row of old boats lies sunk to the rims in the turf, each with a headstone that lists her repairs. A new hole has been dug, exactly the size of a ferry."
        Told =
          Some
              "A row of old boats lay sunk to the rims in the turf, each with a headstone that listed her repairs. A new hole had been dug, exactly the size of a ferry."
        Choice = "Does the ferry keeper know that a grave is ready for the boat?"
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "returned-cow"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A bailiff is leading a cow back to the farm she took it from, which was the wrong farm. She would like somebody else to go up to the door first."
        Told =
          Some
              "A large bailiff was leading a small brown cow back to the farm she had taken it from, which was the wrong farm. She would have liked somebody else to go up to the door first."
        Choice = "Who faces the farmer first, the bailiff who blundered or somebody he cannot blame?"
        People =
          [ { Look = "a large bailiff with a small brown cow on a rope"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "red-hot-tyre"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A wheelwright has an iron tyre glowing in a ring of fire and a bare wheel pegged to the ground. It takes three people with tongs to drop it on, and he is one."
        Told =
          Some
              "An iron tyre glowed in a ring of fire, near a bare wheel that was pegged to the ground. Dropping the tyre on was work for three people, and the wheelwright stood there alone, holding out two spare pairs of tongs."
        Choice = "The iron is red hot, and one slip could burn three people."
        People =
          [ { Look = "a wheelwright holding three pairs of tongs"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "painted-flood-mark"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A tax clerk is measuring the flood marks on every barn, since flooded farms pay nothing this year. He has just found a fresh one on a hilltop, and wants a witness to sign for it."
        Told =
          Some
              "A thin clerk with brown paint on his thumb was going from barn to barn, measuring the flood marks, since flooded farms paid nothing that year. He had just found a fresh one on a hilltop, and wanted a witness to sign for it."
        Choice = "An honest tax book, or one family's year without a bill."
        People =
          [ { Look = "a thin clerk with a measuring rod and brown paint on his thumb"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "hail-lockup"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Hail the size of walnuts is coming down. The only roof in sight is the parish lock-up, a stone hut with its door open and a latch on the outside."
        Told = None
        Choice = "Bruises in the open, or shelter behind a door that others can shut."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "collar-post"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A worn dog collar is buckled round a fence post, at the height of a dog's neck. The bowl below it has been washed, and there is fresh meat in it."
        Told =
          Some
              "A worn dog collar was buckled round a fence post, at the height of a dog's neck. The bowl below it had been washed, and there was fresh meat in it."
        Choice = "Somebody still hopes for that dog, and a question could hurt."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "unread-summons"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A charcoal burner holds out a letter from the court and asks to have it read to him. Behind him, his wife is shaking her head."
        Told =
          Some
              "A charcoal burner held out a letter from the court, upside down, and asked to have it read to him. Behind him stood his wife with a basket of washing, shaking her head."
        Choice = "A man's right to his own letter, or his wife's reasons."
        People =
          [ { Look = "a charcoal burner holding a letter upside down"
              Pronouns = Pronouns.He }
            { Look = "his wife, standing behind him with a basket of washing"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "first-holiday"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "An old lock keeper is on the first holiday of his life, one mile from home. He wants to know how far people usually go, and what they do when they get there."
        Told =
          Some
              "An old lock keeper in a clean collar came strolling along with a very small bag, one mile from home and on the first holiday of his life. He wanted to know how far people usually went, and what they did when they got there."
        Choice = "He will stop to look at everything, and he has all day."
        People =
          [ { Look = "an old man in a clean collar with a very small bag"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bolt-by-hand"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A loom mender heard at {place} that the weavers of the district have agreed to cut every bolt of cloth a hand short. The mender is asking travellers for leave to measure their shirts."
        Told =
          Some
              "A loom mender with a measuring stick was stopping travellers, and asking for leave to measure their shirts. The news from {place} was that the weavers of the district had agreed to cut every bolt of cloth a hand short."
        Choice = "Buyers would get honest cloth, but every weaver in the district would be angry."
        People =
          [ { Look = "a loom mender with a measuring stick"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "knackers-doubt"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A horse slaughterer drives an empty cart with a healthy old plough horse tied behind. The slaughterer has been paid to kill it, and offers a lift to anybody with a reason not to."
        Told =
          Some
              "A horse slaughterer in a scrubbed leather apron was driving an empty cart, with a healthy old plough horse tied behind. The slaughterer had been paid to kill it, and offered a lift to anybody with a reason not to."
        Choice = "Can a healthy horse be saved without cheating the farmer who paid?"
        People =
          [ { Look = "a horse slaughterer in a scrubbed leather apron"
              Pronouns = Pronouns.They } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "toll-wedding"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "By law the toll table may never stand empty. The collector's daughter is being married in the next field, and he is looking for a stranger to mind his chair while he goes."
        Told =
          Some
              "A toll collector with a flower in his buttonhole sat at the toll table, which by law was never to stand empty. His daughter was being married in the next field, and he was looking for a stranger to mind his chair while he went."
        Choice = "A father at the wedding, or a stranger in charge of the toll money."
        People =
          [ { Look = "a toll collector with a flower in his buttonhole"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "barefoot-bandits"
        Kind = MetKind.Threat
        Land = None
        Ends = []
        Text =
          "Six bandits stand ahead behind a rope, barefoot, since a flood took their camp in the night. They want boots, everybody's, and have a sack of odd clogs ready to give in exchange."
        Told = None
        Choice = "Good boots, or six cold people with clubs."
        People =
          [ { Look = "a barefoot bandit with a club, sizing up feet"
              Pronouns = Pronouns.She }
            { Look = "a bandit with a sack of clogs"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = Some "bandit"
        Needs = [] }
      { Id = "toothless-bear"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "An old showman is walking his toothless bear home without a chain. He asks which villages ahead tie up their dogs."
        Told =
          Some
              "An old showman was walking his toothless bear home without a chain, its empty collar on his belt. He asked which villages ahead tied up their dogs."
        Choice = "The next village does not know that the bear is harmless."
        People =
          [ { Look = "an old showman with an empty collar on his belt"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "netted-bear"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A brown bear has put its head and one paw through a fishing net. It is dragging the net to and fro across the road ahead, corks and all, trying to get out."
        Told = None
        Choice = "Left alone it may choke. Freed, it will be a loose bear."
        People = []
        Ride = false
        Risk = true
        Foe = Some "brown-bear"
        Needs = [] }
      { Id = "chalk-flour"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A miller's daughter has walked from {place}, telling every household on the way that there is chalk in the flour they buy. The flour is her father's, and she says so."
        Told =
          Some
              "Along the road from {place} came a young woman with flour in the seams of her boots, telling every household on the way that there was chalk in the flour they bought. The flour was her father's, and she said so."
        Choice = "Clean bread for his customers, or a daughter who can still go home."
        People =
          [ { Look = "a young woman with flour in the seams of her boots"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "returned-bed"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A carter is taking a marriage bed back to the bride's mother for the third time, because the couple keep parting. He has room for passengers beside it and is tired of his own opinion."
        Told =
          Some
              "A carter with a feather pillow behind his back was taking a marriage bed back to the bride's mother for the third time, because the couple kept parting. He had room for passengers beside it, and was tired of his own opinion."
        Choice = "A soft seat, and a whole family's quarrel to listen to."
        People =
          [ { Look = "a carter with a feather pillow behind his back"
              Pronouns = Pronouns.He } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bull-two-ropes"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Two neighbours have roped the same loose bull from opposite sides. It is quiet as long as both ropes are tight, and neither of them dares to be the first to let go."
        Told =
          Some
              "Two neighbours had roped the same loose bull from opposite sides, a stout woman leaning back on one rope and a man with his heels dug in on the other. It was quiet as long as both ropes were tight, and neither of them dared to be the first to let go."
        Choice = "If either of them lets go, the bull can reach the other."
        People =
          [ { Look = "a stout woman leaning back on a rope"
              Pronouns = Pronouns.She }
            { Look = "a neighbour with his heels dug in"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "no-wool-buyers"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A shearer has heard at {place} that the wool buyers are staying away this year. His own village has just borrowed money against its fleeces, and he does not know whether to say so."
        Told =
          Some
              "A shearer sat with his blades rolled in a blanket, brooding on what he had heard at {place}: the wool buyers were staying away that year. His own village had just borrowed money against its fleeces, and he did not know whether to say so."
        Choice = "The village may be saved from a debt, or frightened by hearsay."
        People =
          [ { Look = "a shearer with his blades rolled in a blanket"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "dry-boundary"
        Kind = MetKind.Weather
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Heat has dried up the stream between two farms. Its bed is full of stakes and dragged stones, where each family has tried to turn the water its own way."
        Told = None
        Choice = "Each family thinks the shady bed belongs to it alone."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "summons-shed"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A henhouse by the road is papered inside and out with court summonses, pasted in neat rows like tiles. All are addressed to the same man, and the hens look dry."
        Told =
          Some
              "A henhouse by the road was papered inside and out with court summonses, pasted in neat rows like tiles. Every one was addressed to the same man, and the hens looked dry."
        Choice = "What sort of man gets so many summonses and answers none?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "sprung-oak"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A gale has tipped an oak over, and an old woman sits in the pit under its roots with her knitting. If the sawyer cuts the trunk the roots will spring back, and he wants her talked out."
        Told =
          Some
              "A gale had tipped an oak over, and in the pit under its roots sat an old woman with her knitting. A sawyer sat on the trunk with an idle saw, for one cut would make the roots spring back on her, and he wanted her talked out."
        Choice = "Winter wood for a village, or the tree her husband planted."
        People =
          [ { Look = "a sawyer sitting on a fallen trunk with an idle saw"
              Pronouns = Pronouns.He }
            { Look = "an old woman knitting under a wall of roots"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "goblin-grandmother"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Five armed goblins are quarrelling round a handcart ahead. Their grandmother sits in it with her arms folded, and will not be moved until an outsider says which grandson pushes worst."
        Told = None
        Choice = "The losing grandson will be angry, and he has a blade."
        People =
          [ { Look = "a very old goblin in a handcart"
              Pronouns = Pronouns.She }
            { Look = "a goblin with blistered palms"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = Some "goblin-warrior"
        Needs = [] }
      { Id = "short-yard"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A draper's yardstick lies snapped in the ditch. The two halves together are an inch short of a yard, and a shop's name is burnt into the wood."
        Told =
          Some
              "A draper's yardstick lay snapped in the ditch, with a shop's name burnt into the wood. Its two halves together were an inch short of a yard."
        Choice = "The shop cheats its customers, or somebody wants it to look so."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "horns-in-fog"
        Kind = MetKind.Weather
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Fog fills the valley to the height of a man's chest and lies as flat as milk. A great many horns are moving about on top of it, across the road and back."
        Told = None
        Choice = "The short way goes among unseen cattle, the long way over the hill."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "fed-falcon"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A rope hangs down the cliff to a falcon's ledge, with a basket on the end. The basket is full of chopped liver, and the falcon is eating it."
        Told =
          Some
              "From the top of a cliff, a rope hung down to a falcon's ledge, with a basket on the end of it. The basket was full of chopped liver, and the falcon was eating it."
        Choice = "Is somebody feeding the bird, or getting ready to catch it?"
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "constable-puppets"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A puppet carver has sold every constable he had at {place}, where the children told him they were holding a trial. They have ordered a judge, and he wonders what the case is."
        Told =
          Some
              "A puppet carver was walking the road with a half-made judge under his arm. He had sold all his constables at {place}, where the children had told him that they were holding a trial; now they had ordered a judge, and he wondered what the case was."
        Choice = "It may be only a game, or the children may have seen something."
        People =
          [ { Look = "a puppet carver with a half-made judge under his arm"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "wedding-pie"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A cook was dismissed when a wedding party fell ill, and she carries the last of the pie in a cloth to prove it was not the pie. She offers everybody a slice."
        Told =
          Some
              "A cook in a clean apron stood holding out the last of a wedding pie in a cloth. She had been dismissed when the wedding party fell ill, and she offered everybody a slice to prove that the pie was not to blame."
        Choice = "One slice may clear her name, and may put the eater to bed."
        People =
          [ { Look = "a cook in a clean apron, holding out a piece of pie in a cloth"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "robbers-burial"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Bandits with black rags round their arms have roped off the road ahead to bury their chief. No priest will come, so they mean to keep the first traveller who can say the words."
        Told = None
        Choice = "A robber buried with a prayer, or armed mourners left without one."
        People =
          [ { Look = "a bandit with a black rag on his arm and a borrowed prayer book"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = Some "bandit"
        Needs = [] }
      { Id = "bailed-nephew"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "One step behind her grown nephew, a woman walks him to his trial. She pledged her house for his bail, and he has just asked for a minute alone behind the hedge."
        Told =
          Some
              "A broad woman was walking her grown nephew to his trial, one step behind him, with a hand near his belt. She had pledged her house for his bail, and he had just asked for a minute alone behind the hedge."
        Choice = "Her house is lost if he runs, but he may only want some dignity."
        People =
          [ { Look = "a broad woman with one hand near her nephew's belt"
              Pronouns = Pronouns.She }
            { Look = "a red-faced young man in a borrowed jacket"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "lime-smoke"
        Kind = MetKind.Weather
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "The air is so still that smoke from the lime kilns has filled the low part of the road like water in a dish. Higher up the bank there is clean air and loose stone."
        Told = None
        Choice = "Bad air on the easy road, or clean air on a slope that slides."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "goblin-clay-pit"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Goblins with spears hold a clay pit beside the road, where they have been making some very bad pots. They want someone to go to the potter who owns it and ask how to stop them cracking."
        Told = None
        Choice = "The only teacher they know is the potter they robbed."
        People =
          [ { Look = "a goblin with a spear in one hand and a lopsided jug in the other"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = Some "goblin-warrior"
        Needs = [] }
      { Id = "masons-out"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A mason says her crew has stopped work at {place}, because the new hands were hired at more than the old ones get. She asks everybody she meets not to take the job."
        Told =
          Some
              "Along the road came a mason with her tools wrapped in her apron. Her crew had stopped work at {place}, because the new hands were hired at more than the old ones got, and she asked everybody she met not to take the job."
        Choice = "Each traveller who takes the work weakens the crew's case."
        People =
          [ { Look = "a mason with her tools wrapped in her apron"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "chalk-horse-cow"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Two villages have been cutting one chalk figure into the hillside, starting from opposite ends. The front is plainly a horse, the back is plainly a cow, and two scrapers lie where they meet."
        Told =
          Some
              "On the hillside above the road was a chalk figure that two villages had been cutting from opposite ends. The front was plainly a horse, the back was plainly a cow, and two scrapers lay where they met."
        Choice = "A horse for one village, or a cow for the other."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "neighbours-spoons"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "Frost has pushed an iron pot up through the verge, packed with spoons. Each has a family's name tied to it, and a note promises to return them when the soldiers have gone."
        Told =
          Some
              "Frost had pushed an iron pot up through the verge, packed with spoons, and each had a family's name tied to it. A note promised to return them when the soldiers had gone."
        Choice = "Do the families know who kept their spoons, and where they are?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "leg-in-field"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A ploughman stands with one leg sunk to the thigh in a field that has been firm for thirty years. He asks calmly for help, and says that his horse has gone to the edge and will not come back."
        Told =
          Some
              "A ploughman stood hat in hand, with one leg sunk to the thigh in a field that had been firm for thirty years. He asked calmly for help, and said that his horse had gone to the edge and would not come back."
        Choice = "The ground may open again under anybody who comes near."
        People =
          [ { Look = "a ploughman, one leg out of sight, holding his hat"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "woken-bear"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Woodcutters have felled the hollow tree where a brown bear was asleep for the winter. It stands in the road ahead, thin and wide awake, between them and their axes."
        Told = None
        Choice = "The bear wants its bed back, and the woodcutters want their axes."
        People =
          [ { Look = "a woodcutter on top of a log pile, whispering"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "brown-bear"
        Needs = [] }
      { Id = "army-at-dinner"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Scouts lying in the grass ahead wave everybody down with their bows. In the valley below, an army with no flags is eating dinner. The scouts want somebody harmless to stroll through and learn whose it is."
        Told = None
        Choice = "The country may need a warning, and armies hang the spies they catch."
        People =
          [ { Look = "a scout flat on her stomach with grass in her hair"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "scout"
        Needs = [] }
      { Id = "rats-leaving"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Giant rats are pouring out of a mine and over the road ahead, carrying their young and biting at anything in the way. A miner on a cart shouts that her crew is still below."
        Told = None
        Choice = "The rats have felt something in the mine, and the crew has not."
        People =
          [ { Look = "a miner standing on an ore cart with a shovel"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "giant-rat"
        Needs = [] }
      { Id = "fever-ring"
        Kind = MetKind.Threat
        Land = Some Terrain.Open
        Ends = []
        Text =
          "People from the next village stand in a ring round a farm with the fever, and nobody may go in or out. A nurse is walking up to the ring, and they have picked up stones."
        Told = None
        Choice = "The fever may spread, or the family inside may go without a nurse."
        People =
          [ { Look = "a nurse with his sleeves rolled up and a full bag"
              Pronouns = Pronouns.He }
            { Look = "a villager holding a stone as if it were hot"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = Some "commoner"
        Needs = [] }
      { Id = "tower-basket"
        Kind = MetKind.Threat
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Bandits hold a tower ahead whose only door is thirty feet up. They have let down a basket big enough for one, and are shouting for anybody who can set a broken leg."
        Told = None
        Choice = "Somebody is in pain up there, and only the bandits can work the basket."
        People =
          [ { Look = "a bandit leaning out of a high door with a rope"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = Some "bandit"
        Needs = [] }
      { Id = "four-uncles"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A young woman slows a racing cart so that people can jump on. Four uncles are after her on horseback. They say that the horse is theirs, and her father's will says otherwise."
        Told =
          Some
              "A young woman with a will in her teeth stood at the reins of a racing cart, and slowed it so that people could jump on. Four uncles were after her on horseback, and said that the horse was theirs; her father's will said otherwise."
        Choice = "A wild ride with her, or a talk with four angry uncles."
        People =
          [ { Look = "a young woman standing up at the reins with a will in her teeth"
              Pronouns = Pronouns.She } ]
        Ride = true
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "powder-cart"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Thunder is rolling round the hills, and a quarry carter is hauling twelve barrels of blasting powder under a wet sheet. There are seats for anybody who will hold down the corners."
        Told =
          Some
              "A quarry carter with no eyebrows was hauling twelve barrels of blasting powder under a wet sheet, with an ear open for thunder. In a very gentle voice, the carter offered seats to anybody who would hold down the corners."
        Choice = "The seats are free, and lightning has already split a tree."
        People =
          [ { Look = "a carter with no eyebrows and a very gentle voice"
              Pronouns = Pronouns.They } ]
        Ride = true
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "hangwoman-walks"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "The district cannot hang anybody without its hangwoman, and she has walked out with the rope in her bag. She believes the man in the cells did nothing, and is looking for a higher judge to say so."
        Told =
          Some
              "The district's hangwoman, stout and in Sunday black, was walking away from her work with the rope in her bag, and nobody could be hanged without her. She believed that the man in the cells had done nothing, and was looking for a higher judge to say so."
        Choice = "One man may live, and she has broken her oath to help him."
        People =
          [ { Look = "a stout woman in Sunday black with a heavy bag"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "beacon-roof"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = [ PlaceKind.Water ]
        Text =
          "Black cloud is coming in over the water, and eleven boats are still out. The beacon keeper has broken his wrist, and needs hands to feed the fire on a tower roof with no rail."
        Told =
          Some
              "A beacon keeper stood at the foot of his tower with his arm tied up in a scarf, for he had broken his wrist. Eleven boats were still out on the water, and he needed hands to feed the fire on its roof, which had no rail."
        Choice = "Eleven crews will steer by that fire, and the roof is no place in wind."
        People =
          [ { Look = "a beacon keeper with his arm tied up in a scarf"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "boar-in-kitchen"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Hounds are baying in the wood, and the boar they want is under an old man's kitchen table, wearing most of the tablecloth. He reared it, and needs help walking it out past the hunt."
        Told =
          Some
              "Hounds were baying in the wood, and an old man was holding his cottage door shut with his back. The boar they wanted was under his kitchen table, wearing most of the tablecloth; he had reared it, and needed help walking it out past the hunt."
        Choice = "It is gentle with him, and it has already hurt two huntsmen."
        People =
          [ { Look = "an old man holding his cottage door shut with his back"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "hanging-snow"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A guide means to bring down a great shelf of snow with her drum, while nobody is under it. Somebody has to cross the slope first and make sure the shepherds' hut is empty."
        Told =
          Some
              "A mountain guide with a drum on her back was speaking very softly. She meant to use the drum to bring down a great shelf of snow while nobody was underneath, but somebody had to cross the slope first and make sure that the shepherds' hut was empty."
        Choice = "The hut may have people in it, and the snow hangs right above."
        People =
          [ { Look = "a mountain guide with a drum on her back, speaking very softly"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "sawn-pegs"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Iron pegs climb a sheer cliff beside the road to a green front door with a lamp lit over it. The lowest nine have been sawn off, and the bright stumps are out of anybody's reach."
        Told =
          Some
              "Iron pegs climbed a sheer cliff to a green front door with a lamp lit over it. The lowest nine had been sawn off, and the bright stumps were out of anybody's reach."
        Choice = "Somebody up there wants no callers, or somebody below wants them kept in."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "chained-roofs"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Every roof in this hamlet is held down with ship's chain, and the henhouses are bolted to rocks. The sky is blue, and people are carrying their chairs down into the cellars."
        Told =
          Some
              "In a hamlet beside the road, every roof was held down with ship's chain, and the henhouses were bolted to rocks. With an eye on the sky, people were carrying their chairs down into the cellars."
        Choice = "A cellar full of strangers, or a blue sky that nobody here trusts."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "cheese-dogs"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A folded plan of a great house has been trodden into the mud. It shows the loose window, the strongroom and the kennels, with a note of which dogs like cheese."
        Told =
          Some
              "A folded plan of a great house had been trodden into the mud. It showed the loose window, the strongroom and the kennels, with a note of which dogs liked cheese."
        Choice = "A house could be warned, or a burglar may come back for his plan."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "arrow-letter"
        Kind = MetKind.Find
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "An arrow is stuck deep in a tree at head height, with a strip of paper tied round it. The paper says: 'That was a miss on purpose. Leave our hill alone, surveyor.'"
        Told =
          Some
              "An arrow was stuck deep in a tree at head height, with a strip of paper tied round it. The paper said: 'That was a miss on purpose. Leave our hill alone, surveyor.'"
        Choice = "A surveyor may be in danger, and so may a hill."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "one-note-each"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "Thirty singers stand along the roadside, one every ten paces, and each sings only a single note. Their teacher wants somebody to walk past them at a steady pace, so that the notes make a tune."
        Told =
          Some
              "Thirty singers stood along the roadside, one every ten paces, and each of them knew only a single note. Their teacher wanted somebody to walk past at a steady pace, so that the notes would come out as a tune."
        Choice = "A steady walk gives them their tune, and a playful one makes another."
        People =
          [ { Look = "a singing teacher with a pitch pipe on a string"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "unspilled-tea"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "Two apprentice chair carriers stand beside a gilded sedan chair with wet cushions. To pass their test they must carry a stranger for a mile, holding a full cup of tea, without spilling a drop."
        Told =
          Some
              "Two apprentice carriers stood beside a gilded sedan chair with very wet cushions. To pass their test, they had to carry a stranger holding a full cup of tea for a mile, and not a drop could be spilled."
        Choice = "Whoever holds the cup can pass them, fail them or drink the tea."
        People =
          [ { Look = "a chair carrier with tea down his shirt"
              Pronouns = Pronouns.He }
            { Look = "a chair carrier in shoes too large for her"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "drummers-tooth"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A tooth puller works beside the road with a drummer, who plays loudly to cover the screams. The drummer has a badly swollen cheek, and is begging her customers in whispers not to tell her."
        Told =
          Some
              "At a tooth puller's chair beside the road, a drummer played loudly to cover the screams. He had a badly swollen cheek of his own, and between customers he begged everybody in a whisper not to tell the tooth puller."
        Choice = "His secret keeps him from the chair, and the tooth is getting worse."
        People =
          [ { Look = "a drummer with a scarf round his jaw"
              Pronouns = Pronouns.He }
            { Look = "a tooth puller with spotless pliers"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "round-the-hill"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A guide is leading six rich gentlemen round the same hill for the third time, because they have paid for a long journey through the wilds. Behind their backs he holds out a coin for silence."
        Told =
          Some
              "Six rich gentlemen, roped together, were following their guide round the same small hill for the third time. They had paid for a long journey through the wilds, and behind their backs the guide held out a coin for silence."
        Choice = "Happy gentlemen and a guide's wages, against one awkward truth."
        People =
          [ { Look = "a hill guide with a coiled rope"
              Pronouns = Pronouns.He }
            { Look = "a rich gentleman in a new fur hat"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "giant-nose"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A stone nose as big as a cow is going uphill on an ox cart, for a statue that somebody else carved. The carver rides in the left nostril and offers the right one to anybody going the same way."
        Told =
          Some
              "A stone nose as big as a cow was going uphill on an ox cart, to be fixed to a statue that somebody else had carved. The nose's maker rode in the left nostril, and offered the right one to anybody going the same way."
        Choice = "A snug seat, with a carver who has just begun to doubt the measurements."
        People =
          [ { Look = "a stone carver with a folding rule"
              Pronouns = Pronouns.They } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "confident-landlord"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A cobbler in a borrowed top hat is practising a confident manner. She has learned at {place} that nobody owns her street, and that she paid thirty years of rent to a man who only sounded sure."
        Told =
          Some
              "Up and down the verge strode a cobbler in a borrowed top hat, practising a confident manner. She had learned at {place} that nobody owned her street, and that she had paid thirty years of rent to a man who only sounded sure."
        Choice = "She could free her neighbours from the rent, or start collecting it herself."
        People =
          [ { Look = "a cobbler with a borrowed top hat"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "stout-laundress"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A laundress stands at a post, reading aloud a notice that offers a reward for her. She hit a bailiff with a wet sheet, but she disputes the word stout and wants other opinions."
        Told =
          Some
              "A laundress stood at a post, reading aloud a notice that offered a reward for her. She agreed that she had hit the bailiff with a wet sheet, but she disputed the word stout, and wanted other opinions."
        Choice = "There is a reward for her, and she only asks for a kind word."
        People =
          [ { Look = "a laundress with rolled sleeves"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "meadow-without-catch"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A cowherd with thirty cows stands at the open gate of a great meadow that its owner has given to her village for ever. She will not go in until somebody finds the catch."
        Told =
          Some
              "Thirty cows stood behind a cowherd at the open gate of a great meadow. She told everybody who passed that its owner had given it to her village for ever, and that she would not go in until somebody had found the catch."
        Choice = "The grass is free, unless she is right to be suspicious."
        People =
          [ { Look = "a cowherd with a hazel stick"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "goose-post"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A wild goose has made her nest in a letter carrier's open satchel, on top of the letters, and laid two eggs. The carrier has been pecked twice and wants help to get the post out."
        Told =
          Some
              "In a letter carrier's open satchel sat a wild goose, on top of all the letters and two new eggs. The carrier had been pecked twice already, and wanted help to get the post out from under her."
        Choice = "People are waiting for those letters, and the goose is settled on her eggs."
        People =
          [ { Look = "a letter carrier with a pecked hand"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "thirty-under-roof"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Thirty people are standing in a field with a whole barn roof held up on poles above their heads, and it is back to front. All of them are giving orders, and they need one voice to turn them."
        Told =
          Some
              "Thirty people stood in a field with a whole barn roof held up on poles above their heads, and it was back to front. All thirty were giving orders, and the carpenter among them begged for one voice to turn them together."
        Choice = "One clear voice could turn the roof, and one wrong word could drop it."
        People =
          [ { Look = "a carpenter with a pole on each shoulder"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "carried-sow"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A swineherd is carrying a full-grown sow across his shoulders over the rocks because she has cut her foot. His knees are shaking, and he wants somebody to take the back half of her."
        Told =
          Some
              "A swineherd came over the rocks with a full-grown sow across his shoulders, because the animal had cut its foot. His knees were shaking, the sow was losing its temper, and he wanted somebody to carry the back end."
        Choice = "The back half is the half that kicks."
        People =
          [ { Look = "a swineherd with a sow on his shoulders"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "gallows-washing"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "Small shirts and stockings are pegged along the beam of a gallows beside the road. The trapdoor lever is tied back with ribbon, and a rocking chair stands on the trap."
        Told =
          Some
              "Small shirts and stockings hung pegged along the beam of a gallows beside the road. Somebody had tied back the lever of the trapdoor with ribbon, and put a rocking chair on the trap."
        Choice = "A family makes good use of it, but the law may want it back."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "oak-in-splints"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A broken bough on an oak is set in splints and held up by a bedsheet sling. A dozen people have signed the splints, and the saw at the foot is locked in a chain."
        Told =
          Some
              "The broken bough of an oak beside the road had been set in splints and hung in a bedsheet sling. A dozen people had signed the splints, and at the foot lay a big saw, padlocked in a chain."
        Choice = "Twelve people want the tree mended, and somebody owns that saw."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "swan-strongbox"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "An iron strongbox sits on a tiny island in a duck pond, underneath a very large swan on her nest. A bent rake, two snapped oars and one boot float near the bank."
        Told =
          Some
              "An iron strongbox sat on a tiny island in the pond beside the road, and a very large swan sat on the strongbox. Near the bank floated a bent rake, two snapped oars and somebody's left boot."
        Choice = "The swan guards it well, and does not care whose it was."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "bear-ladder"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A deep pit dug to trap a bear lies open beside the road, with sharp stakes stacked ready. Somebody has put a stout ladder down into it, and the rungs are scored with claws all the way up."
        Told =
          Some
              "Beside the road lay an open pit, dug deep to trap a bear. Somebody had lowered a stout ladder into it, wide enough for the bear, and claws had scored every rung from the bottom to the top."
        Choice = "The bear has a friend, and the trapper has a family to feed."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "sliced-leg"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A wooden leg lies beside the road in a polished boot. Five thin slices have been sawn off the top, one at a time, and tied to it with thread like a little pile of biscuits."
        Told =
          Some
              "A wooden leg in a polished boot lay beside the road. Somebody had been making it shorter, sawing one thin slice at a time from the top, and the five slices hung from it on a thread like a little pile of biscuits."
        Choice = "Its owner may think he limps from age, and somebody at home knows better."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "lifted-seal"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "Forty love letters lie in a bundle beside the road, all sent back to the writer as if unopened. The seal of the last one has been lifted with a hot knife and pressed down again."
        Told =
          Some
              "Forty love letters lay beside the road in a bundle, all sent back to the writer. The seals on thirty-nine had never been broken, but the last had been lifted with a hot knife and pressed carefully down again."
        Choice = "The writer would surely want to know, and the reader wanted it hidden."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "bed-nine-slippers"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A pair of dancing slippers hangs on the hedge, the soles worn right through. Inside each one is stamped: Infirmary, Bed Nine, Not to Walk."
        Told =
          Some
              "Dancing slippers hung by their ribbons beside the road, with both soles worn right through. The stamp inside each one said that they belonged to an infirmary, to the patient in bed nine, who must not walk."
        Choice = "The nurse should perhaps be told, but the patient seems to be getting better."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "horn-and-bowls"
        Kind = MetKind.Find
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A hunting horn hangs from a branch beside the road, its mouthpiece worn bright. Under it stand four bowls as wide as cartwheels, licked clean, and the bark round them is rubbed off to shoulder height."
        Told =
          Some
              "A hunting horn hung from a branch beside the road, its mouthpiece worn bright with use. Beneath it stood four feeding bowls as wide as cartwheels, all licked clean, with coarse grey hairs stuck to the rims."
        Choice = "One note may bring something hungry, or something that expects a friend."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "penny-lock"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A locksmith charges a penny a try at opening her iron chest, and whoever opens it keeps the pennies inside. One young man has been trying for three days, and she has started to give him soup and hints."
        Told =
          Some
              "For a penny a try, a locksmith let people pick the lock of her iron chest and win all the pennies inside. One young man had been at it for three days, and she had started to give him meals and hints."
        Choice = "Whoever opens the chest wins the pennies and ends his three days' work."
        People =
          [ { Look = "a locksmith with a jar of pennies"
              Pronouns = Pronouns.She }
            { Look = "a young lock picker with ink on his fingers"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "faces-face-down"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A road mender sits breaking stones on the verge. He cuts a small laughing face into each one, then lays it on the pile face down, and he does not look up or ask for anything."
        Told =
          Some
              "The road mender on the verge broke his stones to size, cut a small laughing face into each one, and laid it on the pile face down. He asked for nothing, and he did not look up from his work."
        Choice = "Every face will go under the wheels unless somebody speaks up for one."
        People =
          [ { Look = "a road mender with a very small chisel"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "organ-mules"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Nine mules are climbing with a church organ in pieces on their backs, and will only walk while it plays. The driver offers the tenth mule's saddle to anybody who will squeeze the bellows."
        Told =
          Some
              "Nine mules were climbing with a church organ in pieces on their backs, and they would only walk while one of its pipes was sounding. Their driver had a tenth mule, with an empty saddle for anybody willing to squeeze the bellows."
        Choice = "The seat is easy, but the whole hillside will hear the tune."
        People =
          [ { Look = "a mule driver with wool in her ears"
              Pronouns = Pronouns.She } ]
        Ride = true
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "broom-dance"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A huge quarryman is dancing along a flat rock with a broom in his arms, counting aloud. He has promised his daughter a dance at her wedding, and so far has learned only the steps that go left."
        Told =
          Some
              "On a flat rock a huge quarryman was dancing with a broom in his arms, counting aloud. He had promised his daughter one dance at her wedding, and so far he had learned only the steps that went left."
        Choice = "He has not asked for help, and the wedding needs a step to the right."
        People =
          [ { Look = "a quarryman with a broom"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "fifth-listener"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A juror with her collar turned up has told a verdict to four people on the way from {place}, swearing each to silence. The court has not read it out yet, and she plainly wants a fifth."
        Told =
          Some
              "The juror by the milestone had her collar turned up and a verdict she could not keep to herself. She had told four people on the way from {place}, although the court had not read it out, and she plainly wanted a fifth."
        Choice = "Listening would ease her, but the accused has not heard it yet."
        People =
          [ { Look = "a juror with her collar turned up"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "praised-donkey"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "Two actors on a trunk read a letter from {place} about their last play, which praises the donkey and names neither of them. He wants the donkey dismissed, and she wants its part made longer."
        Told =
          Some
              "Side by side on a trunk, two actors were reading a letter from {place} about their last play, which praised their donkey and named neither of them. He wanted the donkey dismissed, and she wanted its part made longer."
        Choice = "The donkey fills the seats, and it is breaking an actor's heart."
        People =
          [ { Look = "an actor with a paper crown"
              Pronouns = Pronouns.He }
            { Look = "an actress in a painted cloak"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "judges-alphabet"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A tutor lets out news he swore to keep: the new judge cannot read, and nods at every paper. He is teaching the judge in secret, has got him as far as G, and is proud of him."
        Told =
          Some
              "A tutor with a slate under his arm could not keep his secret any longer. The new judge could not read, and nodded at every paper, but in private lessons had got as far as the letter G, and the tutor was very proud."
        Choice = "The judge is trying hard, and so far people are tried by his nods."
        People =
          [ { Look = "a tutor with a slate under his arm"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "flat-riding-master"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A riding master lies flat on the grass in perfect boots and says he is admiring the sky. His back has locked, he cannot get up, and he will not say so."
        Told =
          Some
              "Flat on his back on the grass lay a riding master in perfect boots, who claimed to be admiring the sky. His back had locked and he could not get up, but he would only hint at it."
        Choice = "Helping him up means letting him know that somebody noticed."
        People =
          [ { Look = "a riding master in perfect boots"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "twelfth-knife"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A knife thrower has put eleven knives neatly round a chalk figure on a board, and the twelfth through its elbow. She wants a living person to stand there, because she says that only chalk makes her careless."
        Told =
          Some
              "Eleven knives stood neatly round a chalk figure on a board, and the twelfth had gone through its elbow. The knife thrower wanted a living person to stand there instead, for she swore that only chalk made her careless."
        Choice = "She needs somebody's trust, and she has just missed."
        People =
          [ { Look = "a knife thrower with one knife left"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "long-bench"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A shy thatcher and a shy dairymaid sit at opposite ends of a long bench, looking away from each other. Each has told the matchmaker, in secret, of liking the other, and she wants somebody else to let it slip."
        Told =
          Some
              "At opposite ends of a long bench sat a thatcher and a dairymaid, looking hard in opposite directions. Each had confessed to the matchmaker a liking for the other, and she, sworn to silence twice, wanted a stranger to let it slip."
        Choice = "Two kept secrets, or two people who might share the middle of a bench."
        People =
          [ { Look = "a matchmaker with a finger to her lips"
              Pronouns = Pronouns.She }
            { Look = "a thatcher with straw in his hair"
              Pronouns = Pronouns.He }
            { Look = "a dairymaid with very red ears"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "howling-lesson"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A forester is teaching himself to howl like a wolf, for no reason but pleasure. He wants somebody to stand further off among the trees and howl back, so that he can hear what he is doing wrong."
        Told =
          Some
              "With his head thrown back, a forester was teaching himself to howl like a wolf, for no reason but pleasure. He wanted somebody to stand further off among the trees and howl back, so that he could hear his mistakes."
        Choice = "It is good fun, and real wolves may join the lesson."
        People =
          [ { Look = "a forester with a red throat"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "peeping-bricks"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A high brick wall with no gate runs beside the road. One brick is out at a grown man's eye level, one at a child's and one at a dog's, all worn smooth by faces."
        Told =
          Some
              "Beside the road ran a high brick wall with no gate. One brick had been taken out at eye level, another at a child's height and a third at a dog's, and faces had worn all three smooth."
        Choice = "One look would settle it, unless somebody is looking out."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "windmill-portraits"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A windmill turns beside the road with a large oil painting nailed to each of its four sails. The same stern old woman sits in all four, going round head over heels."
        Told =
          Some
              "On each sail of the windmill beside the road somebody had nailed a large oil painting. The same stern old woman sat in all four, and round she went, head over heels, with every turn of the sails."
        Choice = "Somebody enjoys this very much, and the old woman may not know."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bitten-rail"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Benches for a hundred people stand in rows in front of a cave, all facing its dark mouth. An iron rail protects the front row, and there are deep tooth marks along the top of it."
        Told =
          Some
              "Rows of benches for a hundred people stood beside the road, all facing the dark mouth of a cave. An iron rail protected the front row, and deep tooth marks ran along the top of it."
        Choice = "There may be a fine show here, and the best seats look the worst."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "cliff-swing"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A swing hangs from a pine at the lip of a cliff, so that every push carries the seat out over the drop. The seat is polished with use, and one rope is mended in eleven places."
        Told =
          Some
              "A swing hung from a pine at the edge of a cliff, and one good push would send it far out over the drop. Long use had polished the seat, and one of the ropes had been mended in eleven places."
        Choice = "It must be a glorious ride, and the rope has broken before."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "tugging-wool"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A ball of red wool lies in the road. Its loose end runs away through the grass and out of sight, and every so often something at the far end gives it a tug."
        Told =
          Some
              "A ball of red wool lay at the side of the road, with its loose end running off through the grass and out of sight. Every so often something at the far end gave it a sharp tug."
        Choice = "Follow the wool, or tug back and see what comes."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "sleeping-sketches"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A sketchbook lies on the bank, full of drawings of the same fat man asleep: in church, in a boat, up a ladder. In the last drawing he has one eye open."
        Told =
          Some
              "The sketchbook on the bank beside the road held forty drawings of the same fat man asleep, in church, in a rowing boat, even up a ladder. In the very last one he had an eye open."
        Choice = "The artist may want it back, and the fat man may want it more."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "waxed-rope"
        Kind = MetKind.Find
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A coil of climbing rope hangs on a spike of rock, ready for use. In the middle it has been cut half through, and the cut is filled with wax and rubbed with dirt."
        Told =
          Some
              "A good climbing rope hung coiled on a spike of rock beside the road, ready for the next climber. Halfway along, a plug of brown wax had begun to crack, and under it the rope had been cut half through."
        Choice = "A climber should be warned, and the one with the knife may be watching."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "stuck-stilts"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "High above the road, a stilt seller sways on the tallest pair he has ever made. He has learned to climb up and to walk on them, but not to come down, and he still wants a sale."
        Told =
          Some
              "High above the road, a stilt seller swayed on the tallest pair he had ever made. He had learned how to get up and how to walk, but not how to get down, and he wanted help without losing a sale."
        Choice = "Getting him down safely may show every buyer what is wrong with stilts."
        People =
          [ { Look = "a stilt seller with grass stains on both elbows"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "rugs-from-afar"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A rug seller tells every customer how his rugs crossed deserts to reach him. Under the table behind him his mother is knotting the next one, and she keeps calling out corrections to the story."
        Told =
          Some
              "Every rug on the roadside stall had crossed three deserts, or so the rug seller told his customers. Under the table, in plain sight, his mother sat knotting the next one, and she kept correcting the names of the deserts."
        Choice = "A handsome rug at a desert price, or the truth in front of customers."
        People =
          [ { Look = "a rug seller in curly yellow slippers"
              Pronouns = Pronouns.He }
            { Look = "a rug maker with wool in her hair"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "paid-to-lose"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A wrestler in a spangled belt waits in a roped ring amid a full crowd. She has paid a man to come and lose to her, has never seen his face, and winks at every stranger who comes by."
        Told =
          Some
              "In a roped ring beside the road, with a full crowd round it, a wrestler waited. She had paid a man to come and lose to her, but she had never seen his face, so she winked hopefully at every stranger."
        Choice = "Playing the loser cheats the crowd, and playing to win cheats her."
        People =
          [ { Look = "a wrestler in a spangled belt"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "eighty-chairs"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Eighty villagers are climbing the hill with kitchen chairs on their backs. Their landlord will not answer letters, so they mean to sit down round his house until he comes out, and they have brought some spare chairs."
        Told =
          Some
              "Eighty villagers were climbing the hillside with kitchen chairs on their backs. Their landlord would not answer letters, so they meant to sit down all round his house until he came out, and they had brought spare chairs for anybody who would join them."
        Choice = "More chairs may move the landlord, and he will see who sits in them."
        People =
          [ { Look = "a village midwife with a rocking chair"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "stolen-name-board"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A mayor and six councillors are carrying their own town's name board into the hills to hide it. A duke is coming to stay with ninety guests at the town's expense, and they want him to ride straight past."
        Told =
          Some
              "Puffing over the rocks, a mayor and six councillors were carrying off their own town's name board to hide it. A duke meant to stay with ninety guests at the town's expense, and they wanted him to ride straight past."
        Choice = "The town keeps its dinners, unless a duke learns who hid the board."
        People =
          [ { Look = "a mayor with her chain tucked in"
              Pronouns = Pronouns.She }
            { Look = "a town councillor with a spade"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "bun-for-letter"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A letter carrier sits on her bag, telling private news from {place} that comes from letters she has opened. She offers the next one in return for a bun."
        Told =
          Some
              "Before anybody asked, the letter carrier sitting on her bag began to tell the news from {place}. All of it was private, all of it came from letters she had opened, and she offered the next one in return for a bun."
        Choice = "Good gossip costs one bun, and somebody else's privacy."
        People =
          [ { Look = "a letter carrier with crumbs on her bag"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "rude-third-verse"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A fiddler is happily writing down the rude words that people at {place} have put to his solemn wedding march. Nobody ever sang anything of his before, and he wants a third verse."
        Told =
          Some
              "With great care, a fiddler on the bank was writing down the rude words that people at {place} had put to his solemn wedding march. Nobody had ever sung anything of his before, and he was looking for somebody to supply a third verse."
        Choice = "A third verse would delight him, and be sung at some poor bride."
        People =
          [ { Look = "a fiddler with ink on his chin"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "pencilled-rings"
        Kind = MetKind.News
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A forester kneels on the stump of an oak that a king is said to have planted. Cups of its wood are sold at {place}, but its rings make it younger than her aunt, and she wants help drawing more."
        Told =
          Some
              "A forester knelt with a pencil at the stump of an oak that a long dead king was said to have planted. Cups of its wood sold well at {place}, but she had counted only sixty rings, and she wanted help drawing more."
        Choice = "A few pencil lines would save a good tale, and cheat whoever buys the cups."
        People =
          [ { Look = "a forester with a sharp pencil"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "half-shaved-drover"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A barber has shaved exactly half of a huge drover's beard and then caught the hiccups. The drover sits very still and wants somebody with a steadier hand to take the razor and finish."
        Told =
          Some
              "On a stool by the road sat a huge drover with exactly half a beard, keeping very still. His barber had caught the hiccups, and the drover wanted somebody with a steadier hand to take the razor and finish."
        Choice = "He would rather risk a stranger's hand than go home with half a beard."
        People =
          [ { Look = "a drover with half a beard"
              Pronouns = Pronouns.He }
            { Look = "a barber with the hiccups"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "nine-clean-shirts"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Nine ploughmen in clean shirts are pushing one another forward at the roadside. They have come to say sorry to the tinker across the road, whose singing they laughed at, and none of them will go first."
        Told =
          Some
              "Nine big ploughmen in clean shirts were pushing one another forward at the side of the road. They had come to say sorry to the tinker on the other side, whose singing they had laughed at, and not one dared go first."
        Choice = "Somebody could begin for them, but the apology would be a little less theirs."
        People =
          [ { Look = "a ploughman in a very clean shirt"
              Pronouns = Pronouns.He }
            { Look = "a tinker with her back turned"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "quarrymans-nose"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "An old quarryman stands with both hands flat against a leaning slab as tall as a house, while his daughter wedges stones under it. He asks for only one thing, which is that somebody scratch his nose."
        Told =
          Some
              "An old quarryman stood with both hands flat against a leaning slab as tall as a house, while his daughter crawled about wedging stones under it. He asked for only one thing, and that was somebody to scratch his nose."
        Choice = "It is a very small favour, in a very bad place to stand."
        People =
          [ { Look = "a quarryman with an itching nose"
              Pronouns = Pronouns.He }
            { Look = "a wedge cutter with stone chips in her hair"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "velvet-stocks"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "The stocks beside the road are padded with red velvet. Within reach of a prisoner's hands is a shelf with a bottle of wine, a cheese knife and a book with the place marked."
        Told =
          Some
              "The stocks beside the road had been padded with red velvet. Just within reach of a prisoner's hands stood a little shelf with a bottle of wine, a cheese knife and a book with the place marked."
        Choice = "Who gets punished in such comfort, and who pays for the velvet?"
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "opened-cage"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A beast cage of thick iron stands on cart wheels beside the road, empty. Two bars have been bent apart by a tool from the outside, and the crowbar lies next to an uneaten leg of mutton."
        Told =
          Some
              "An iron cage for a large beast stood empty on its cart beside the road. Two of its bars had been forced apart from the outside, and the crowbar lay beside a whole leg of mutton, not yet touched."
        Choice = "The beast may be dangerous, and so may whoever wanted it free."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "bog-chimneys"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Nine chimney pots stick up out of the bog in a row, all that shows of a sunken street. A new rope ladder hangs down inside the tallest one, and a clean lunch basket is tied to the top."
        Told =
          Some
              "Nine chimney pots stuck up out of the bog in a row, the last of a street that had sunk there. A new rope ladder hung down inside the tallest, with a clean lunch basket tied at the top."
        Choice = "Somebody's old home lies down there, and so may somebody's neighbours' silver."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "mine-letterbox"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "The mouth of a mine is closed with thick planks, and every nail has been driven from the inside. A brass letterbox is fitted in the middle, polished, with a boot scraper set below it."
        Told =
          Some
              "Thick planks closed the mouth of a mine beside the road, and the points of the nails stuck outwards, for somebody had hammered them in from the inside. In the middle shone a polished brass letterbox, big enough for a loaf."
        Choice = "Whoever shut themselves in still wants post, but perhaps not callers."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "biting-teeth"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A set of wooden false teeth lies in the grass, still clamped on a torn piece of blue sleeve. The sleeve has a constable's button on it."
        Told =
          Some
              "Wooden false teeth lay in the grass beside the road, a full set, still clamped on a torn piece of blue sleeve. On the sleeve shone the brass button of a constable."
        Choice = "Return the teeth to their owner, or the evidence to the constable."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "new-fiddle-strings"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A fiddle hangs by its neck from a branch beside the road, all four strings cut through. Four new strings are tucked under the bridge, tied up in a bow with the scissors."
        Told =
          Some
              "From a branch beside the road hung a fiddle with all four of its strings cut through. Tucked beneath them lay four new strings, tied up with a ribbon, and on the same ribbon hung the scissors."
        Choice = "Somebody regrets the scissors, and the fiddler may not be ready to forgive."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "faithful-duck"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A painted wooden duck, the kind hunters float to draw real ones, lies beside the road. A live duck is sitting pressed against it, and has laid a row of water snails in front of its beak."
        Told =
          Some
              "A hunter's painted wooden duck lay beside the road, and a live duck sat pressed against its side. She had put a row of snails in front of its wooden beak, and none of them had been eaten."
        Choice = "The hunter's tool, or the only husband she seems to want."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "four-sleeved-jersey"
        Kind = MetKind.Find
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A knitted jersey is spread over a rock to air. It is as wide as a barrel, with four sleeves and a hole for a tail, and all four elbows have been darned."
        Told =
          Some
              "Over a rock beside the road somebody had spread a knitted jersey as wide as a barrel. It had four sleeves and a hole for a tail, and all four elbows had been darned with great care, more than once."
        Choice = "Something out there may be cold, and somebody may be brave enough to dress it."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "grandmother-driving"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A grandmother is learning to drive a four-horse wagon, while her teacher holds on to the seat with both hands. She can start, steer and go very fast, and offers a ride to anybody who passes."
        Told =
          Some
              "Behind four large horses, a grandmother was having her first driving lesson, and her teacher held on to the wagon seat with both hands. She could already go very fast, and she offered a ride to anybody who wanted to see her learn to stop."
        Choice = "A very quick ride with a driver who cannot yet stop."
        People =
          [ { Look = "a learner driver in her best bonnet"
              Pronouns = Pronouns.She }
            { Look = "a driving teacher with white knuckles"
              Pronouns = Pronouns.He } ]
        Ride = true
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "tearless-mourner"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "Four hired mourners are practising their weeping beside the road, and can be heard a long way off. The youngest cannot squeeze out one tear, and asks everybody who passes for the saddest thing they know."
        Told =
          Some
              "Four hired mourners were practising beside the road, and three of them howled so well that birds left the trees. The youngest could not squeeze out one tear, and asked everybody who passed for the saddest thing they knew."
        Choice = "A true sorrow would help, but it will be used at work."
        People =
          [ { Look = "an apprentice mourner with a dry handkerchief"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "shepherds-hat"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A shepherd lies in the heather, hiding from forty sheep that he has sold. They keep leaving their new owner to look for him, and he holds out his hat and coat to anybody willing to lead them back."
        Told =
          Some
              "Flat on his belly in the heather, a shepherd was hiding from forty sheep that he had sold. They kept leaving their new owner to look for him, and he held out his hat and coat to anybody willing to lead them back."
        Choice = "The buyer paid for forty sheep, and the sheep have chosen the shepherd."
        People =
          [ { Look = "a shepherd with heather in his hair"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "first-explorer"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A schoolmaster is planting a flag, sure that he is the first person ever to cross these hills. There is a wooden bench beside the flag, and he wants witnesses to sign his book."
        Told =
          Some
              "Beside a worn wooden bench, a schoolmaster was planting a flag to show that nobody had ever crossed these hills before him. He beamed at everybody who came by, and held out his book for witnesses to sign."
        Choice = "A signature would delight him, and his pupils would learn it as fact."
        People =
          [ { Look = "a schoolmaster with a home-made flag"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "deaf-countess"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A town crier has shouted all the way from {place} that the old countess is dead, but the message says deaf. He holds out the paper and wants somebody to agree that the f looks like a d."
        Told =
          Some
              "A town crier sat with his bell between his feet. All the way from {place} he had shouted that the old countess was 'dead', but the paper said 'deaf', and he wanted somebody to agree that the writing was bad."
        Choice = "Will anybody comfort the crier, or tell him to go and unsay it?"
        People =
          [ { Look = "a town crier with a crumpled paper"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "grocers-chair"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A retired grocer sits barefoot, having given away his boots, house and best chair because a doctor thought him dying. He has heard from a better doctor at {place} that he is perfectly well, and wants the chair back."
        Told =
          Some
              "Barefoot on the bank sat a retired grocer, who had given away his boots, house and best chair because a doctor thought him dying. He had heard from a better doctor at {place} that he was perfectly well, and he wanted the chair back."
        Choice = "An old man needs his chair, and somebody has thanked him for it with tears."
        People =
          [ { Look = "a retired grocer with bare feet"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "forty-trousers"
        Kind = MetKind.News
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A line of people far apart in the fields passes on a message from {place} by waving flags. The nearest, a woman with two pillowcases, reads it as forty trousers and wants advice before she waves it on."
        Told =
          Some
              "Across the open fields stood a long line of people, passing on a message from {place} by waving flags. The nearest of them, a woman with two pillowcases, had just read it as forty trousers, and she wanted advice before waving it on."
        Choice = "She can pass on forty trousers faithfully, or guess what was meant."
        People =
          [ { Look = "a flag waver with two pillowcases"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "dead-mans-ears"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A portrait painter has painted a dead man from his widow's description, all but the ears. The widow sits beside the easel, studying the ears of everybody who passes, for a pair to copy."
        Told =
          Some
              "Beside a painter's easel sat a widow, studying the ears of everybody who passed. The painter had done her dead husband's portrait from her description, all but the ears, and the two of them wanted a pair to copy."
        Choice = "She may get her husband's face back, wearing a stranger's ears."
        People =
          [ { Look = "a portrait painter with a brush behind his ear"
              Pronouns = Pronouns.He }
            { Look = "a widow with a folding stool"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "second-cup"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "An old lace seller has set out two cups on a cloth and says that she is expecting somebody. Nobody is coming, and she has moved over to leave room on the cloth."
        Told =
          Some
              "Two cups stood on a cloth beside an old lace seller, who said that she was expecting somebody. Nobody was coming, as she well knew, but she had moved over to leave room and kept glancing at the empty place."
        Choice = "She wants company, and would be ashamed to be caught asking for it."
        People =
          [ { Look = "a lace seller with two cups"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "boat-in-peat"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A peat cutter has uncovered a long wooden boat lying whole in the bog, black as coal. She wants to lift it out in one piece, and needs many more arms than her own two."
        Told =
          Some
              "In the bog a peat cutter had just uncovered a long wooden boat, black as coal and quite whole. She wanted to lift it out in one piece, and needed many more arms than her own two."
        Choice = "The boat may crack in the air, but nobody can see it under the peat."
        People =
          [ { Look = "a peat cutter with black arms"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "knee-high-rope"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A grey-haired rope dancer has stretched her rope between two rocks, no higher than a knee. She has not dared step on one since her fall, and wants somebody to walk beside her and lend one finger."
        Told =
          Some
              "Between two rocks a grey-haired rope dancer had stretched her rope, no higher than a knee, and she stood looking at it. She had not dared step on one since her fall, and wanted somebody to walk beside her and lend one finger."
        Choice = "One finger may give her back her nerve, or let her fall again."
        People =
          [ { Look = "a rope dancer with grey hair"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "wren-cannon"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A loaded cannon points straight down the road, and a wren has nested in its mouth. The gunner has built the bird a tiny porch, and left the powder and the match beside the wheel."
        Told =
          Some
              "The cannon beside the road pointed straight along it, loaded, with a wren's nest in its mouth. The gunner had built a tiny wooden porch for the bird, and yet powder and a match lay ready beside the wheel."
        Choice = "The wren keeps the gun quiet, but only while the gunner stays fond of her."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "sorry-cabbages"
        Kind = MetKind.Sight
        Land = Some Terrain.Open
        Ends = []
        Text =
          "Cabbages are planted in a field beside the road in letters as long as carts, and they spell SORRY. The next word is only dug, not planted, the start of a name, raked out twice."
        Told =
          Some
              "Cabbages in the field beside the road had been planted to spell SORRY, in letters as long as carts. Somebody had dug the start of a name after it, and had raked the name out again, twice."
        Choice = "A public apology, or a private shame for the one who gets named."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "seven-hats"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "Two lines of white posts lead out over the bog from the same stone. One line goes to a hut with a green door, and the other stops at seven hats lying on the moss."
        Told =
          Some
              "Two lines of white posts led out over the bog from one stone beside the road. One went to a hut with a green door, and the other stopped far out, where seven hats lay on the moss."
        Choice = "Somebody set out both lines, and only one should be left standing."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "pillar-pig"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A fat pig looks down from the top of a rock pillar taller than a house. It has a trough, a straw bed and a little painted roof up there, and there is no ladder."
        Told =
          Some
              "From the top of a rock pillar taller than a house, a fat pig looked down at the road. Up there it had a full trough, a straw bed and a little painted roof, but nowhere stood a ladder."
        Choice = "The pig seems content, and somebody has gone to great trouble to keep it."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "mule-medal"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A soldier's medal for courage lies in the grass on a faded ribbon. The soldier's name on the back is scratched out with a knife, and MULE is cut there instead."
        Told =
          Some
              "In the grass beside the road lay a soldier's medal for courage on a faded ribbon. On the back somebody had scratched out his name with a knife, and had cut the word MULE in its place."
        Choice = "An honest soldier wanted this known, and his regiment may not."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "rose-insults"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A folded tablecloth lies beside the road, embroidered with roses. Among the petals, in stitches too small to read from a chair, is a rude remark about each guest at a wedding."
        Told =
          Some
              "Embroidered all round with roses, a fine tablecloth lay folded beside the road. Among the petals, in stitches too small to notice at dinner, ran a rude remark about every guest at somebody's wedding."
        Choice = "Beautiful work, and the end of a family's peace if anybody reads it."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "bog-butter"
        Kind = MetKind.Find
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A keg black with age pokes out of the bog, full of butter that somebody buried lifetimes ago. A fresh slice has been cut from it, and a bread knife and half a loaf lie on the lid."
        Told =
          Some
              "Out of the bog beside the road poked a keg of butter, buried there lifetimes ago and black with age. Somebody had lately cut a slice from it, and had left the bread knife and half a loaf on the lid."
        Choice = "It may be a rare treat or a bad stomach, and somebody has tried it."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "geese-in-tar"
        Kind = MetKind.Traveller
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A drover is walking her geese through a tray of warm tar and then a tray of sand, which gives them shoes for the long walk to market. The last forty have watched this and will not go in."
        Told =
          Some
              "Two hundred geese were getting shoes beside the road, by walking through a tray of warm tar and then a tray of sand. The last forty had watched the others and refused, and their drover wanted more hands."
        Choice = "Forty sore-footed geese on the road, or forty angry ones in the tar."
        People =
          [ { Look = "a goose drover with tar up to her knees"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "truffles-of-coal"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A pig trainer is selling the truffles that his clever pig dug up, set out in rows on a clean cloth. They are lumps of good coal, and he is delighted with them."
        Told =
          Some
              "In neat rows on a clean cloth, a pig trainer had set out the black truffles that his clever pig had dug up. They were lumps of good coal, and he was selling them happily at two coppers each."
        Choice = "The truth could make him rich and put a mine under his neighbours."
        People =
          [ { Look = "a pig trainer with a black smear round his mouth"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "quarrel-outing"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "An old couple have walked two miles from home to have a good quarrel where the neighbours cannot hear. Now that they are here they cannot think of anything to quarrel about, and ask for a suggestion."
        Told =
          Some
              "Two miles from home, an old couple had put down their lunch basket to have a good loud quarrel where no neighbour could hear. Neither could think of a subject, and they asked every passer-by to suggest one."
        Choice = "A harmless subject makes a dull quarrel, and a good one may last."
        People =
          [ { Look = "a retired baker with rolled sleeves"
              Pronouns = Pronouns.She }
            { Look = "a retired baker with a lunch basket"
              Pronouns = Pronouns.They } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "shouted-courtship"
        Kind = MetKind.Traveller
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A charcoal burner has courted a man by shouting across the valley for a year, and has never seen him closer than half a mile. She is going over at last, and wants somebody to walk with her."
        Told =
          Some
              "For a year a charcoal burner had courted a man by shouting to him across the valley, and she had never seen him closer than half a mile. She was going over to him at last, and wanted company for the walk."
        Choice = "Up close he may be a joy, or only a good loud voice."
        People =
          [ { Look = "a charcoal burner in a borrowed hat"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "slow-reeve"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A plasterer is walking home as slowly as he can. He has heard at {place} that his village has elected him reeve, though he voted against himself, and he wants company with a long story."
        Told =
          Some
              "A plasterer was walking home as slowly as a man can. He had heard at {place} that his village had elected him reeve, although he had voted against himself, and he wanted company from anybody with a long story."
        Choice = "Every story gives him a rest and keeps his village without a reeve."
        People =
          [ { Look = "a plasterer with white eyebrows"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "borrowed-trout"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "A drover once made up a trout with two heads for a laugh at {place}, and now strangers tell him who has eaten it. He wants one person to believe that he lied."
        Told =
          Some
              "The drover by the signpost wanted one person to believe that he had lied. He had made up a trout with two heads for a laugh at {place}, and now strangers kept telling him who had eaten it."
        Choice = "The truth needs one believer, but the trout makes a much better story."
        People =
          [ { Look = "a drover with a sunburnt neck"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "hasty-grandfather"
        Kind = MetKind.News
        Land = None
        Ends = []
        Text =
          "An old thatcher in slippers tells everybody that it is a girl. He ran out before he heard her name, her weight or how his daughter is, so he makes up the answers."
        Told =
          Some
              "In his slippers, an old thatcher trotted along telling everybody that he had a granddaughter. He had run out before he heard the baby's name, her weight or how his daughter was, and since people kept asking, he had begun to make up the answers."
        Choice = "Let him enjoy his news, or send him home to learn the rest of it."
        People =
          [ { Look = "an old thatcher in his slippers"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "second-hermit"
        Kind = MetKind.News
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A hermit has come down from his cave to tell somebody that a second hermit has moved in across the valley. He has combed his beard, and asks whether it would be wrong to call on her."
        Told =
          Some
              "Down from his cave for the first time in years, a hermit had to tell somebody that a second hermit had moved in across the valley. He had combed his beard, and he asked whether it would be wrong to call on her."
        Choice = "He might gain a friend, and she came here to be alone."
        People =
          [ { Look = "a hermit with a combed beard"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "under-the-copper"
        Kind = MetKind.Need
        Land = None
        Ends = []
        Text =
          "A copper brewing pan as wide as a cart lies upside down by the road, with a brewer inside it. She asks for strong arms to lift the rim, and for no jokes until she is out."
        Told =
          Some
              "From inside a copper brewing pan as wide as a cart, upside down by the road, came the voice of the brewer who had tried to carry it alone. She wanted strong arms to lift the rim, and no jokes until she was out."
        Choice = "The pan could break toes, and the jokes are hard to keep in."
        People =
          [ { Look = "a brewer with a muffled voice"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "farmer-in-harness"
        Kind = MetKind.Need
        Land = Some Terrain.Open
        Ends = []
        Text =
          "A farmer has strapped himself into the harness and is pulling his own plough, while his horse stands and watches. He wants to learn why she sulks, and needs somebody to steer and shout at him."
        Told =
          Some
              "Strapped into the harness, a farmer was pulling his own plough while his horse stood by and watched. He meant to find out what made her sulk, and he needed somebody to steer from behind and shout at him properly."
        Choice = "A foolish hour behind the plough might do the horse some good."
        People =
          [ { Look = "a farmer in a horse's harness"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "listening-to-pines"
        Kind = MetKind.Need
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A fiddle maker is tapping pines with a small hammer to find the one that rings best. Her own hearing has gone, and she wants somebody to press an ear to each trunk and tell her what they hear."
        Told =
          Some
              "From pine to pine went a fiddle maker with a small hammer, tapping each trunk to find the one that rang best. Her own hearing had gone, and she wanted somebody to press an ear to the bark and describe the sound."
        Choice = "A careless answer would fell the wrong tree for a fiddle."
        People =
          [ { Look = "a fiddle maker with a small hammer"
              Pronouns = Pronouns.She } ]
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "bell-bath"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "A great bronze bell lies upside down on bricks, full of clean water. Soap, a towel and a long brush hang from its rim, and the name of its parish is half filed away."
        Told =
          Some
              "Upside down on a ring of bricks lay a great bronze bell, full of clean water for a bath. Soap and a towel hung from the rim, and the name of its parish had been half filed away."
        Choice = "A parish wants its bell, and somebody loves this bath."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "two-wells"
        Kind = MetKind.Sight
        Land = None
        Ends = []
        Text =
          "Two wells stand side by side. One has new paint, a silver cup and a rope that has never been wet, but the worn path leads to the other, which is nailed shut with one plank pulled up."
        Told =
          Some
              "Two wells stood side by side near the road. The first had new paint, a silver cup and a rope that had never been wet, but all the wear in the grass led to the second, which was nailed shut, with one plank pulled up."
        Choice = "One well looks safe and the other gets used."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "boat-in-pine"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A rowing boat sits in the top of a tall pine, freshly tarred and stocked with barrels. A ladder goes up to it, and six more pines nearby have been trimmed flat to take boats."
        Told =
          Some
              "High in a pine beside the road sat a rowing boat, freshly tarred and loaded with barrels of food. A ladder led up to it, and the tops of six more pines had been cut flat, ready for more boats."
        Choice = "A foolish fear of floods, or a warning for everybody lower down."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "knocking-wheel"
        Kind = MetKind.Sight
        Land = Some Terrain.Rough
        Ends = []
        Text =
          "A small water wheel in a hill stream turns a wooden fist, and the fist knocks on a door set in the rock. It has worn a dent in the door, and nobody has opened."
        Told =
          Some
              "A little water wheel in the stream turned a wooden fist, and the fist knocked, again and again, on a door set in the rock beside the road. It had worn a deep dent, and still the door stayed shut."
        Choice = "Somebody wants an answer very badly, and somebody else wants some peace."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "mushroom-soup"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A cookery book lies open beside the road at mushroom soup. Four husbands' names are written in the margin in one hand, and the first three are crossed out."
        Told =
          Some
              "Open at a recipe for mushroom soup, a cookery book lay beside the road. In the margin one hand had written the names of four husbands, and had crossed out the first three."
        Choice = "It may be only a list of who liked soup. The fourth husband might ask."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "racing-toad"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A fat toad sits in a small basket lined with silk, with the number seven painted on its back. Three winner's ribbons hang on the handle, and the lid has been left open."
        Told =
          Some
              "A fat toad sat in a silk-lined basket beside the road, with the number seven painted on its back. Three winner's ribbons hung from the handle, and though the lid stood wide open, the toad stayed where it was."
        Choice = "A champion belongs with its trainer, or in the nearest wet ditch."
        People = []
        Ride = false
        Risk = false
        Foe = None
        Needs = [] }
      { Id = "grandfathers-dose"
        Kind = MetKind.Find
        Land = None
        Ends = []
        Text =
          "A horse doctor's brown bottle stands beside the road, half empty. The label gives the dose for a horse, and under it somebody else has written a dose for Grandfather, twice as large."
        Told =
          Some
              "A horse doctor's brown bottle stood beside the road, already half empty. Its label gave the right dose for a horse, and below that somebody else had written the dose for Grandfather, which came to twice as much."
        Choice = "Grandfather may be in danger, or may be the strongest man in the district."
        People = []
        Ride = false
        Risk = true
        Foe = None
        Needs = [] } ]
