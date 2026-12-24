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
          "A jetty begins in dry grass, far from the lake that has shrunk away from it. It has been made longer again and again to reach the boats, and the last stretch is built of front doors."
        Told =
          Some
              "Beside the road a jetty began in dry grass, far from the lake that had shrunk away from it. It had been made longer again and again to reach the boats, and the last stretch of it was built of front doors."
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
              "An old man came by with a bedroll and his own cup, on his way from the third of his six children to the fourth, three weeks early. He was looking for somebody who would say that a leaking roof had turned him out."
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
          "Beside the road a bridge with three good arches stands in a dry field, where the river used to run. The toll box is still nailed to it, and there are bright new coins inside."
        Told =
          Some
              "A bridge with three good arches stood in a dry field, where the river used to run. The toll box was still nailed to it, and there were bright new coins inside."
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
              "On a milestone sat a cheerful weaver, eating an apple. A clerk at {place} had told her that the tax roll had listed her as dead for seven years, and she could not decide whether to correct it."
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
              Pronouns = Pronouns.He }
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
          "Between here and {place}, an eel catcher says, somebody has been emptying other people's traps and leaving a fair price in each. He wants to know who pays so well and never asks."
        Told =
          Some
              "An eel catcher with wet sleeves sat puzzling aloud: somewhere between that spot and {place}, somebody had been emptying other people's traps and leaving a fair price in each. He wanted to know who paid so well and never asked."
        Choice = "Who pays a fair price for eels and will not ask first?"
        People =
          [ { Look = "an eel catcher with wet sleeves and a full purse"
              Pronouns = Pronouns.He } ]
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
              "A young court clerk was up to his knees in a bog, holding a lunch list. A gust had emptied his satchel, and he had got the bills back as well, but the verdicts had gone farthest out, and he could not swim."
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
          "A horse doctor says that horses are coughing in three inns, and all three bought hay at {place}. She wants to know what other travellers' beasts have been eating before she accuses anybody."
        Told =
          Some
              "A horse doctor was stopping travellers, with hay seeds in a paper. Horses were coughing in three inns, and all three had bought hay at {place}; before she accused anybody, she wanted to know what other travellers' beasts had been eating."
        Choice = "A wrong guess would ruin an honest hay seller."
        People =
          [ { Look = "a horse doctor with hay seeds in a paper"
              Pronouns = Pronouns.She } ]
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
              "An iron tyre glowed in a ring of fire, near a bare wheel that was pegged to the ground. It took three people with tongs to drop the tyre on, and the wheelwright was holding all three pairs himself."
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
          "A loom mender heard at {place} that the weavers of the district have agreed to cut every bolt of cloth a hand short. He is asking travellers to let him measure their shirts."
        Told =
          Some
              "A loom mender with a measuring stick was stopping travellers, and asking them to let him measure their shirts. He had heard at {place} that the weavers of the district had agreed to cut every bolt of cloth a hand short."
        Choice = "Buyers would get honest cloth, but every weaver in the district would be angry."
        People =
          [ { Look = "a loom mender with a measuring stick"
              Pronouns = Pronouns.He } ]
        Ride = false
        Risk = true
        Foe = None
        Needs = [] }
      { Id = "knackers-doubt"
        Kind = MetKind.Traveller
        Land = None
        Ends = []
        Text =
          "A horse slaughterer drives an empty cart with a healthy old plough horse tied behind. She has been paid to kill it, and offers a lift to anybody who can give her a reason not to."
        Told =
          Some
              "A horse slaughterer in a scrubbed leather apron was driving an empty cart, with a healthy old plough horse tied behind. She had been paid to kill it, and offered a lift to anybody who could give her a reason not to."
        Choice = "Can a healthy horse be saved without cheating the farmer who paid?"
        People =
          [ { Look = "a horse slaughterer in a scrubbed leather apron"
              Pronouns = Pronouns.She } ]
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
          "A shearer has heard at {place} that the wool buyers are staying away this year. The next village has just borrowed money against its fleeces, and he does not know whether to say so."
        Told =
          Some
              "A shearer sat with his blades rolled in a blanket, brooding on what he had heard at {place}: the wool buyers were staying away that year. The next village had just borrowed money against its fleeces, and he did not know whether to say so."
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
              "A gale had tipped an oak over, and in the pit under its roots sat an old woman with her knitting. The roots would spring back if the trunk were cut, so the sawyer sat on it with an idle saw, and wanted her talked out."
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
              "A cook in a clean apron stood holding out a dish with the last of a wedding pie. She had been dismissed when the wedding party fell ill, and she offered everybody a slice to prove that the pie was not to blame."
        Choice = "One slice may clear her name, and may put the eater to bed."
        People =
          [ { Look = "a cook in a clean apron, holding out a pie dish"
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
          "A young woman slows a racing cart so that people can jump on. The dust behind her is four uncles on horseback, who say that the horse is theirs, and her father's will says otherwise."
        Told =
          Some
              "A young woman with a will in her teeth stood at the reins of a racing cart, and slowed it so that people could jump on. The dust behind her was four uncles on horseback, who said that the horse was theirs; her father's will said otherwise."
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
          "Thunder is rolling round the hills, and a quarry carter is hauling twelve barrels of blasting powder under a wet sheet. He offers seats to anybody who will hold down the corners."
        Told =
          Some
              "A quarry carter with no eyebrows was hauling twelve barrels of blasting powder under a wet sheet, with an ear open for thunder. In a very gentle voice, he offered seats to anybody who would hold down the corners."
        Choice = "The seats are free, and lightning has already split a tree."
        People =
          [ { Look = "a carter with no eyebrows and a very gentle voice"
              Pronouns = Pronouns.He } ]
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
        Needs = [] } ]
