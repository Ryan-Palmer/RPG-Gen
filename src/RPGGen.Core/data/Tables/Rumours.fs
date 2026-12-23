/// What people say, and what is so (#364).
module RPGGen.Core.Tables.Rumours

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let rumours: Rumour list =
    [ { Truth = Truth.Half
        Text =
          "They are auctioning the old man's bed with the old man still in it. His own children, would you believe."
        Really =
          "The bed is for sale and he is in it, but he called the auction himself, to see which of his children would bid."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text = "At the cattle blessing the priest blessed every cow in the row but my sister's. Walked right round it."
        Really =
          "He knew the cow as one missing from his brother's herd, but the sister had bought it honestly from a drover."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "The lighthouse keeper is signalling to pirates. You watch, three flashes, then somebody out there answers."
        Really =
          "The answer comes from his sister's window across the bay, and the two of them are playing a board game."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "Two locksmiths, one street, and either of them can open anything the other one makes. Why do we bother with locks?"
        Really =
          "Only one of them can, and the other has a chest at home, made by the rival, that has stayed shut for six years."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Don't touch the plums from the top orchard. There's something poisonous in the ground up there."
        Really =
          "The plums are good, but the grower sleeps up there to get away from his brothers, and he started the story to be left in peace."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "At {place} they catch the rain in a bowl, measure it with a stick and write it in a book, like it was money."
        Really = "Two villages are in court over a dam, and that book would show which of them is lying."
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Water ]
        Needs = [] }
      { Truth = Truth.False
        Text = "The glover threw his only son out for marrying a tanner's girl."
        Really =
          "The glover adores her, and the son started the story because he dare not say that he cannot stand making gloves."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "It's the dyke warden who lets the river in on our fields. My sister has seen the sluice gate standing open."
        Really = "The gate is opened on purpose, but by a farmer downstream who wants the good mud on his own fields."
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { Truth = Truth.True
        Text = "The coppersmith is going round buying back her own pans. Good ones, too. She gave my cousin double."
        Really =
          "One pan was lined with bad metal and could make a family ill, and she will not admit that she has forgotten which."
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "The surveyor took the new road round the far side of the hill out of spite. Somebody must have given him a bad dinner."
        Really =
          "The villagers took him for a tax man, hid the signpost and said these were all barns, and nobody dares write to him."
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Coast; Setting.Wild ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "If you owe that stone carver money, your face goes on a gutter spout at {place}. I'm the third from the left."
        Really = "The faces are all debtors, but several now pay late on purpose because they like the likeness."
        Settings = [ Setting.City; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "We've got two harbour masters now. One has the hat and the other has the keys."
        Really = "Half of the council appointed one and half the other, and the wages still go to the man who retired."
        Settings = [ Setting.Coast; Setting.City ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "The miller has a lodger he won't own up to. I've stood under that window and heard the two of them at it, hammer and tongs."
        Really =
          "He lives alone and reads plays aloud in all the voices, and he would dearly like somebody to take the other part."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Take a goose to the toll gate and they let you through free. Go and look, half the queue has a goose."
        Really = "Geese are on the free list by a copying mistake, and the clerk who could correct it rents out geese."
        Settings = [ Setting.City; Setting.Farm; Setting.Water ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "You can walk out to the salt maker's island at low water. Just follow the marker posts."
        Really =
          "There is a firm path, but he has moved the posts away from it because visitors kept walking through his salt pans."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text = "They bury a miner in his socks here. Somebody else gets the boots."
        Really = "The boots go to the next new miner, and one widow is trying to find out who is wearing her husband's."
        Settings = [ Setting.Mountain; Setting.Under ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "Every evening the shepherd on the high pasture shouts to his dead wife. You can hear him across the valley."
        Really =
          "He is shouting riddles to the shepherd on the other side, who gets the answers from the village and claims them as his own."
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "She lives out in the reeds by herself because she killed her husband with an oar."
        Really =
          "She did hit him with an oar, but he moved across the channel, where he makes cheese and sends her one every month."
        Settings = [ Setting.Water ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "There are thirty left shoes on a shelf at {place}, and thirty people round here have got the right ones."
        Really =
          "A shoemaker keeps one shoe back until the bill is paid, and has not noticed that eleven of the debtors have died."
        Settings = []
        Needs = [] }
      { Truth = Truth.False
        Text = "There's soldiers camped up on the heath. I saw twenty smokes with my own eyes, all in rows."
        Really =
          "They are dyers boiling heather, in twenty pots because no two of them will share a recipe, and they wonder why nobody comes up to buy."
        Settings = [ Setting.Wild; Setting.Mountain; Setting.Farm ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "That wolf has had fifty sheep, and the parish paid for every one of them."
        Really = "The wolf took three, and a sickness took the others, but the parish pays nothing for sickness."
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "There's an escaped prisoner at {place}, and the gaoler's own wife takes him his dinner."
        Really =
          "He was let out lawfully, but his release paper has another man's name on it, and he is afraid to show it."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "One woman has bought that whole wreck, mud and all, and she can't even swim."
        Really =
          "She was the ship's cook, and she will give the timber to anybody who helps her get the galley stove out."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.False
        Text = "They're paying for stones down in the valley. Any stones. I've sent my lad with a cartful."
        Really =
          "The farmers asked for bones, to grind for their fields, and one of them now has six loads of rock at his gate."
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The customs officers took {thing} from a pedlar, and now they're fighting over who keeps it."
        Really =
          "They are only arguing about which tax to charge on it, and the pedlar is living in their porch until they agree."
        Settings = [ Setting.City; Setting.Coast; Setting.Water ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Down the pit they pay by the basket, same as ever. It's the baskets that have grown."
        Really =
          "The baskets do grow every year, and the basket maker has kept each order with the new size written on it."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text = "The tailor's girl is being married off to some man from {place} that she has never set eyes on."
        Really = "They have met every market day for four years, and it is her parents who have never set eyes on him."
        Settings = [ Setting.City; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "By law nobody here can refuse a traveller a bed. Any house. Knock where you like."
        Really =
          "The law covers one cottage and only salt carriers, and the old couple there have kept the bed ready for thirty years without a guest."
        Settings = [ Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "The mason who built our town gate never got paid for it, so she's kept the key. We hold it shut with a cart."
        Really = "She would hand the key over for an apology, which the council has never thought to offer."
        Settings = [ Setting.City; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "The court clerk came down to the washing place and wrote out our songs. They're going to fine us for the words."
        Really =
          "The clerk heard a verse that his late mother used to sing, and was too shy to ask the women for the rest."
        Settings = [ Setting.City; Setting.Water ]
        Needs = [] }
      { Truth = Truth.True
        Text = "The flood left {thing} in the top of an oak, and two families both say it's theirs."
        Really = "It belongs to neither, and the real owner has asked at every farm except those two."
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The foreman put his own son-in-law on the wettest seam in the mine, out of pure spite."
        Really =
          "He is on the wet seam, but he asked for it because it pays more, and he is hiding a debt from his wife."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text = "It was the oysters at {place} that made the whole choir ill. My aunt was three days in bed."
        Really = "It was the vinegar, and the grocer who sold it was the first to blame the oysters."
        Settings = [ Setting.City; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Live carp are coming up through the drains because the river's gone bad, and we'll all be ill."
        Really =
          "A fishmonger's tank has cracked into the drain, and he would rather lose his fish than pay for the damage."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "Never mention soup at {place}. The whole family split over the grandmother's soup pot, and half of them moved out."
        Really = "The pot is at a tinker's, mended and paid for, because each half believes that the other half has it."
        Settings = []
        Needs = [] }
      { Truth = Truth.Half
        Text = "That eel catcher owns the whole creek. He's got a paper from the old king to prove it."
        Really = "The paper does come from the old king's house, but it is a bill for eels that the kitchen never paid."
        Settings = [ Setting.Water ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "Somebody has moved the flood mark on the mill wall. My father scratched it level with his chin, and now it's level with my knee."
        Really =
          "The miller cut a lower mark to please a buyer, and the buyer has already found the old one under the whitewash."
        Settings = [ Setting.Water ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Not one barrel leaves that brewery by the gate. They've a tunnel, they must have."
        Really =
          "The barrels leave by the gate under a load of washing, because the laundry's customers would rather not be seen buying beer."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "{other} was left {thing} on condition of singing at the grave every feast day, and pays a boy to do it. Shameful."
        Really = "The boy does sing there, but the rest of the family pay him, because they have heard the heir sing."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "That ferry dog is friendly with everybody, but there's one family it won't let aboard."
        Really = "The dog was theirs as a pup, and they left it tied to the landing post when they moved house."
        Settings = [ Setting.Water; Setting.Coast; Setting.City ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The knife grinder at {place} will sharpen your blades for nothing. Just say {other} sent you."
        Really = "The grinder asks you for no money, but adds every blade to the bill of the person you name."
        Settings = []
        Needs = [] }
      { Truth = Truth.False
        Text =
          "A pilgrim died in the guest house and they're keeping it quiet. I saw the undertaker go in with his tape."
        Really =
          "The pilgrim was asleep after four days of walking, woke up while being measured, and is still waiting for an apology."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The harbour pilots have doubled their price, and you can't blame them. The sandbank has moved."
        Really =
          "It has moved right out of the way, but only the pilots have been out to look, and they are not saying."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Our baker won't sell you a funeral loaf till she's asked who it's for, and twice now she's said no."
        Really = "She refuses families who never visited their dead, because she was the one feeding those old people."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Nothing will grow in that east field. Ten years, and not a blade."
        Really =
          "Plenty comes up, and the tenant pulls it out by lantern light, because the rent is lower on waste ground."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Two families put flowers on the same grave, and last feast day they fought each other with the vases."
        Really = "Two men of one name were buried that week, and the mason cut only one stone."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "Two bailiffs went into {place} to take the furniture. That was a week ago, and they've not carried out so much as a stool."
        Really =
          "They are still there, but only because the old man's roof leaked, his dumplings are good, and they are mending it for him."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "If you've got one hand on the courthouse door they can't arrest you. It's an old right. A lad here did it."
        Really =
          "The constable slipped on the steps and the lad got away, and now two debtors who believed him sleep against that door."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.True
        Text = "The saltworks shuts one day a year for a man who drowned there, and the new owner means to stop it."
        Really = "No worker has dared to tell the owner that it was her own father who sent the man in."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.False
        Text = "{other} goes to {place} every week in a wedding coat. Left at the altar, I say, and still hoping."
        Really =
          "It is the only coat with pockets deep enough for two dozen eggs, which go to an old godparent too proud to ask for food."
        Settings = []
        Needs = [] }
      { Truth = Truth.Half
        Text = "Same coffin, two funerals. I know that scratch on the lid. The undertaker is selling it twice."
        Really =
          "It is the same coffin, but the undertaker lends it free to families who cannot pay and are ashamed to say so."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "The tax collector can't get a bed anywhere. Every inn is full when he knocks, if you follow me."
        Really =
          "He has come to give money back, because the district was charged too much, and nobody opens the door to hear it."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "A cart went into that duck pond, horse and everything, and not a bubble came up. There's no bottom to it."
        Really =
          "The carter had sold the horse and cart to pay a card debt, and wet his boots in the pond before he went home."
        Settings = [ Setting.Farm; Setting.Water ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "Look in the guild's book and you'll find a hole where my aunt's name was. Best plasterer they had, and they scratched her out."
        Really =
          "The name was scratched out, but the aunt did it herself, so that she could work on the days the guild forbids."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The surveyor's chain is two links short. He's cheated every one of us out of land."
        Really =
          "The chain is short, but nobody lost any land, and everybody has been paying tax on ground that does not exist."
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { Truth = Truth.False
        Text = "{other} sold the wind to a miller. Signed for it and everything."
        Really =
          "The paper is a promise to plant no tall trees beside the windmill, and somebody has just planted a row of poplars there."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "There's a will at {place} that can't be read till the whole family is in one room. Eight years it's sat there."
        Really =
          "The cousin who never comes was a witness to the will, and knows that it leaves everything to the cook."
        Settings = []
        Needs = [] }
      { Truth = Truth.True
        Text =
          "My neighbour got a day's pay for being a witness, so now he's witnessed everything. Fires, fights, a wedding he wasn't at."
        Really = "He truly did see one thing, a clerk swapping two deeds, and nobody listens to him now."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "See that falcon? You could buy {place} for what that bird is worth, and have money left for curtains."
        Really =
          "It was worth that before it hurt a wing, and its owner carries it everywhere so that the moneylender stays calm."
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "They're going to drain the marsh. There are men out there now with poles and string, so I'd sell your geese."
        Really =
          "The men are two cousins measuring whose reeds are whose, and the only person buying geese is the one who says this."
        Settings = [ Setting.Water; Setting.Farm ]
        Needs = [] }
      { Truth = Truth.Half
        Text =
          "Horse dealers have a whistle that will stop any horse in the world, and they'd cut your ear off before they'd teach you."
        Really =
          "It stops only horses from one stable, where a groom whistles it at feeding time, and he sold the tune to a dealer."
        Settings = [ Setting.Farm; Setting.City ]
        Needs = [] }
      { Truth = Truth.False
        Text = "The harbour office will give you a copper for every rat tail. There's a notice up."
        Really =
          "The notice asks for rope tails, the short ends of old rope, and a woman with a full sack of rats is arguing with the clerk."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "Bees have got into the roof of the tax office, and there's not a penny collected till somebody moves them."
        Really = "The beekeeper could move them in an afternoon, but she owes two years of tax."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "Whoever rents the eel weir at {place} has never sold an eel, not one, and always pays the rent on the day."
        Really =
          "The tenant lets every eel through, because her father fishes upstream and had caught nothing since the weir was built."
        Settings = [ Setting.Water ]
        Needs = [] }
      { Truth = Truth.False
        Text = "We had an earthquake in our street. The plates came off my dresser."
        Really =
          "The man next door is digging himself a cellar without permission, and has gone a long way past his own wall."
        Settings = [ Setting.City ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "There's coal under the widow's cabbages, and she chased the collier off with a hoe for asking."
        Really = "The coal is there and so was the hoe, but the collier had come to ask her to marry him."
        Settings = [ Setting.Farm; Setting.City ]
        Needs = [] }
      { Truth = Truth.False
        Text = "You can hear the sea at the bottom of that mine. Put your ear to the end wall."
        Really =
          "The sea is sixty miles away, and the sound is the bellows of the next mine, which has dug well past its boundary."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Every quarter day {other} goes in and pays a dead man's fine. I have stood in that line and seen it."
        Really = "The dead man took the blame for a fire he did not start, and the one who pays was there when it did."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "The rope makers sold rotten rope to the whole fleet, and they knew it when they sold it."
        Really =
          "They did know, but they had warned the harbour office, which bought the rope because it was cheap and hid the letter."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.False
        Text = "That family buries its dead standing up. Always has. They think it's quicker for getting out again."
        Really =
          "They are buried lying down, but in a very tight row, because a neighbour built a wall over half of the plot."
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "Our new magistrate can't read. The clerk reads every paper out to her, and she just nods."
        Really =
          "She has read more law than anybody in the district, but she is losing her sight, and only the clerk has been told."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text = "If you have a grudge and no courage, {other} will go round and have the quarrel for you, for a penny."
        Really = "Most times there is only a pot of tea and a chat, and a fierce quarrel is reported afterwards."
        Settings = []
        Needs = [] }
      { Truth = Truth.Half
        Text = "The old beekeeper left everything to her bees, and her two sons didn't get a spoon."
        Really =
          "She left the orchard to whichever son would look after the hives, and neither will admit that he is frightened of bees."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "The mule train went over the pass with twelve animals and came down with thirteen, and the driver swears he never noticed."
        Really =
          "The extra mule belongs to the post, and its rider has gone to work for some shepherds and left the letters in the saddlebags."
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.False
        Text = "There's a man on a horse at the bottom of the lake. You can see him when the water is clear."
        Really =
          "It is the painted sign of the Horseman inn, which the landlord's wife threw in, and the landlord is still asking who took it."
        Settings = [ Setting.Water ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Ask {other} where the money for the new bell went. We gave and gave, and there's no bell."
        Really =
          "The biggest giver took the money back after a quarrel over whose name went on the bell, and wants that kept quiet."
        Settings = [ Setting.City; Setting.Farm; Setting.Coast; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text = "{other} buys hailstones. You get a penny for any that's bigger than an egg."
        Really =
          "The buyer makes plaster copies of them, to prove to a landlord that hail flattened the barley and the rent should be forgiven."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "It went to court, and {other} won the orchard fairly. The other side got nothing."
        Really =
          "The court gave one side the trees and the other side the ground, so neither can pick an apple without trespassing."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "Don't you buy that bottom field. Three brothers own it and all three have sold it."
        Really =
          "One sold the field, one sold the hay and one sold the right to walk across it, and the three buyers have not met."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Truth = Truth.False
        Text = "Why else would they dig up the old graves and move them? There's silver under there."
        Really =
          "A drain is leaking into the graveyard, and the sexton let the silver story spread sooner than tell the families."
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.True
        Text =
          "There's a wall going up on the moor that keeps nothing in and nothing out. Half a mile so far, and lovely work."
        Really = "The waller is paid by the yard, by a landowner who has never asked where it goes."
        Settings = [ Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { Truth = Truth.False
        Text =
          "Those twins on the toll gates are robbing us. You pay one, turn the corner, and there's the same face with a hand out."
        Really = "The twins work for two parishes that each claim the corner, and each parish has a map to prove it."
        Settings = [ Setting.City; Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { Truth = Truth.Half
        Text = "If you drown in this harbour they bury you for nothing. It's the law."
        Really = "Only strangers are buried free, and one family has sworn that they never saw their own uncle before."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Truth = Truth.True
        Text = "Twice now I have gone in to a sick horse and found it already dosed and the stable swept."
        Really =
          "The old horse doctor still does her rounds at night, though the court took away her licence after a magistrate's mare died."
        Settings = [ Setting.Farm; Setting.City ]
        Needs = [] } ]
