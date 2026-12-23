/// Small things with a past (#364).
module RPGGen.Core.Tables.Things

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let things: Thing list =
    [ { Kind = ThingKind.Treasure
        Nature = "a gold coin on which the king has two noses"
        Past =
          "An apprentice at the mint jogged the die and was sent home for it, and her grandchildren think that she made the story up."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a court hourglass with some of the sand missing"
        Past =
          "The usher tipped it out so that the afternoons would be shorter, and a man whose witness was cut off wants a new hearing."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gold mourning ring with the wrong initials inside"
        Past = "Two funerals on one day confused a jeweller, and a widow across town is wearing the other ring."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a roof slate with a sum scratched on it"
        Past =
          "A slater worked out his wages on it, got the sum right and was paid less, and his daughter has taken up the matter."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a painted board that says NO SINGING AFTER SUPPER"
        Past =
          "An innkeeper put it up against one guest, who later married her, and now that she is gone he wants it back over the bar."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "an enamel box painted with the view from one window"
        Past =
          "A painter made it for his wife when they had to sell their house, and their daughter is knocking on doors to find the window."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gold tooth folded in an undertaker's bill"
        Past =
          "The dead man had asked for it to pay for his burial, and the undertaker cannot find a way to mention it to the widow."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "leather-armor"
        Nature = "a leather armour coat, half brown and half black"
        Past =
          "Two tanners on one street made a half each for a bet, and both still want to know which side is wearing better."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a brick with a dog's paw print baked into it"
        Past =
          "The brickmaker sold it with a thousand others before he saw it, and since the dog died he looks at every wall in town."
        Settings = [ Setting.City ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a prison blanket embroidered with garden birds"
        Past =
          "A woman sewed it during two winters in a debtors' cell, and the gaoler who bought her the thread still asks travellers about her."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gold earring in a gravel panner's tin"
        Past = "The panner washed it out of a stream, and has noticed that the ferryman higher up wears only one."
        Settings = [ Setting.Water; Setting.Mountain ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a mason's chisel wrapped in two lines of verse"
        Past =
          "The mason was paid to cut four lines on a headstone and stopped at two, and the poet has complained to him ever since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a bag of coat buttons, each tied to a name"
        Past =
          "A tailor snipped one from every coat that was not paid for, and most of the people named still do their coats up with string."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "chain-shirt"
        Nature = "a chain shirt with one ring left open"
        Past =
          "The mail maker would close it only when the last payment came, and the buyer's son has the money and no idea where to take it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver scale pan without its partner"
        Past =
          "A customs weigher walked out with it so that a crooked scale could not be used, and lost a pension that the traders want restored."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a clock key filed to fit two clocks"
        Past =
          "It belongs to the man who winds the clocks of two rival inns, and each innkeeper thinks he works for that house alone."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a garnet brooch in the shape of a leech"
        Past =
          "A marsh doctor's grateful patients had it made for her, and she has been hoping for years that somebody would steal it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a baker's shovel with initials burnt round the edge"
        Past =
          "Each apprentice at one bakery burnt their letters in on leaving, and the one who was dismissed has asked twice to add his."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a barrel bung stamped with two brewers' marks"
        Past =
          "One brewery was quietly buying its beer from the other, and both families still boast that theirs is the better recipe."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver inkwell with one corner flattened"
        Past =
          "An advocate threw it at a witness, who kept it in place of an apology and would still rather have the apology."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "dagger"
        Nature = "a dagger stamped twice by the tax office"
        Past =
          "A cutler was made to pay the same tax twice, and it is the only proof in a case that she has no intention of dropping."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a book of pigs' ear marks with two pages glued"
        Past =
          "Every pig in the parish is known by the notches in this book, and a smallholder is sure that his mark is under the glue."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a sawn-off shop sign that says only AND DAUGHTER"
        Past =
          "When his daughter opened her own shop across the road, a locksmith cut it down, and she has no idea that he kept it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a field map with one hedge inked in red"
        Past =
          "A hedger marked where the partridges nest, so that the mowers would leave them be, and one mower sold a copy to a poulterer."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gold ring sawn through at the back"
        Past =
          "A bailiff cut it from a washerwoman's swollen finger for a bill that she had already paid, and has been looking for her since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a list of funeral guests with four names crossed out"
        Past = "A dying saddler struck them off himself, and one of the four keeps asking the family what he did."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a black voting ball with a toothmark in it"
        Past =
          "A glover bit it before voting to keep his best friend out of the guild, and the friend still asks him who did it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver bell clapper wrapped in a mourning scarf"
        Past =
          "Ringers took it out when a fishing crew drowned, and the crew's mothers do not want the bell to sound again."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a mason's mallet worn hollow by a left hand"
        Past =
          "Its owner cut half the stone in a tower that names only the right-handed foreman, and a niece wants the second name carved."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a bean packet with LIES written across it"
        Past =
          "A gardener wrote it after a wet summer, and the seedsman has pinned up eleven more like it and would like to meet him."
        Settings = [ Setting.Farm; Setting.City ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a ship's log that records only the meals"
        Past =
          "The cook wrote it while the officers were not speaking, and two owners now need it to prove how long the voyage lasted."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "light-hammer"
        Nature = "a light hammer with its head wrapped in organ leather"
        Past =
          "The organ builder hides in the loft and frees stuck pipes with it, and the priest has paid her three times to drive out woodworm."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a hollow wooden fish with a hinge in its belly"
        Past =
          "A fishmonger kept a list of who owed him inside it, and the cousin who took on the stall cannot think where the list went."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a marriage contract with a clause about the stove"
        Past =
          "It says that the bride shall never have to light it, and after thirty years her husband has asked to see the exact words."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gilt weathercock no bigger than a thumb"
        Past =
          "It came off the model ship in a chandler's window, and he has been turning away buyers for the ship until he can find it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gold pin in the shape of a weaver's shuttle"
        Past =
          "The weavers' guild gave it to a woman it had refused twice, and she has handed it back at every meeting since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "padded-armor"
        Nature = "a padded jacket quilted from red theatre curtain"
        Past =
          "When her sister joined the watch, the wardrobe keeper made it for her, and the manager cannot think why the curtain no longer meets."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a coil of gold braid cut from an officer's sleeve"
        Past =
          "A border captain lost his rank for letting a hungry crowd across, and one of them, now a tailor, wants to sew it back on."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a letter folded round a crust of dark bread"
        Past =
          "A young baker posted it home to ask what the loaf was missing, and her old master has written four answers and sent none."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a cork net float carved as a scowling bald man"
        Past =
          "A crew carved it to tease their skipper, who has asked for it at every stall on the coast so that he can burn it."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a jar of horse liniment with a very long label"
        Past =
          "The horse doctor wrote a proposal of marriage on it for a carter who cannot read, and she is still waiting for his answer."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "whip"
        Nature = "a whip whose lash is plaited from hair ribbon"
        Past =
          "A carter made it so that her mules would hear it and feel nothing, and a rival still tells her customers that she beats them."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a will written on the back of a seed list"
        Past = "A market gardener left her plot to her lodger on it, and her son says that a seed list is not a will."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "war-pick"
        Nature = "a war pick worn blunt on limestone"
        Past =
          "A soldier left it with a quarryman as payment for a bed, and has written to ask for it back, not knowing that it built the man's porch."
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a gilder's book with five sheets of gold left"
        Past =
          "The gilder saved them by doing only the front of a weathercock, and the woman who lives behind it has noticed."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a letter of reference that praises only the handwriting"
        Past =
          "A clerk handed it in at eleven shops before reading it, and would like a word with the old master who wrote it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "sickle"
        Nature = "a sickle notched eight times on the handle"
        Past =
          "A reaper filed one for each harvest a farmer did not pay for, and the farmer's son has started asking what they mean."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "shield"
        Nature = "a shield with its painted crest scratched by hens"
        Past =
          "A retired soldier used it as the door of her hen house, and her old company has written to ask for it to hang in their hall."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver medal for the safest mine"
        Past =
          "The owner won it for a year in which two deaths were written down as holidays, and one of the widows wants it taken back."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a pair of garnets that were a stuffed pike's eyes"
        Past =
          "An angler set them in a pike he swore he had landed himself, and the friend who did land it has the blind head at home."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a house receipt that smells of cheese"
        Past =
          "A widower paid for his house in full and wrapped his lunch in the proof, and now the seller's children want paying again."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a grocer's slate with one debt scratched in by nail"
        Past =
          "The family it names paid the debt off years ago and still gets looks, because the grocer wanted it never wiped away."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a chipped topaz wrapped in an apprentice's apology"
        Past =
          "The apprentice hid the stone and the note on the first day of work, and the jeweller has blamed an honest customer ever since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a painter's shell of costly blue, hardly touched"
        Past =
          "A magistrate paid for that blue to go on her own portrait, and the painter, who used a cheaper one, sees it fading at every visit."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a snapped ladder rung with a date cut in it"
        Past =
          "A thatcher kept it after it broke under a workmate, who limps now and has never asked whose turn it was to check the ladder."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a dog collar that was let out seven times"
        Past =
          "The boy who cut a new hole each time the pup grew is a soldier now, and writes home about a dog his mother has sold."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a house key on a carved wooden duck"
        Past =
          "A mother gave one to each child who left home, and the son who owned this one does not know that she has changed the lock."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "trident"
        Nature = "a bent trident marked by green boat paint"
        Past =
          "An eel catcher struck a sunken boat with it, and has not told the owner, who believes that his brother sold the boat."
        Settings = [ Setting.Water; Setting.Coast ]
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a red coral comb mended with copper wire"
        Past =
          "A diver sold it to buy her brother's boat, and since he learned where the money came from he has asked every pedlar about combs."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "an apprentice's contract with the age altered twice"
        Past =
          "A master rope maker kept making the boy younger to hold on to him, and the boy, now grey, would like to know how old he is."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a playbill with a paper strip pasted over one name"
        Past =
          "The strip names the understudy, who has never learnt that the actress underneath was perfectly well and wanted her to have the night."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a tin toll box with two different keyholes"
        Past =
          "Two sisters who ran a toll gate held one key each, and they stopped speaking while the box was still locked."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver baby cup engraved with a clerk's surname"
        Past =
          "The clerk gave a foundling his own name because the form could not be left blank, and she has always wondered who he was."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "an amber bead with a bee inside it"
        Past =
          "The old beekeeper asked to be buried with it, and the neighbour who laid her out has kept it and cannot look her family in the face."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a string of pearls with one made of dough"
        Past =
          "A pawnbroker's clerk sold the real one to pay a doctor, and suffers whenever the owner wears the string in the rain."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a travel pass for a goat, stamped at five borders"
        Past =
          "A cheesemaker walked the goat to summer grass for years, and a border clerk who saved her a biscuit wonders why they stopped coming."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver soup spoon bent nearly double"
        Past =
          "A kitchen maid dug through a snowdrift with it to fetch the doctor, and the master she saved has docked her wages for the spoon."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver snuffbox engraved with thanks for saying nothing"
        Past =
          "It came to a court usher when he retired, and his daughter would dearly like to know who was thanking him, and for what."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "sling"
        Nature = "a sling plaited from the end of a bell rope"
        Past =
          "A goatherd made it from the rope her father rang for forty years, and the new ringer cannot reach what is left."
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Needs = [] }
      { Kind = ThingKind.Gear "padded-armor"
        Nature = "a padded coat stuffed with unsold ballads"
        Past =
          "A printer's widow made it for her son when he joined the watch, and the poet has been told that every copy was sold."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver ladle engraved with the wrong town's name"
        Past =
          "The engraver paid for the mistake out of a year's wages, and now the town that was named by accident says the ladle is theirs."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver buckle scored across by a plough"
        Past =
          "A ploughman handed it in to his landlord like an honest man, and has since heard the landlord's wife call it her grandmother's."
        Settings = [ Setting.Farm ]
        Needs = [] }
      { Kind = ThingKind.Gear "dagger"
        Nature = "a dagger with a handle chewed by a dog"
        Past =
          "A guard's own spaniel did it, but he told his captain that it happened in a fight, and the captain now tells the story to recruits."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a letter of apology addressed to a grave"
        Past =
          "A quarryman left it under a stone for his old partner, whose son has read it and does not know how to tell him."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a tide table with one day inked out"
        Past =
          "A harbour clerk blotted out the day the pilot boat went aground, and the pilot's son means to read that line."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a foreman's whistle made from a clay pipe"
        Past =
          "The foreman blew it to end the shift early whenever the owner was away, and the old gang would like to give it back to him."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "sickle"
        Nature = "a sickle branded as the property of a prison farm"
        Past =
          "To give a freed man a start, a gaoler let him take it home, and has been explaining the missing sickle to inspectors ever since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a jury list with one name in two different hands"
        Past =
          "When his brother fell ill, a man sat on the jury in his place, and the woman they let go has been thanking the wrong brother."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "light-hammer"
        Nature = "a light hammer caked in old ship's tar"
        Past =
          "It was sealed inside a ferry's hull by mistake, and the young caulker who was dismissed for stealing it now sells pies on the same quay."
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver cup engraved for second place"
        Past =
          "A bargeman threw it in the river after a swimming race, and the man who beat him fished it out and has tried twice to return it."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a pearl button sewn to a scrap of sailcloth"
        Past =
          "It is the sixth button of a sailmaker's wedding dress, and her granddaughter means to be married in that dress."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a red oar painted blue on one side"
        Past =
          "Two brothers could not agree on a colour for their father's boat, and now that it is sold neither will throw the oar away."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "a silver button from a burial coat"
        Past =
          "The tailor kept it back because the family had not paid, and only he knows that the dead man was buttoned up with a bean."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "shield"
        Nature = "a shield marked by rings from hot cups"
        Past =
          "A guard carried it as a young man and his wife has served tea on it ever since he retired, and she wants her tray back."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "light-hammer"
        Nature = "a hammer with an auction ticket tied to it"
        Past =
          "An auctioneer sold his own hammer by mistake with a dead man's tools, and has been closing sales with a shoe."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "club"
        Nature = "a fish club notched for every big salmon"
        Past =
          "An innkeeper's father cut the notches, and the innkeeper was there and knows that five of them are lies."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Gear "quarterstaff"
        Nature = "a quarterstaff marked off in feet and inches"
        Past =
          "Two neighbours measured their boundary with it, and one of them swears that the other had sawn a piece off the end."
        Settings = [ Setting.Farm; Setting.Wild; Setting.Mountain ]
        Needs = [] }
      { Kind = ThingKind.Gear "quarterstaff"
        Nature = "a quarterstaff cut from a bedpost"
        Past =
          "A father cut it for his son to go travelling with, and has slept with a stack of bricks under one corner ever since."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a recipe for mourning cake that stops at the eggs"
        Past =
          "An aunt dictated it in her last week and fell asleep there, and her three nieces each swear to a different ending."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a bundle of pilgrim badges tied in order of towns"
        Past =
          "A porter walked the route for people too ill to go, and a bedridden glover who paid for the journey is still waiting for them."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a hoof pick worn as thin as a nail"
        Past =
          "The groom who wore it down was dismissed for being slow, and three lame horses later the stable master is working out how to ask her back."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a court summons folded into a toy boat"
        Past =
          "A roofer's small daughter folded it before he had read it, and the court still has him down as a man who refused to come."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a land deed sealed with a bare thumbprint"
        Past =
          "The clerk could not find the seal that day, and his thumb is now the only proof of which brother owns the meadow."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Treasure
        Nature = "an ivory fan painted with a busy foreign quay"
        Past =
          "A captain brought it home to his wife with himself painted on the quay, and she would like to know who is holding his arm."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "a pair of spectacles with one lens of window glass"
        Past =
          "A notary misread a lease through them, and the tenant has lived rent free for years and dreads the day somebody reads it again."
        Settings = []
        Needs = [] }
      { Kind = ThingKind.Plain
        Nature = "an eel trap woven by a left-handed person"
        Past =
          "The river warden pulled it out of forbidden water, and he plays cards every week with the only left-handed weaver he knows."
        Settings = [ Setting.Water; Setting.Coast ]
        Needs = [] } ]
