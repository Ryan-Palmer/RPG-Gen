/// The troubles that a story can turn on, and what drives whoever is behind them (#364).
module RPGGen.Core.Tables.Threats

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let threats: Threat list =
    [ { What = "Farm dogs have been taught to attack blue coats, and blue is what the tax clerks wear."
        Driver = "because the tax took the cow and left the bill"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "A company of players performs real local quarrels under real names, and the audiences have begun to fight in the street."
        Driver = "because a judge let a neighbour's lie stand and only a stage would hear the rest"
        Settings = [ Setting.City; Setting.Coast; Setting.Under ]
        Needs = [] }
      { What = "Streams have been turned into the old mine shafts, and the pits are flooding and closing."
        Driver = "because people are still sent down to a seam that has killed two whole shifts"
        Settings = [ Setting.Mountain; Setting.Under ]
        Needs = [] }
      { What = "Notices of plague have been nailed up around six healthy villages, and no cart will bring food in."
        Driver = "to stop an army from being lodged in those kitchens again"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Hundreds of beehives have appeared among the orchards, and every grower has been sent a bill for the blossom."
        Driver = "to be paid at last for what their bees have always done free"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "Wages in the valley are paid in tin tokens, good only at shops with a green door, where bread costs double."
        Driver = "to stop pay being drunk on the way home, as it was in the house they grew up in"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Shares are being sold in a harbour that does not exist, and the buyers have begun turning farms off the land it needs."
        Driver = "because the survey was wrong and they cannot bear to tell the first buyers, who were friends"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Families are paid to leave their villages for a new town, but only if they dig up their dead and bring them along."
        Driver = "because the last town they founded had no graves and nobody stayed"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Ferry crews on three rivers now refuse to carry anyone from one small town, and food is running short there."
        Driver = "because the town stood on the bank with ropes in its hands and argued while a ferry sank"
        Settings = [ Setting.Water ]
        Needs = [] }
      { What =
          "An unnamed giver has paid the toll on every bridge for years ahead, and the ferries are going out of business."
        Driver = "because a ferry crew finished its dinner while their husband lay ill on the far bank"
        Settings = [ Setting.Water ]
        Needs = [] }
      { What =
          "Three villages have each bought the same spring, from the same seller, with three different sets of papers."
        Driver = "to raise the cost of a channel that would water all three"
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { What = "The rescue boats of five harbours have been bought and laid up in a locked yard."
        Driver = "because the last rescue drowned their closest friends and saved a cargo of chairs"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Sellers are pressing a cheap new glue on every joiner and boat builder, and they have been told that it fails when damp."
        Driver = "because a warehouse of the stuff was bought with the savings of the whole street"
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = [] }
      { What =
          "All the salt in the region goes into one warehouse, and the fishing towns must beg for enough to keep their catch from rotting."
        Driver = "to make two quarrelling towns sit down at the same table for once"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What = "Somebody is buying up city streets and moving out the smiths, pie sellers, dogs and buskers."
        Driver = "to give somebody sick at home a quiet place to sleep"
        Settings = [ Setting.City ]
        Needs = [] }
      { What = "Condemned ships are patched, painted and sold as new to crews who do not know the marks of rot."
        Driver = "because the yard feeds sixty families and there is no sound timber left to buy"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What = "Godparents in every parish are being taken to court for the promises they made at christenings."
        Driver = "because their own godfather promised to raise them and sent a spoon"
        Settings = [ Setting.City; Setting.Coast; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Pilgrim hostels now take the boots of their guests at night, and give them back only for a week's work on a new road."
        Driver = "because an aunt died in a village that no cart could get to"
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { What = "New maps are given away in every market, and the same village is missing from all of them."
        Driver = "to keep the tax collectors away from the people who once took them in"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain; Setting.Under ]
        Needs = [] }
      { What = "Carters everywhere have taught their mules to walk with a limp, and nothing is getting delivered."
        Driver = "to win one day of rest a week for the people who drive them"
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { What =
          "Somebody has rented every bull, ram and boar for miles around, and now decides which farms may use them."
        Driver = "to make three rich neighbours come and ask for something, just once"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "Weavers are being paid to leave the same flaw in every roll of cloth, and buyers are turning away from whole villages."
        Driver = "to shame the cloth inspectors, who fail poor people's work and then sell it on as perfect"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Mill after mill has lost its grindstones, lifted out whole while the miller was away at a very good free dinner."
        Driver = "to build one mill that charges nothing, which every miller in the district voted against"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What =
          "Apprentices are walking out of workshops with their masters' patterns, and in the next town a bed and a bench are ready for them."
        Driver = "because seven years of apprenticeship taught nothing but sweeping"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Unknown candidates win every small office in the county, and all of them take instructions from the same letter writer."
        Driver = "because every letter they wrote about one dangerous road went unanswered"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "Statues of town founders are recarved overnight, and the new faces belong to local laundresses, porters and ditch diggers."
        Driver = "because the founders' names are on every wall and the builders' wages are still unpaid"
        Settings = [ Setting.City ]
        Needs = [] }
      { What =
          "A private company has bought the right to collect fines, the forbidden things grow with every market day, and the gaol is full."
        Driver = "because the old court sat twice a year and nobody was ever made to pay"
        Settings = [ Setting.City; Setting.Under ]
        Needs = [] }
      { What = "Hounds vanish from the hunting kennels and are found, well fed, in the homes of people who live alone."
        Driver = "because an old neighbour lay dead for a week before anybody knocked"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What = "Prisoners are bought out of gaols all over the province and marched in chains to one stretch of river."
        Driver = "to build the flood bank that their own village was refused"
        Settings = [ Setting.Water ]
        Needs = [ Need.Harsh ] }
      { What =
          "Letters all over the region arrive with the seal mended and the angry parts rewritten, and people make agreements on words nobody wrote."
        Driver = "because one spiteful letter split their family for good"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain; Setting.Under; Setting.Wild ]
        Needs = [] }
      { What =
          "Rainclouds are towed on ropes from the poor valleys, where the crops are dying, to the valleys that can pay."
        Driver = "to clear the debts of the valley where they were born"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [ Need.Magic ] }
      { What =
          "Rafts have been chained together across a river mouth, and the people who move onto them refuse to pay any tax."
        Driver = "because a land court took their house over a missing stamp"
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = [] }
      { What =
          "Whole streets are swearing an oath of mutual help, and those who have sworn no longer sell food to those who have not."
        Driver = "because the neighbours stood and watched when their shop burned"
        Settings = [ Setting.City; Setting.Under ]
        Needs = [] }
      { What =
          "The guides who lead people safely over the tidal sands are giving up the work, and each has a full purse to explain it."
        Driver = "to make the council build the causeway it has voted for four times"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Old horses sold for slaughter keep turning up under new names, and the army has paid for some of them three times."
        Driver = "to feed a field of worn out horses, the first of which carried them home from a war"
        Settings = [ Setting.Farm; Setting.Wild ]
        Needs = [] }
      { What = "Shrine after shrine lends out its holy bones for cleaning and gets back a careful copy."
        Driver = "to gather the real ones where poor people can visit without a month's walk"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain; Setting.Under; Setting.Wild ]
        Needs = [] }
      { What =
          "People are paid to swear false oaths at every shrine of the god of promises, until that god stops believing anybody."
        Driver = "to be let off a vow made at fifteen"
        Settings = []
        Needs = [ Need.Gods ] }
      { What =
          "Somebody buys up the debts of farmers' sons and daughters, and will forgive them only if the parents hand over the farm now."
        Driver = "because they were sixty before their father gave them the key to the barn"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "People who emigrated long ago are coming back to old houses they were promised, and other families live in those houses now."
        Driver = "because they gave their word on the quay to keep every house ready"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Dozens of people have each bought the badge of the only chimney inspector, and all of them are closing hearths and charging fees."
        Driver = "to buy back, in small sums, a street of houses lost to one chimney fire"
        Settings = [ Setting.City ]
        Needs = [] }
      { What =
          "Each village has had a letter saying that the next one poisoned its ducks, and armed men now stand between them at the market."
        Driver = "to save the family stall, which would go if the two markets became one"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What = "Somebody is turning the border river a spadeful at a time, and farms wake up in the wrong country."
        Driver = "because the border runs between their house and the family graves"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What =
          "Bells are disappearing from chapels and harbours along the coast, and fair payment is left in the empty towers."
        Driver = "to cast one bell loud enough to reach the sandbank where their crew was lost in fog"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Somebody gives good candles away in the poor streets, and keeps a list of the windows that stay lit all night."
        Driver = "to find the night workers that the big workshops swear they do not employ"
        Settings = [ Setting.City ]
        Needs = [] }
      { What =
          "The storm signals on the headlands go up on fine days, so the fishing fleet stays in harbour and earns nothing."
        Driver = "to let the fish come back, after every crew laughed at the idea of a closed season"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "The river runs a different colour every week, the fish are dying, and the villages downstream are sent free cloth to keep them quiet."
        Driver = "to get back a blue made once by accident, which fed the whole street for a year"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What = "Poles and old nets close off the best fishing grounds, and armed boats turn every crew back."
        Driver = "because every crew swore to rest the herring for a year and every crew cheated"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Forged love letters are marrying rival shops together, and each match leaves one place fewer to buy bread, rope or lamp oil."
        Driver = "because growing up between two shops at war made for a miserable childhood"
        Settings = [ Setting.City ]
        Needs = [] }
      { What = "Shepherds are being paid double for each lamb the wolves take, so long as they leave the wolves alone."
        Driver = "because deer have stripped the young trees from the slope that holds up their village"
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { What =
          "Wedding guests are getting bills for what they ate years ago, and bailiffs take the furniture of those who refuse to pay."
        Driver = "because the weddings of seven children ruined them, and the guests complained about the goose"
        Settings = [ Setting.City; Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Every digger, cart and spade in a flat county has been hired to build one hill, and the blocked drains are flooding the farms."
        Driver = "because they grew up in the mountains and married into the flat"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "Houses are being pulled down at night, with the families forced out first and their furniture stacked on the green."
        Driver = "because the walls were filled with sand to save money and the people inside will not believe it"
        Settings = [ Setting.Farm ]
        Needs = [ Need.Harsh ] }
      { What =
          "Somebody pays those who wash the dead to write down every mark on the bodies and to keep quiet about the list."
        Driver = "to prove which workshop is poisoning its people"
        Settings = [ Setting.City; Setting.Under ]
        Needs = [ Need.Harsh ] }
      { What =
          "Lock-keepers on every canal now ask passengers where they were born, and send the answers to one address for a small fee."
        Driver = "to find the sister who was given away to a passing barge family"
        Settings = [ Setting.Water ]
        Needs = [] }
      { What =
          "Workshops keep burning down while they stand empty, and each owner is then offered a lease in one new street."
        Driver = "to fill a street built on borrowed money, where not one shop would open"
        Settings = [ Setting.City ]
        Needs = [] }
      { What =
          "A court with no licence sits in barns, hears any case for nothing, and sends its own people to carry out the sentences."
        Driver = "because they could not afford the fee on the day their own house was signed away"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What =
          "Every witness in an old shipwreck case has been brought to one large house, where they are fed well and kept from going home."
        Driver = "to have the case heard again while somebody living can still swear that the rope was rotten"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Old soldiers from both sides of a finished war are getting letters that call them, with their weapons, to the same valley."
        Driver = "because neither side ever paid the pensions it promised"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Five villages have been talked into a holy fast with no last day, and carts take away the food they save."
        Driver = "to feed a town whose council will not admit that it is starving"
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "The hostages exchanged as babies to seal an old peace are grown now, and they are being taken from the families that raised them."
        Driver = "because they were such a hostage once and nobody ever sent for them"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain; Setting.Under; Setting.Wild ]
        Needs = [ Need.Harsh ] }
      { What =
          "Every weir on the river is kept shut by somebody who pays in advance, and the lower towns are going dry."
        Driver = "because a low river would show the drowned village and what was left behind in its houses"
        Settings = [ Setting.Water ]
        Needs = [] }
      { What =
          "Coffins of the unknown drowned have been dug up and left on the steps of the towns that would not bury them."
        Driver = "because one of those strangers was their uncle, and three towns argued over the cost"
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = [ Need.Harsh ] }
      { What =
          "Somebody smashes the water troughs on the drove road, and thirsty herds crowd into villages that cannot water them."
        Driver = "to turn the herds back to the old road and the town that lived on them"
        Settings = [ Setting.Farm; Setting.Wild ]
        Needs = [] }
      { What =
          "Stone leaves the town walls by the cartload, with proper receipts, and the gaps are hung with painted canvas."
        Driver = "to finish the hospital that the town began and then stopped paying for"
        Settings = [ Setting.City ]
        Needs = [] }
      { What =
          "Old weather diaries are being bought, borrowed and burned, while more settlers build houses on the low ground."
        Driver = "because the diaries show that the land they sold to those settlers floods"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What =
          "Ice is cut from the high glacier by the wagonload, and the summer streams that water the farms have halved."
        Driver = "to keep a fever hospital cool, which every doctor said could not be done"
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { What = "A weir grows higher, plank by plank, and the farms behind it are turning into a lake."
        Driver = "to put a battlefield under water, because people dig there for buttons and their brother is in it"
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { What =
          "New ditches are leading the streams away from the farms, and all of them run towards the same dry hollow."
        Driver = "to float the great ship that they spent half a lifetime building, nine miles from the sea"
        Settings = [ Setting.Farm ]
        Needs = [] }
      { What = "Avalanche fences are coming down, slope by slope, and the timber is stacked neatly beside the road."
        Driver = "because the fences turn the snow onto a hamlet that was never asked"
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { What = "A sea wall is losing its stones, and a second wall is rising around a poorer bay."
        Driver = "because the first wall saved the big houses and sent the water to the poor ones"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What =
          "Two sets of official weights are in use, and towns wake to find that theirs has been exchanged for the other."
        Driver = "to prove that nobody ever checks, since the guild dismissed the one person who did"
        Settings = [ Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { What =
          "Sea water has been poured into the wells of the rich quarter, and the wells of the next streets are turning salt too."
        Driver = "to make the council share the good spring that it fenced off for its gardens"
        Settings = [ Setting.Coast ]
        Needs = [] }
      { What = "The tide no longer goes out in one bay, and other harbours are offered the same for a fee."
        Driver = "because their father lives on an old boat there and is too frail to be moved"
        Settings = [ Setting.Coast ]
        Needs = [ Need.Magic ] }
      { What =
          "The props are being taken out of the old tunnels and given away as firewood, and the streets above them have begun to sink."
        Driver = "to keep one poor quarter warm, which no fuel seller will serve"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What = "Somebody is bricking up the air shafts one by one, and a whole level has had to be left empty."
        Driver = "because the foul air from those shafts killed every bee and fruit tree on the slope above"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What =
          "Diggers are cutting a tunnel under the town hall, the bank and the gaol, and nobody can find out who pays them."
        Driver = "to let people walk to work without paying at the town gate"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What =
          "The underground lake is let out a little each night, and the boats that carry everything between the caverns are running aground."
        Driver = "because a dry path would be free, and the boat owners charge the poor as much as the rich"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What =
          "Growers are given free sacks of a fine new mushroom to plant, and it crowds every other bed out of the cavern."
        Driver = "because they alone know how to cook it, and nobody has asked them for anything in years"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What =
          "The lamp lighters of the lower town have been hired away to sing in a choir, and the deepest streets have gone dark."
        Driver = "to win one singing match against the town above, which has laughed at them for thirty years"
        Settings = [ Setting.Under ]
        Needs = [] }
      { What =
          "The stones that mark the safe path across the wastes are being moved, a little each week, and caravans arrive at the wrong wells."
        Driver = "to prove that the stars are the only safe guide, which the young drivers laugh at"
        Settings = [ Setting.Wild ]
        Needs = [] }
      { What =
          "Every family in tents is offered a good house with a floor, and the tents are burned as soon as they accept."
        Driver = "because a whole winter camp once froze outside a town that would not open its gate"
        Settings = [ Setting.Wild ]
        Needs = [] }
      { What =
          "Somebody pays for every wild bird that is brought in alive, and the insects are eating the woods and the grass bare."
        Driver = "to let them go in one silent valley, where the lime works has closed at last"
        Settings = [ Setting.Wild ]
        Needs = [] }
      { What =
          "Fires are lit along the edge of the forest in every dry week, and the hunting camps have had to move again and again."
        Driver = "to make grazing for the herds that the lowland farmers have fenced out"
        Settings = [ Setting.Wild ]
        Needs = [] }
      { What =
          "The foresters' marks on the trees are being changed at night, and the crews have begun to fell the wrong half of the wood."
        Driver = "because three hundred people pick their winter food in the half that was to go"
        Settings = [ Setting.Wild ]
        Needs = [] }
      { What =
          "Herders are paid to drive their animals up and down the only track between two markets, until no cart can use it."
        Driver = "to keep travellers out, since the last good road brought a fever that emptied half their village"
        Settings = [ Setting.Wild ]
        Needs = [] } ]
