/// What lies behind the places' `Ask`, one row a place (#272, docs/design/jobs-place.md section 3; the brief is
/// spikes/side-quests-272/troubles-brief.md).
module RPGGen.Core.Tables.Troubles

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let troubles: Trouble list =
    [ { Place = "wall of letters"
        Title = "Letters to a Living Man"
        Asker =
          { Look = "a saddler in good health"
            Pronouns = Pronouns.He }
        Why =
          "Somebody leaves letters for {asker} at the wall where people write to their dead. Word has gone round, and now no tanner will sell leather on credit to a man who may be dead."
        Goal = "Go to {place}, collect every letter with {asker}'s name on it, and put them in his hands."
        End = TroubleEnd.Thing
        Thing = Some("a bundle of letters in his name", ThingAt.Place)
        First =
          { Who =
              { Look = "the wall sweeper, who owns a good chair"
                Pronouns = Pronouns.He }
            Wants = "To have every letter for {asker} taken away unread. He is losing." }
        Second =
          { Who =
              { Look = "a candle seller with a stall by the wall"
                Pronouns = Pronouns.She }
            Wants = "To have no letter moved until she has had her answer. She is winning." }
        Really =
          "{first} and {second} swore before witnesses never to speak or write to one another again. So they play chess through a dead man, and they took a name for him from a saddle. The game is in its third year."
        Shown = "On a sill at each end of the wall stands a chessboard, with the same game on both."
        Pay = Small }
      { Place = "cliff edge row"
        Title = "The Couple Who Won't Move"
        Asker =
          { Look = "a young bricklayer with a baby on her arm"
            Pronouns = Pronouns.She }
        Why =
          "The houses at {place} are shared out by lot, and nobody moves in until everybody has moved out. {asker} has drawn one at last. One old couple will not leave the end house, so she and the baby live over a stable."
        Goal =
          "Go to {place} and get {first} and {second} to carry their bed out of the end house, so that everybody else can move in."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "an old net mender in the end house"
                Pronouns = Pronouns.He }
            Wants = "To stay in the end house, be thought stubborn, and say no more about it." }
        Second =
          { Who =
              { Look = "his wife, with brick dust in her hair"
                Pronouns = Pronouns.She }
            Wants = "To tell the neighbours everything, move to a house with a stove, and sleep at night." }
        Really =
          "The two of them are holding up the row. Every night they go down through the kitchen floor and brick up what the sea has opened. The bricks come out of the town's own sea wall, and whoever has the end house next must do the same or lose all nine."
        Shown = "Under the kitchen mat is a hatch, and on the steps below it stands a barrow of wet bricks."
        Pay = Small }
      { Place = "hay cliff"
        Title = "The Eleven-Year Rope"
        Asker =
          { Look = "a rope maker with burnt palms"
            Pronouns = Pronouns.He }
        Why =
          "{first} is seventy and mows the highest ledge on a rope {asker} sold her eleven years ago. Three times he has gone to fit her a new one, and three times she has shut the door. If the old one breaks, it was his rope."
        Goal = "Take the new rope to {first} at {place}, see her tied into it, and bring {asker} the old one to burn."
        End = TroubleEnd.Thing
        Thing = Some("a new rope with a red thread in it", ThingAt.Party)
        First =
          { Who =
              { Look = "a woman of seventy who owns the best ledge"
                Pronouns = Pronouns.She }
            Wants = "To have the rope left on a stone, and no visitors at mowing time." }
        Second =
          { Who =
              { Look = "a goatherd of nineteen with grass in his hair"
                Pronouns = Pronouns.He }
            Wants = "To mow the ledge in his own hat and under his own name." }
        Really =
          "{first} has not been over the edge for four years. {second} mows in her coat and hat, while she sits behind a rock and shouts at herself. A ledge goes back to the village when its owner stops mowing, and it is all that she has."
        Shown = "The figure on the ledge wears her coat, and boots three sizes bigger than hers."
        Pay = Fair }
      { Place = "cockle sands"
        Title = "Two Lines of Branches"
        Asker =
          { Look = "a donkey driver with one donkey left"
            Pronouns = Pronouns.She }
        Why =
          "Two lines of branches now mark the way over the sands, and nobody in town can say which is the right one. {asker} followed one of them, and it cost her a good donkey and a month's cockles."
        Goal = "Go to {place}, learn which line is the true one, and pull up every branch of the other."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "the sand guide, very upright"
                Pronouns = Pronouns.He }
            Wants = "To have the second line pulled up. There has been one guide and one line for forty years." }
        Second =
          { Who =
              { Look = "a cockle picker with a bundle of sticks"
                Pronouns = Pronouns.She }
            Wants = "To have the guide's line pulled up, because her brother nearly drowned on it." }
        Really =
          "Both lines are true, and both are false. Since the spring the river under the sand has had two beds, and it changes from one to the other every week. Each line is safe while the other drowns people. Neither of the two believes it, because it is the other who says so."
        Shown =
          "Two slates hang on the tide post, his and hers. The days that he has marked safe are the very days that she has crossed out."
        Pay = Fair }
      { Place = "swallow hole"
        Title = "The Bath That Healed"
        Asker =
          { Look = "a retired glove maker with healed hands"
            Pronouns = Pronouns.She }
        Why =
          "The brook at {place} comes up in the baths at the inn. They cured {asker}'s hands after twenty raw years, and she sold her house to live beside them. Now people laugh that it is only brook water, and the innkeeper may close them."
        Goal = "Go to {place}, find out what is in that water that heals, and come and tell {asker}."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "a shepherd with very clean sheep"
                Pronouns = Pronouns.He }
            Wants = "To go on using the brook. There is no other water for his flock." }
        Second =
          { Who =
              { Look = "the bath man from the inn, out of breath"
                Pronouns = Pronouns.He }
            Wants = "To have the sheep sent over the hill for good, before a guest walks this way." }
        Really =
          "It is sheep dip. {first} washes four hundred sheep in the brook against the itch, and what cures a sheep cures a glove maker. Without the sheep there is no cure, and the guests have been lying in it for six years."
        Shown = "Behind a hedge upstream is a long stone trough, stained yellow, with wet wool along its edges."
        Pay = Small }
      { Place = "almshouse row"
        Title = "Rent in Buttons"
        Asker =
          { Look = "a button maker with a face like thunder"
            Pronouns = Pronouns.He }
        Why =
          "Three gross of {asker}'s best horn buttons have gone, a pocketful at a time, and he has sent his apprentice away for it. Now he hears that a woman at {place} pays her rent in buttons."
        Goal = "Go to {place} and bring {asker} back his jar of horn buttons."
        End = TroubleEnd.Thing
        Thing = Some("a big jar of horn buttons", ThingAt.First)
        First =
          { Who =
              { Look = "the almshouse warden, a careful man"
                Pronouns = Pronouns.He }
            Wants = "To send the buttons back and be paid in money, like any other landlord." }
        Second =
          { Who =
              { Look = "an old horn carver with a magnifying glass"
                Pronouns = Pronouns.She }
            Wants = "To go on until the account is closed, which will take her the rest of her life." }
        Really =
          "{second} carved buttons for {asker}'s father for nineteen years, and was turned out with nothing. Every Sunday she lets herself into the shop with her old key and takes one week's wages in buttons, never one more. She did not know about the apprentice."
        Shown =
          "On her wall are nineteen rows of chalk strokes, a stroke a week, and a horn button is drawn through every stroke of the first row."
        Pay = Fair }
      { Place = "coffin road"
        Title = "The Empty Coffin"
        Asker =
          { Look = "a barley farmer who comes in to every market"
            Pronouns = Pronouns.She }
        Why =
          "Any path that a coffin takes is free to all for ever. {asker}'s neighbours carried one straight through her barley, and she saw with her own eyes that it was empty. Now forty cows a day go that way."
        Goal =
          "Go to {place} and get {first}, who carried it, to swear before the constable that nobody lay in that coffin."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a coffin bearer with one low shoulder"
                Pronouns = Pronouns.He }
            Wants = "To put the thing down for good. He has been paid to carry it five times, and to spoil no surprise." }
        Second =
          { Who =
              { Look = "a woman of ninety in excellent boots"
                Pronouns = Pronouns.She }
            Wants = "To go once more, by the flat way through the barley." }
        Really =
          "The coffin is {second}'s, and she was walking behind it. She is practising her funeral, because she has been to four hundred and never saw one done properly. If {first} swears, {asker} will lock the gate, and on the day itself they must carry her over the hill."
        Shown = "In the bearers' shed stands the coffin, with a list pinned to it of who is to weep, and where."
        Pay = Small }
      { Place = "underwater crawl"
        Title = "The Hall Under the Hill"
        Asker =
          { Look = "a bargeman who dives for lost anchors"
            Pronouns = Pronouns.He }
        Why =
          "{first} is his sister, and she has found a dry hall under the hill. The way is under water, and she takes in her rope whenever {asker} comes near. She has taken a lamp seller through. She and {asker} no longer eat at one table."
        Goal = "Go to {place} and talk to {first}, until she agrees to take {asker} through the water to the hall."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a cave swimmer with cropped hair"
                Pronouns = Pronouns.She }
            Wants = "To keep her brother out of the hall, even if he hates her for it." }
        Second =
          { Who =
              { Look = "a lamp seller who has been through once"
                Pronouns = Pronouns.He }
            Wants = "To tell {asker} himself. He says that a grown man has a right to his own bad news." }
        Really =
          "Their father was lost in the caves twenty years ago. He reached the hall, and lived long enough to write on the wall. {asker} was sixteen, and he tied that rope."
        Shown =
          "Scratched round the hall, at the height of a man sitting down, is: THE KNOT SLIPPED. DO NOT TELL MY SON."
        Pay = Fair }
      { Place = "book bindery"
        Title = "Half a Will"
        Asker =
          { Look = "a cook with a scorched recipe book"
            Pronouns = Pronouns.She }
        Why =
          "In the spine of her mother's recipe book {asker} found half a will. It is by the old gentleman her mother cooked for, and leaves his town house \"to my own dear\", where the paper ends. Her mother died in a rented room."
        Goal = "Go to {place}, find the other half of the will, and bring it to {asker}."
        End = TroubleEnd.Thing
        Thing = Some("the lower half of a will", ThingAt.First)
        First =
          { Who =
              { Look = "a bookbinder with glue to the elbows"
                Pronouns = Pronouns.She }
            Wants = "To sell the paper to whoever will read it out in front of everybody." }
        Second =
          { Who =
              { Look = "a paper seller, very well lodged"
                Pronouns = Pronouns.He }
            Wants = "To buy the paper and hear no more of it. He has lived in that house for nine years." }
        Really =
          "The house was left to Biscuit, a spaniel, and after him to whoever fed him. Biscuit bit the will in two before it was read. {asker}'s mother cooked his dinners for eleven years. Then the old man died, and {second} fed him until the end."
        Shown =
          "The lower half of the will has tooth marks along its edge, and by the glue pot hangs a portrait of a fat spaniel with a key on his collar."
        Pay = Small }
      { Place = "castle for sale"
        Title = "Sixty-One Steps"
        Asker =
          { Look = "a farmer with hens in her kitchen"
            Pronouns = Pronouns.She }
        Why =
          "The castle is being sold off stone by stone. {asker} spent the money for a new barn on its staircase, sixty-one good steps to build the walls from. She has the receipt, two letters that say \"soon\", and all her hens in the kitchen."
        Goal = "Go to {place} and have the sixty-one steps loaded on carts for {asker}, to the last one."
        End = TroubleEnd.Thing
        Thing = Some("a staircase of sixty-one stone steps", ThingAt.Place)
        First =
          { Who =
              { Look = "a stonemason who has stopped work"
                Pronouns = Pronouns.She }
            Wants = "To turn over every step and send each one home, if it takes her ten years." }
        Second =
          { Who =
              { Look = "a sales clerk with three pens"
                Pronouns = Pronouns.He }
            Wants = "To see the steps carted off as they lie, right side up, and no stone looked at twice." }
        Really =
          "The steps are gravestones. Some lord had them out of the old burying ground two hundred years ago and laid them with the writing down. Half the names on them are names that people in the town still have, and {asker}'s is one."
        Shown = "One step lies turned over in the grass. It says: HERE LIES ANN OF THE MILL. SHE WAS RIGHT."
        Pay = Fair }
      { Place = "midstream island"
        Title = "Four Fights Lost"
        Asker =
          { Look = "a carter who pulls her own cart"
            Pronouns = Pronouns.She }
        Why =
          "{asker} watches the prize fights from the river bank, and always bets on {first}, the best boxer on the island. This summer {first} has lost four fights running to the ferryman's son. {asker}'s mule went on the fourth."
        Goal =
          "Go to {place} and get {first} to give his word that he will fight the ferryman's son once more, and win. {asker} will bet her cart on it and get back the mule."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a huge boxer with mortar in his eyebrows"
                Pronouns = Pronouns.He }
            Wants = "To fall down once more, in exactly the right place, and never box again." }
        Second =
          { Who =
              { Look = "the ferryman's son, a champion with a worried face"
                Pronouns = Pronouns.He }
            Wants = "One honest fight, with the boxer trying his hardest, even if it costs him the title." }
        Really =
          "The law of neither bank reaches the island. It has a rule of its own, which only the ferrymen remember: the winner takes the purse, and the loser keeps the ground he falls on. {first} has lived in other people's back rooms for thirty years. He has fallen in a neat square, and still needs a floor."
        Shown =
          "Each wall of the new house is exactly as long as the boxer. In the grass along the newest one is the print of a big man lying very straight."
        Pay = Small }
      { Place = "log raft camp"
        Title = "Boots on the Pine"
        Asker =
          { Look = "a bootmaker with a shop full of boots"
            Pronouns = Pronouns.He }
        Why =
          "When a raftsman drowns, his boots are nailed to a pine above the rapids, soles outwards. One pair there has {asker}'s mark on the soles, for every raft to see. Now no raftsman will buy from him, and sixty pairs are on his shelves."
        Goal = "Go to {place}, have the boots with {asker}'s mark taken down from the pine, and bring them to him."
        End = TroubleEnd.Thing
        Thing = Some("a pair of raftsman's boots, nailed up by the soles", ThingAt.Place)
        First =
          { Who =
              { Look = "the head of the raft crew, with a claw hammer"
                Pronouns = Pronouns.She }
            Wants =
              "To take the boots down. A pair goes up there with a name or not at all, and the man these were made for is selling hats." }
        Second =
          { Who =
              { Look = "the camp cook, who has hidden the only ladder"
                Pronouns = Pronouns.He }
            Wants = "To keep the boots on the pine, though he will not say why, and goes red when he is asked." }
        Really =
          "The hatter sold his boots to a new hand on the night he left. Next day the river took the new hand, and gave back only the boots. {second} had cooked him his one breakfast, forgot to ask his name, and is ashamed to say so. The boots are all the grave that the man has."
        Shown =
          "In the cook's tent hang twelve tin mugs, each with a name scratched on it. The thirteenth is the best polished, and has no name."
        Pay = Fair }
      { Place = "saffron field"
        Title = "Two Hundred Returned Buns"
        Asker =
          { Look = "a spice seller eating a stale bun"
            Pronouns = Pronouns.She }
        Why =
          "Every year {asker} buys one sealed jar from a saffron farm. This year's was full of dyed marigold. Two hundred wedding buns were sent back, she had to pay for them all, and she is still eating them."
        Goal = "Go to {place}, and bring {asker} the jar of true saffron that she paid for."
        End = TroubleEnd.Thing
        Thing = Some("a sealed jar of true saffron", ThingAt.First)
        First =
          { Who =
              { Look = "the eldest of three cousins, with the farm's seal round her neck"
                Pronouns = Pronouns.She }
            Wants = "To give {asker} a true jar and say sorry, and to have nobody ask whose jar she was sent." }
        Second =
          { Who =
              { Look = "the landlord's steward, with a yellow spoon in his hat"
                Pronouns = Pronouns.He }
            Wants =
              "To carry home nine more jars as good as the first one. His master has never been so pleased with a rent." }
        Really =
          "{asker} was sent the landlord's rent. The landlord wants ten jars a year from a field that fills eleven, so for twelve years the cousins have paid him in marigold and sold the saffron. This year one of them mixed up two jars. He has tasted saffron at last, and wants more."
        Shown =
          "In the barn stands a crate with the landlord's arms on it. Nine glass jars are in it, all full of orange petals, and the tenth hole is empty."
        Pay = Fair }
      { Place = "blown field"
        Title = "The Field Over the Hedge"
        Asker =
          { Look = "the farmer from West Farm, in very clean boots"
            Pronouns = Pronouns.He }
        Why =
          "One night the wind took the soil off {asker}'s best field and piled it over {first}'s hedge, as high as the gate. {first} has sown beans there and will not give it back. {asker} has only stones, and has sold his ox."
        Goal =
          "Go to {place} and see the soil carted home over the hedge, until the gate opens again and {asker} has a field to plough."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a bean farmer who has waited years for good soil"
                Pronouns = Pronouns.She }
            Wants =
              "To keep the soil and pick her beans. She never asked the wind for it, and she will not say sorry for it." }
        Second =
          { Who =
              { Look = "her old father, with a spade as worn as a spoon"
                Pronouns = Pronouns.He }
            Wants = "To dig the gate free and send the soil home, because he knows what it is to plough stones." }
        Really =
          "When {second} was a boy, the wind blew the other way. The same soil left this farm for West Farm, where {asker}'s grandfather sowed beans in it, went to law, and won. What the wind brings, beans may keep. Only {second} remembers, and he has not told his daughter that she would win too."
        Shown =
          "On the old gatepost that he has dug clear, somebody has carved a puffing face, a row of beans and a judge's scales. The face blows towards West Farm."
        Pay = Fair }
      { Place = "digging out store"
        Title = "Five Times Dug Out"
        Asker =
          { Look = "a baker with a cold oven"
            Pronouns = Pronouns.She }
        Why =
          "After heavy snow the neighbours dig one another out, and whoever is dug out owes a turn with a shovel. {first}, next door, has been dug out five times and never dug. {asker} must do his turns, and her oven goes out."
        Goal =
          "Go to {place}, where the shovels hang, and get {first} to take one down and sign for the five turns that he owes."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a chimney sweep as thin as his brush"
                Pronouns = Pronouns.He }
            Wants = "To stay in this street, go on owing his turns, and never have a shovel in his hands when it snows." }
        Second =
          { Who =
              { Look = "his wife, with the pots packed on a handcart"
                Pronouns = Pronouns.She }
            Wants =
              "To take him to live where it never snows. The poor man cannot pay a call, she says, without being buried." }
        Really =
          "{first} has never once been caught by the snow. He is thin enough to crawl into a drift, so he goes in to whoever is buried, and keeps them company until the shovels come. Those five say that he was paying a call, because his wife would stop him. If he digs, nobody goes in."
        Shown =
          "The sweep's bag hangs on the last peg. There is no brush in it, only candle ends, a flask of soup, a pack of cards and knee pads worn through."
        Pay = Small }
      { Place = "burnt record office"
        Title = "Land for Two Towns"
        Asker =
          { Look = "a timber merchant with splinters in a good coat"
            Pronouns = Pronouns.He }
        Why =
          "The land records burned, so everybody wrote down what they owned, and it added up to two towns. Until the sum comes right, nobody may build. {asker} has sold his house to buy a yard, and sleeps there on his planks."
        Goal =
          "Go to {place}, find out who has claimed more land than they bought, and come and tell {asker} the names."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "the old records clerk, who has lost his eyebrows"
                Pronouns = Pronouns.He }
            Wants = "To hang the office's old measuring rod on its nail again, so that every paper in town is right." }
        Second =
          { Who =
              { Look = "a surveyor with a bright new rod"
                Pronouns = Pronouns.She }
            Wants = "To measure the whole town again, and give everybody a paper that says what is really there." }
        Really =
          "Nobody has claimed too much. The office's own rod, which has measured every plot for two hundred years, is nearly a third too short, and by that rod the town really is two towns. One true measuring would put the sum right, and tell every household that it owns half of what it paid for."
        Shown =
          "Two measuring rods lean on the burnt wall, each with the town's seal on its end. The black one from the ashes is a third shorter than the new one."
        Pay = Fair }
      { Place = "mule ledge"
        Title = "Sacks of Straw"
        Asker =
          { Look = "a salt carrier with a hoarse voice"
            Pronouns = Pronouns.He }
        Why =
          "On the cliff road an unloaded mule must stand aside for a loaded one. Some drivers now load empty mules with straw. Every evening {asker} comes home unloaded, and stands an hour at the edge while straw goes by. The dog gets his supper."
        Goal =
          "Go to {place} and get {first}, who speaks for the drivers, to promise that no mule will go out loaded with straw again."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a mule driver with a bite mark on his hat"
                Pronouns = Pronouns.He }
            Wants = "To keep the straw going out and the road open, because twelve families live by it." }
        Second =
          { Who =
              { Look = "a road mender with a pick on her shoulder"
                Pronouns = Pronouns.She }
            Wants =
              "To close the road for a season and cut the waiting places deeper, so that no beast need stand at the edge." }
        Really =
          "The mules have learnt the rule. The one with no load has to stand on the outside, over the drop, so not one of them will now leave the stable without a sack on her back. No driver will admit that he takes orders from a mule. {asker}'s own still goes bare, because she is blind on that side."
        Shown =
          "In the stable door a mule with nothing on her back has sat down in the road. The next one gets a sack of straw, and walks out by herself."
        Pay = Small }
      { Place = "fasting caves"
        Title = "Half a Stone Heavier"
        Asker =
          { Look = "a seamstress in a much patched shawl"
            Pronouns = Pronouns.She }
        Why =
          "A new guild master must live on broth for forty days, and a rich one paid {second}, {asker}'s husband, to do it for him. By the cave warden's scales he gained half a stone. So there is no paper, and no money for rent."
        Goal =
          "Go to {place}, have {first} weigh {second} again on scales that work, and bring {asker} the signed paper that says he kept the fast."
        End = TroubleEnd.Thing
        Thing = Some("a paper that says the fast was kept, not yet signed", ThingAt.First)
        First =
          { Who =
              { Look = "the cave warden, who oils her scales every day"
                Pronouns = Pronouns.She }
            Wants = "To write on the paper how a man can gain by fasting, or else not to sign it." }
        Second =
          { Who =
              { Look = "a thin man whose coat has begun to fit"
                Pronouns = Pronouns.He }
            Wants = "To have the paper signed with no reason on it, because {asker} will read it." }
        Really =
          "The scales are right, and he never cheated. The rule allows three bowls of barley broth a day, and that is more than {second} eats at home. For two years he has come in at night and said that he had supper at work, so that there would be enough for {asker}."
        Shown =
          "His belt hangs outside his cave. New holes have been cut in it, each tighter than the last, and the leather is worn at every one."
        Pay = Unpaid }
      { Place = "pay office"
        Title = "A Penny for the Band"
        Asker =
          { Look = "a labourer with a dented trumpet"
            Pronouns = Pronouns.He }
        Why =
          "Every pay day a penny is kept back from each worker for the band. {asker} has paid it for nine years. He has bought a trumpet and learnt it, so as to join, and his landlady has moved him to the woodshed."
        Goal =
          "Go to {place}, find out where the band meets and who leads it, and come and tell {asker} where to bring his trumpet."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "the paymaster, who never leans on a wall"
                Pronouns = Pronouns.He }
            Wants = "To have the pennies go where they have always gone, and no drumming anywhere near the walls." }
        Second =
          { Who =
              { Look = "a fiddler with four friends and a very big drum"
                Pronouns = Pronouns.She }
            Wants = "To be the band. They have come for the pennies, and mean to play here every pay day." }
        Really =
          "The band is iron. The pay office split down the middle forty years ago, and a hoop under the plaster, right round the building, holds it together. The pennies pay a smith to tighten it every year, and there is not one to spare. {first} tells nobody, because nobody would come in."
        Shown =
          "Where plaster has dropped off the back wall, an iron band as broad as a hand runs across a crack. Beside its great screw are forty strokes of chalk."
        Pay = Small }
      { Place = "notice wall"
        Title = "A Sow Among the Cakes"
        Asker =
          { Look = "a pastry cook with trotter marks on her apron"
            Pronouns = Pronouns.She }
        Why =
          "In this town a law lasts until its notice is taken down from the wall. The bill sticker has begun to peel it, and the ban on pigs came off first. Now a sow lives in {asker}'s cake shop, and the law allows it."
        Goal = "Go to {place}, find the ban on pigs among the peeled paper, and see it pasted up on the wall again."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "the bill sticker, in paste to the elbows"
                Pronouns = Pronouns.He }
            Wants = "To peel down to the bricks, burn what is at the bottom, and paste all the rest back." }
        Second =
          { Who =
              { Look = "a swineherd with eleven pigs and no yard"
                Pronouns = Pronouns.He }
            Wants = "To have the bottom notice left where it is, so that his pigs may go on walking where they like." }
        Really =
          "The oldest notice on the wall forbids anybody to stick a notice on it. Nobody ever took it down, so it is still the law, and no law pasted on top of it was ever lawful. {first} has stuck up bills there for forty years, and has only now read of it in his grandfather's paste book."
        Shown =
          "In the peeled corner, under a foot of paper, the first notice shows. It says: STICK NO BILLS ON THIS WALL. BY ORDER."
        Pay = Fair }
      { Place = "bat dung pit"
        Title = "The Snake on the Ladder"
        Asker =
          { Look = "a dung seller with an empty cart"
            Pronouns = Pronouns.He }
        Why =
          "Nothing feeds a garden like the dung from the bat pit. But a snake as long as {asker}'s cart lies along the only ladder, and will not move for shouting, smoke or sticks. He has sold nothing since spring and eats the horse's oats."
        Goal =
          "Go to {place}, get the snake off the ladder, and see that it stays off until {asker} has filled his cart."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a dung digger with a tape measure"
                Pronouns = Pronouns.She }
            Wants = "To sell the snake to a shoemaker, who pays by the yard." }
        Second =
          { Who =
              { Look = "the ladder hand, an old man with spangled braces"
                Pronouns = Pronouns.He }
            Wants =
              "To leave the snake where she eats well, and haul the dung up on a rope for {asker}, bad back and all." }
        Really =
          "She is a show snake. {second} toured the fairs with her until he could no longer feed her. She climbs a ladder, lies along it, and waits for applause. If somebody claps she comes down and follows them home, and she eats a goose a day. He dares not clap, and is ashamed to say why."
        Shown =
          "In the ladder hand's hut hangs an old show bill. On it are a snake along a ladder, a man in spangles, and a crowd clapping with all its hands."
        Pay = Fair }
      { Place = "village seed loft"
        Title = "The Sack Left Behind"
        Asker =
          { Look = "a farmer with an empty seed basket"
            Pronouns = Pronouns.She }
        Why =
          "A flood washed out {asker}'s field, and nobody in the next village will lend her a cupful of seed corn. Each family there has a sealed sack in the loft, and one family has left to find work. She is living on turnips."
        Goal =
          "Go to {place}, get {first} to let the absent family's sack come down, and bring it to {asker} with the seal unbroken."
        End = TroubleEnd.Thing
        Thing = Some("a sealed sack of seed corn", ThingAt.Place)
        First =
          { Who =
              { Look = "the seed keeper, with a key on a very short string"
                Pronouns = Pronouns.She }
            Wants = "To let no sack come down and no seal be broken, for the good name of the whole village." }
        Second =
          { Who =
              { Look = "a thin rat catcher who is paid by the rat"
                Pronouns = Pronouns.He }
            Wants =
              "To have every sack cut open in front of everybody, and be told why there is not a rat in the place." }
        Really =
          "That sack holds the only seed corn in the village. Last winter every other family came to {first} by night for the key, ate its own seed, and filled its sack with sawdust. She sealed them all again, and each believes that it was the only one. The absent family left because they would not eat theirs."
        Shown =
          "Under every sack but one lies a pinch of sawdust. The only mouse in the loft is sitting on the beam above that one."
        Pay = Unpaid }
      { Place = "burial club office"
        Title = "Thirty Years of Pennies"
        Asker =
          { Look = "a net washer of seventy with red cheeks"
            Pronouns = Pronouns.She }
        Why =
          "A penny a week to the burial club buys a member her funeral. {asker} has paid for thirty years, but she feels so well that she would sooner have a boat. The clerk says no, and she still washes other people's nets."
        Goal = "Go to {place} and bring {asker} back her thirty years of pennies, so that she can buy the boat."
        End = TroubleEnd.Thing
        Thing = Some("the burial club's cash box", ThingAt.First)
        First =
          { Who =
              { Look = "the club clerk, who writes on both sides of the paper"
                Pronouns = Pronouns.He }
            Wants =
              "To keep every penny in the box until the cold weather, and to pay for no funeral if he can help it." }
        Second =
          { Who =
              { Look = "the club's coffin maker, with clean tools"
                Pronouns = Pronouns.She }
            Wants = "To have the pennies spent on coffins, as the rules say. She has not sold one for nine years." }
        Really =
          "{first} hates the price of a funeral, and has found that it is cheaper to keep people alive. He spends the pennies on coal, oranges and a doctor, and the members think that the harbour sends them. {asker}'s money has gone on {asker}. What is left in the box is everybody's coal for the winter."
        Shown =
          "Behind the little coffin stand sacks of coal and boxes of oranges, each with a member's name on it, and a price list for funerals with the total underlined twice."
        Pay = Small }
      { Place = "ballast hill"
        Title = "The Captain's Black Stones"
        Asker =
          { Look = "a beekeeper with a honey stall"
            Pronouns = Pronouns.She }
        Why =
          "Ships carry stones for weight, and may tip them out only at {place}. Foreign flowers grow there, and feed {asker}'s forty hives. Now a captain has ten labourers digging his black stones out again, and her bees are eating their own honey."
        Goal =
          "Go to {place}, stop the digging, and see the black stones put back and the flowers planted over them again."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a ship's captain who counts every stone"
                Pronouns = Pronouns.He }
            Wants = "To have the whole of his load back on board, down to the gravel." }
        Second =
          { Who =
              { Look = "the harbour's ballast keeper, holding on to her hat"
                Pronouns = Pronouns.She }
            Wants =
              "To have every stone stay. What is tipped out there is the town's, and only the hill keeps the sea wind off its roofs." }
        Really =
          "The stones are {first}'s home. Ships carried his island off as ballast, a load at a time, and he took the load that put it under water. By law its people keep their fishing grounds only while some of it stands dry at high tide. He means to pile it up again."
        Shown =
          "Pinned to a barrow of black stones is a chart of one island, drawn over and over, each outline smaller than the last, down to a dot."
        Pay = Fair }
      { Place = "witness lodgings"
        Title = "One More Thing, My Lord"
        Asker =
          { Look = "a salt maker with fish scales on his apron"
            Pronouns = Pronouns.He }
        Why =
          "Nobody may work {asker}'s salt pans until the court says whose they are, so he guts fish for a living. {first} is his own witness. Whenever the case looks finished, {first} remembers a little more, and the judge puts off his ruling again."
        Goal =
          "Go to {place}, where the court boards its witnesses, and get {first} to tell the clerk all he remembers and sign his name under it."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a dock porter with a dent in his forehead"
                Pronouns = Pronouns.He }
            Wants = "To stay for supper, whatever it is, and for the supper after that." }
        Second =
          { Who =
              { Look = "a goatherd, witness for the other side"
                Pronouns = Pronouns.She }
            Wants = "To have {first} sign and be done, so that the court lets her go home to her goats." }
        Really =
          "A falling crate knocked out {first}'s memory, and the foreign cook's dishes are bringing it back. Soup gave him the salt pans, and eel pie gave him a sister. No dish has given him his name yet. The one he uses came off a flour sack, and a witness who signs a false name does not count."
        Shown =
          "He has drawn on the tablecloth in gravy: a street, a blue door, a girl with a plait. Beside each he has written what he was eating."
        Pay = Small }
      { Place = "sailors' pay office"
        Title = "The Two Mrs Marrows"
        Asker =
          { Look = "a grocer with bare shelves and a full slate"
            Pronouns = Pronouns.He }
        Why =
          "The pay office gives half of a sailor's wages to his wife. {first} and {second} each hold a note for it signed by Tom Marrow, so the clerk pays neither. Both live on credit from {asker}'s shop, and he is down to one cheese."
        Goal =
          "Go to {place}, find out which of {first} and {second} is Tom Marrow's lawful wife, and tell {asker}, so that the clerk can pay her."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "a tall woman with a rolling walk"
                Pronouns = Pronouns.She }
            Wants = "To have Tom Marrow written down as lost at sea, and to live quietly on a widow's pension." }
        Second =
          { Who =
              { Look = "a small woman who ties her shawl with a sailor's knot"
                Pronouns = Pronouns.She }
            Wants = "To have Tom Marrow alive and on the crew list for the next voyage." }
        Really =
          "There is no Tom Marrow. The fleet signs on only married men, because they come home. So {first} and {second} made one up, and they go to sea as him in turn. Whoever sails signs the half wages over to the other. {first} has had enough of the sea, and {second} loves nothing else."
        Shown =
          "Out of the sea bag between them sticks a razor, still in the shop's paper, and both women have tar in the creases of their hands."
        Pay = Fair }
      { Place = "upright wreck"
        Title = "Forty Sailors, No Rent"
        Asker =
          { Look = "a lodging house keeper with a stiff neck"
            Pronouns = Pronouns.She }
        Why =
          "The tall ship on the reef has a whole fleet's wages in a chest, bolted to her cabin floor. Her forty sailors lodge with {asker}, and cannot pay until it comes ashore. They have every bed, and she sleeps on the kitchen table."
        Goal =
          "Go out to {place}, unbolt the chest, and bring it to {second}, the paymaster on the beach, so that the sailors can pay their rent."
        End = TroubleEnd.Thing
        Thing = Some("an iron chest with a fleet's wages in it", ThingAt.Place)
        First =
          { Who =
              { Look = "the ship's boatswain, in a clean collar"
                Pronouns = Pronouns.He }
            Wants = "To keep the sails up and the chest where it is. He says that the voyage is going well." }
        Second =
          { Who =
              { Look = "the fleet's paymaster, wet to the ankles"
                Pronouns = Pronouns.He }
            Wants =
              "To have the sails down and the chest on the beach. Everybody he asks to swim out turns out to be one of the forty." }
        Really =
          "A crew earns wages until the sails come down. So after each gale the forty row out by night and set them again, and for two years they have been paid to sail a rock. It eats up the rest of the fleet's wages, and the sails are pulling her over. But no captain hires men off a wreck."
        Shown =
          "The deck is scrubbed white. On the cabin table lies the log, written up this morning: ALL HANDS WELL. WIND GOOD. NO PROGRESS."
        Pay = Unpaid }
      { Place = "mudflat guides' hut"
        Title = "A Cake for Eighty"
        Asker =
          { Look = "a baker with icing in his eyebrows"
            Pronouns = Pronouns.He }
        Why =
          "The guides never take a bride and a coffin over to the island on one tide. {first}, a bride, and {second}, with a coffin, want the same tide, and neither will take the next. {asker}'s unpaid wedding cake for eighty fills his bed."
        Goal =
          "Go to {place} and get {first} and {second} to agree which of them crosses first, so that the cake can go over with the bride."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a bride in mud boots, with a kettle on her back"
                Pronouns = Pronouns.She }
            Wants = "To be on the island before {second}. She is ashamed to tell a stranger why." }
        Second =
          { Who =
              { Look = "an old porter sitting by his sister's coffin"
                Pronouns = Pronouns.He }
            Wants = "To be on the island before {first}, and to sleep there. He has brought his own chair." }
        Really =
          "The island lets ninety-one people live on it, and never one more. The death of {second}'s sister has left one place, and whoever asks first will have it. Without it {first} cannot live with her husband. {second} gave up his own place at sixteen, on the day his sister was born, and has not been home since."
        Shown =
          "By the hut door the guides have painted how many people live on the island. The 91 is crossed out, and the 90 under it is still wet."
        Pay = Fair }
      { Place = "street boat loft"
        Title = "The Unpaid Flood Boat"
        Asker =
          { Look = "a laundress with a ground-floor room"
            Pronouns = Pronouns.She }
        Why =
          "Each low street pays a penny a week for a flood boat, kept for it at {place}. No flood has come for ten years, so {asker}'s neighbours have stopped paying. Her mother cannot climb stairs, and without the boat she would drown in bed."
        Goal =
          "Take {asker}'s savings to {place}, pay what her street owes, and see its boat brought down and tied up at the river stairs by her door."
        End = TroubleEnd.Place
        Thing = Some("a stocking full of pennies", ThingAt.Party)
        First =
          { Who =
              { Look = "a boatwright with varnish on his cuffs"
                Pronouns = Pronouns.He }
            Wants = "To keep every boat where it hangs, and his lodgers at the end of the loft where they are." }
        Second =
          { Who =
              { Look = "the penny collector, with a heavy bag"
                Pronouns = Pronouns.She }
            Wants = "To see one boat go down to the river, so that she can ask for pennies with a straight face." }
        Really =
          "No boat can leave the loft. The pennies never paid for the varnish, so nine years ago {first} walled off one end and let it to three families. Their rent keeps the boats beautiful. The only doors wide enough for a boat are in their bedroom."
        Shown =
          "Behind a thin wall is a bedroom with doors as wide as a barn's. A boat hoist hangs over the double bed, with washing on its chain."
        Pay = Unpaid }
      { Place = "pawnbroker's shop"
        Title = "The Saturday Saw"
        Asker =
          { Look = "a wedding fiddler with a borrowed drum"
            Pronouns = Pronouns.She }
        Why =
          "A joiner pawns his saw to {first} every Saturday, buys it back on Monday, and is never charged a penny. {asker} has paid twopence a week on her fiddle for two years, and still plays at weddings on a drum."
        Goal =
          "Go to {place} and get {first} to give {asker} the joiner's terms: no charge, every penny she has paid counted towards the loan, and the fiddle handed back."
        End = TroubleEnd.Person
        Thing = Some("a fiddle with a pawn ticket on it", ThingAt.First)
        First =
          { Who =
              { Look = "a pawnbroker with very good scales"
                Pronouns = Pronouns.She }
            Wants =
              "To see the joiner's gold piece back in her hand every Monday, and never spent outside the nine shops." }
        Second =
          { Who =
              { Look = "a barrel washer with a gold piece in his fist"
                Pronouns = Pronouns.He }
            Wants = "To keep the gold piece for once, instead of paying his bill with it, and buy a pony." }
        Really =
          "The gold piece that {first} lends on the saw is lead. The joiner pays the baker with it, she pays the miller, and so on round nine shops that all owe one another. By Monday it has cleared every debt and is back with the joiner. Only {first} knows, and she will not charge for lead."
        Shown =
          "On the counter is a slate with nine shops drawn on it, joined by arrows into a ring. Beside it stands a little pot of gold paint."
        Pay = Small }
      { Place = "rented burial vault"
        Title = "The Only Dry Niche"
        Asker =
          { Look = "a glazier in a widow's shawl"
            Pronouns = Pronouns.She }
        Why =
          "{asker} rents a niche for her dead husband at {place}, and water drips on him. The one dry niche is let to {first}, who is alive and well and only sits there on a chair. She goes without dinner to buy oilcloth."
        Goal =
          "Go to {place} and get {first} to give up the dry niche, so that {asker}'s husband can be carried across to it."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a cheerful old grocer with a folding chair"
                Pronouns = Pronouns.He }
            Wants = "To keep his niche, and see all the bones by the stairs back in theirs, paid up or not." }
        Second =
          { Who =
              { Look = "the vault keeper, with a bucket in each hand"
                Pronouns = Pronouns.She }
            Wants = "To have {first} out, and every rent paid as before. Buckets and plaster cost money." }
        Really =
          "The vault belongs to its tenants, and every tenant who comes to a meeting has a vote. The others are all dead, so {first} is the meeting. He has voted to end all rent. The bones put out for arrears may go home, but there will be no money to stop the drips."
        Shown =
          "On a small table by the chair lie a bell and a minute book, open at: PRESENT, ONE. ABSENT, TWO HUNDRED AND SIX. CARRIED."
        Pay = Small }
      { Place = "mushroom quarry"
        Title = "The Roped-Off Steps"
        Asker =
          { Look = "a pie seller with a full tray"
            Pronouns = Pronouns.He }
        Why =
          "Mushroom growers in the old quarry tunnels cut a pillar thin to fit in one more bed, right under the courthouse. Now the court is shut and its steps are roped off. {asker} sold his pies there, and has to eat them himself."
        Goal =
          "Go to {place} and see the thin pillar built up again as thick as it was, so that the courthouse can open."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a mushroom grower with a lamp on her hat"
                Pronouns = Pronouns.She }
            Wants = "To have the pillar left thin, the court left shut, and nobody near either with a ladder." }
        Second =
          { Who =
              { Look = "a mason with ninety cartloads of stone on order"
                Pronouns = Pronouns.He }
            Wants = "To build the pillar up thick, right to the roof, and be paid by the cartload." }
        Really =
          "The pillar holds up nothing. It stops a foot short of the roof. The city paid the old quarrymen for each pillar they left, so they left a few for show. {first} knows, but the growers are far behind with the rent of their homes, and theirs is the first case when the court opens."
        Shown = "High above the lamps, a cat and five kittens are asleep on top of the thin pillar."
        Pay = Small }
      { Place = "burnt playhouse"
        Title = "The Missing Last Act"
        Asker =
          { Look = "an innkeeper with a hammer in her belt"
            Pronouns = Pronouns.She }
        Why =
          "The playhouse burned down before the last act of a new play. Half of {asker}'s customers swear that the captain marries the queen, and the other half that she has his head off. They have broken nine of her benches over it."
        Goal =
          "Go to {place}, find the last act, and bring it to {asker}, who will read it out at the inn and settle the matter."
        End = TroubleEnd.Thing
        Thing = Some("the last act of a play, folded very small", ThingAt.First)
        First =
          { Who =
              { Look = "the prompter, on a scorched stool with a cash box"
                Pronouns = Pronouns.She }
            Wants = "To keep the last act in her pocket, and go on seeing callers one at a time." }
        Second =
          { Who =
              { Look = "the playwright, in his only coat"
                Pronouns = Pronouns.He }
            Wants = "To have his last act read out to the whole city, exactly as he wrote it." }
        Really =
          "{first} asks each caller how they hope it ended, takes a penny, and tells them just that. A sailor's widow went home singing. The true last act is one line long. The playwright had not been paid for the first four, so he sank the ship with everybody on it."
        Shown =
          "Under the prompter's stool are four boxes of ticket stubs, marked WEDDING, REVENGE, HE COMES HOME and THE DOG LIVES."
        Pay = Fair }
      { Place = "healing shrine"
        Title = "A Crutch Left Behind"
        Asker =
          { Look = "a knife grinder whom strangers touch for luck"
            Pronouns = Pronouns.He }
        Why =
          "{asker} went to {place} lame, hung up his crutch, and was carried home by a cheering crowd. Now his back hurts so much that he cannot work his grindstone, and he is ashamed to be seen going back for the crutch."
        Goal =
          "Go to {place}, get {asker}'s own crutch, the one with a red rag round it, and bring it to him without any fuss."
        End = TroubleEnd.Thing
        Thing = Some("a crutch with a red rag round the top", ThingAt.Place)
        First =
          { Who =
              { Look = "the bone setter, who keeps twenty beds for the poor"
                Pronouns = Pronouns.She }
            Wants =
              "To keep every crutch, on the beams or out on loan. The pilgrims come to see them, and their pennies pay for the beds." }
        Second =
          { Who =
              { Look = "the turner who makes the crutches, a very short man"
                Pronouns = Pronouns.He }
            Wants = "To take down every crutch he ever made and burn it, and not be asked why." }
        Really =
          "It is the crutches that lame people. {second} measured them all against himself, and they bend anybody taller sideways. Whoever leaves one behind is soon well. {asker}'s leg healed years ago. His back hurts because it is growing straight, and the crutch would lame him again."
        Shown =
          "The crutches on the beams are all exactly one length. A grown pilgrim leaning on a borrowed one is bent over like a hook."
        Pay = Fair }
      { Place = "ice cutters' barn"
        Title = "The Flowers in the Ice"
        Asker =
          { Look = "a baker with flour in his eyebrows"
            Pronouns = Pronouns.He }
        Why =
          "Here a husband gives his wife her wedding flowers back after twenty years. {asker} had them frozen in ice, and told her that he threw them away. He has slept by the oven ever since, and now the ice cutters won't hand them over."
        Goal = "Go to {place} and bring {asker} the block of ice with the flowers in it."
        End = TroubleEnd.Thing
        Thing = Some("a block of ice with a bride's flowers in it", ThingAt.Place)
        First =
          { Who =
              { Look = "the oldest ice cutter, who only whispers"
                Pronouns = Pronouns.He }
            Wants = "To have nobody touch that wall of ice, or drop anything, or sneeze." }
        Second =
          { Who =
              { Look = "a young ice cutter with a bucket of fish"
                Pronouns = Pronouns.She }
            Wants = "To pull the wall of ice down and let the warm air in. She says that it is cruel to wait." }
        Really =
          "A bear is asleep in the sawdust behind that block. She came in for the winter, and in the barn the winter never ends, so she has slept for two years and grown thin. The cutters tell nobody, because the town would shoot her. Take the block out, and the warm air wakes a hungry bear."
        Shown =
          "Beside the flowers the ice has melted into a smooth round hole with brown hairs stuck to it. A puff of steam comes out, then nothing, then another puff."
        Pay = Fair }
      { Place = "underground canal"
        Title = "Two Boats, One Tunnel"
        Asker =
          { Look = "a glass maker with soot on a silk scarf"
            Pronouns = Pronouns.He }
        Why =
          "The boat with {asker}'s sand has met another in the canal tunnel, where two cannot pass. Crews are paid by the trip, and neither will go back. A glass furnace cracks if it goes cold, so he has burnt his dining table."
        Goal =
          "Go to {place} and have the other boat taken back out of the tunnel, so that the boat with the sand can come through."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a boatwoman with enormous calves, flat on her back"
                Pronouns = Pronouns.She }
            Wants = "To keep every drop of water in the canal. Walking boats along a wall is all the work she knows." }
        Second =
          { Who =
              { Look = "a goatherd from the next valley, wet to the knees"
                Pronouns = Pronouns.He }
            Wants = "To let the water run where it runs now. He has not carried a bucket since the boats met." }
        Really =
          "Neither boat can move. There is a hole in the floor of the canal, and the water sucks both of them down on it like corks, while each crew thinks that the other is holding on. What leaks past them fills the wells of the next valley, which had been dry for thirty years."
        Shown =
          "Bits of straw float on the water. From both ends of the tunnel they drift towards the two boats, and there they go under."
        Pay = Rich }
      { Place = "cracked dam"
        Title = "Asleep in a Rowing Boat"
        Asker =
          { Look = "a plum grower in a cork jacket"
            Pronouns = Pronouns.She }
        Why =
          "{asker} lives right under the dam, which is cracked from top to bottom. The keeper glues slips of glass across the crack, and they break whenever it widens. Her pickers have all left, and she sleeps in a rowing boat tied to a plum tree."
        Goal =
          "Take this roll of sheet lead, which bends and does not break, to {place}. See the whole crack covered with it, and no glass left there."
        End = TroubleEnd.Place
        Thing = Some("a heavy roll of sheet lead", ThingAt.Party)
        First =
          { Who =
              { Look = "the dam keeper, in a grey shirt with a red one over his arm"
                Pronouns = Pronouns.He }
            Wants = "To keep the crack open and the glass across it, where he can see it from his bed." }
        Second =
          { Who =
              { Look = "the landowner, with a bunch of keys to empty cottages"
                Pronouns = Pronouns.She }
            Wants = "To have the crack covered and the glass gone, before her last tenants pack up and go." }
        Really =
          "The dam is sound, and it is the mountain that moves. Each time a glass breaks, rock comes down in the mine a day later. So {first} hangs out a red shirt, and the miners who know the sign stay in bed. They tell nobody, because the mine would stop their pay."
        Shown =
          "On the keeper's wall are two lists of dates, headed GLASS and MINE. Every date under MINE is one day after a date under GLASS."
        Pay = Small }
      { Place = "damp weaving cellar"
        Title = "Rent Forgiven in Red Thread"
        Asker =
          { Look = "a landlady with a large account book"
            Pronouns = Pronouns.She }
        Why =
          "The weavers at {place} hear the talk of the street, and weave it into tablecloths. Five of {asker}'s tenants have cloths which say that she lets them off the rent. She never said so. They pay nothing, and she has sold her piano."
        Goal =
          "Go to {place} and get {first}, who wove the five cloths, to come and tell the tenants that those are not {asker}'s words."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a night weaver, and one of the five tenants"
                Pronouns = Pronouns.He }
            Wants =
              "To hold {asker} to what the cloths say. He wove it as he heard it, and he has four children to feed." }
        Second =
          { Who =
              { Look = "a thread winder, the only tenant who still pays"
                Pronouns = Pronouns.She }
            Wants = "To have the five cloths called worthless, and to see everybody pay as she does." }
        Really =
          "They are {asker}'s own words. She walks in her sleep, up and down the pavement, and lets her tenants off one by one, by name, and wishes them good night. Awake, she cannot live without the rent. Asleep, she cannot bear to take it."
        Shown =
          "The weavers see only feet, so their notebook has the speaker's shoes drawn beside each saying. Beside the rent are two bare feet, under the hem of a nightgown."
        Pay = Small }
      { Place = "pawned cheese cellar"
        Title = "The Supper He Owes"
        Asker =
          { Look = "a hill farmer in his one good jacket"
            Pronouns = Pronouns.He }
        Why =
          "The neighbours once dug {asker}'s house out of the snow, and he promised them his best cheese. Then he had to pawn it. After fourteen years he has the money, but the cellar won't return the cheese, and nobody asks him to supper."
        Goal = "Go to {place}, tell {first} that {asker} can pay off his loan, and bring back the cheese."
        End = TroubleEnd.Thing
        Thing = Some("a big round cheese, fourteen years old", ThingAt.Place)
        First =
          { Who =
              { Look = "the cellar keeper, with grass stains on his knees"
                Pronouns = Pronouns.He }
            Wants = "To keep that cheese away from knives for ever. He has never met another so round." }
        Second =
          { Who =
              { Look = "an old neighbour with a fork and three teeth"
                Pronouns = Pronouns.She }
            Wants = "To eat the slice that she was promised when she still had all her teeth." }
        Really =
          "The cheese is a champion. Every spring {first} carries it over the pass to the downhill cheese race, where it runs under another name, and it has won nine times. The prizes come to four times {asker}'s loan. He has heard nothing about it, and he means to have it eaten."
        Shown =
          "The rim of the oldest cheese is polished like a cartwheel, with grass in the cracks. Over its shelf hang nine blue ribbons."
        Pay = Small }
      { Place = "blocked mine tunnel"
        Title = "Half the Miners Won't Dig"
        Asker =
          { Look = "a laundress with chapped hands"
            Pronouns = Pronouns.She }
        Why =
          "The mine pays a widow nothing until her husband has a grave. {asker}'s husband and five others lie behind a rockfall, and the night shift refuses to dig there. For twelve years she has washed the miners' shirts, and slept under the washing line."
        Goal =
          "Go to {place} and get {first}, the night foreman, to agree that his shift will dig with the day shift until the rock is cleared."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the night foreman, with mule hair on his coat"
                Pronouns = Pronouns.He }
            Wants = "To have every stone stay where it is. His father and four brothers drive mules over the pass." }
        Second =
          { Who =
              { Look = "a day miner whose brother is behind the rock"
                Pronouns = Pronouns.She }
            Wants = "To dig until there is no rock left, whoever is the poorer for it." }
        Really =
          "Somebody is digging from the other side. The next valley lost men in the same fall and wants them back. The night shift hears the picks and thinks that it is the dead, and {first} lets them. With the rock gone it is an hour's walk to that valley. By mule it is four days."
        Shown =
          "Through a gap between two stones one can see a light. It falls on a clean shovel and four burning lamps, of a shape that nobody uses here."
        Pay = Unpaid }
      { Place = "flight of locks"
        Title = "The Mile Between Two Gates"
        Asker =
          { Look = "a wine merchant without any wine"
            Pronouns = Pronouns.He }
        Why =
          "A husband keeps the top lock and his wife the bottom one, and they have lived apart for years. Now neither will open a gate until the other one comes. {asker}'s barge is stuck between them, and his crew have started on the barrels."
        Goal =
          "Go to {place} and get {first} or {second} to walk the mile to the other one's door, so that both of them open their gates."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the top lock keeper, in a clean collar"
                Pronouns = Pronouns.He }
            Wants = "To have his wife come up the hill with her trunk, and say that she has lost." }
        Second =
          { Who =
              { Look = "the bottom lock keeper, his wife, with a pipe"
                Pronouns = Pronouns.She }
            Wants = "To have her husband come down the hill with his bag, like a man who pays what he owes." }
        Really =
          "Nineteen years ago they bet on who would be the first to say a kind word. The loser must move in with the winner. The bargees who carry their messages grew tired of the insults, and softened a few on the way. Now each has a kind word from the other, and both have won."
        Shown =
          "In both lock houses the table is laid for two. By the second plate lies a note, and both notes are in one bargee's big handwriting: I MISS YOU."
        Pay = Rich }
      { Place = "ice road"
        Title = "The Road Moved North"
        Asker =
          { Look = "a pike seller who pulls her own sledge"
            Pronouns = Pronouns.She }
        Why =
          "{first} tests the ice on the lake. She calls the old road across rotten, and has moved it a mile north. Now {asker} reaches market when the cooks have gone, and her cats eat the pike. Yet stone sledges still cross the old way."
        Goal =
          "Go to {place}, see for yourselves that the old way bears a sledge, and set the road posts back along it."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "the ice tester, with a drill and a broom"
                Pronouns = Pronouns.She }
            Wants = "To have every sledge kept off the old way, and to hear no questions about the broom." }
        Second =
          { Who =
              { Look = "a sledge driver from the far shore, whistling"
                Pronouns = Pronouns.He }
            Wants = "To have the road put back, and everybody's runners on it, until the old way is nothing but ruts." }
        Really =
          "The old way is the best ice on the lake, and {first} is saving it for the curling match against the far shore. The town has lost for twenty-two years, and the losers cart the winners' firewood all winter, {asker} too. {second} plays for the far shore, and he is ruining the ice on purpose."
        Shown =
          "Part of the old way is swept like a floor. Rings are scratched in the ice at both ends, and round stones with handles stand under a sack."
        Pay = Small }
      { Place = "locked weaving mill"
        Title = "A Coat Made of Curtains"
        Asker =
          { Look = "a tailor whose windows have no curtains"
            Pronouns = Pronouns.He }
        Why =
          "The owner has locked the mill, and his weavers have walked off with the shuttles, which no loom can run without. Each side says that the other stopped work first. {asker} has no cloth left, and his last customer went home in his curtains."
        Goal =
          "Go to {place}, get the key from {first}, the owner, and bring it to {asker}. He will open the gate himself."
        End = TroubleEnd.Thing
        Thing = Some("the iron key of the mill", ThingAt.First)
        First =
          { Who =
              { Look = "the mill owner, with blisters and fluff on his good coat"
                Pronouns = Pronouns.He }
            Wants = "To keep the gate locked and everybody out. He asks each visitor what they know about thread." }
        Second =
          { Who =
              { Look = "the head weaver, knitting very fast"
                Pronouns = Pronouns.She }
            Wants = "To sit at her own loom by the south window again, and never to have to look at an account book." }
        Really =
          "The quarrel began when {first} said that any fool can weave. He shut himself in to prove it, and his first yard took him a month. Now he weaves well, and he is happy for the first time in his life. He would give {second} the whole mill in exchange for her loom."
        Shown =
          "Inside hang seven strips of cloth, the first full of holes, the last nearly perfect. On the one threaded loom lies a shuttle cut from a wooden spoon."
        Pay = Fair }
      { Place = "flood mound"
        Title = "Seven Cows in the Bedroom"
        Asker =
          { Look = "a dairywoman who sells milk at every door"
            Pronouns = Pronouns.She }
        Why =
          "On {place} each farm owns a place where its cows stand when the river floods. {asker} has none, and last time her seven cows stood in her bedroom. She had saved up for one, but the farmer sold it to a dancing teacher."
        Goal =
          "Go to {place} and get {first}, the dancing teacher, to agree to sell the place to {asker} for what she gave for it."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a dancing teacher with a drover's stick"
                Pronouns = Pronouns.She }
            Wants =
              "To keep her patch of grass until all nine farmers have the dance by heart, with {second} at the back of the line." }
        Second =
          { Who =
              { Look = "the biggest farmer on the flats, light on his feet"
                Pronouns = Pronouns.He }
            Wants = "To lead the dance, as his family leads in everything, or else to see the class closed." }
        Really =
          "The mound has room for every cow. Last time herds drowned below it, because nine farmers were fighting on the path over who should go up first. One of them sold his place to {first} and told her what to teach. The dance is the way up that path, each farm in its turn, and the dancers do not know."
        Shown =
          "The dancers never go round in a ring. They come up the path from the fields in one long line, and each holds an empty halter."
        Pay = Small }
      { Place = "dry wharf"
        Title = "Geese That Pay as Ships"
        Asker =
          { Look = "a goose keeper with straw on her shawl"
            Pronouns = Pronouns.She }
        Why =
          "The river moved long ago and left the wharf in a meadow, but an old paper still allows its keeper a landing fee. He charges each of {asker}'s forty geese as a ship, because it floats. She has sold her bed to pay."
        Goal =
          "Go to {place} and bring {asker} the old paper, so that she can have the fee struck out at the town hall."
        End = TroubleEnd.Thing
        Thing = Some("an old paper with a ship on its seal", ThingAt.First)
        First =
          { Who =
              { Look = "the wharf keeper, in a harbour master's cap"
                Pronouns = Pronouns.He }
            Wants =
              "To keep the paper, and to take the few fees that are still wanting. He asks who is good with a spade." }
        Second =
          { Who =
              { Look = "a cowherd who has learned to read"
                Pronouns = Pronouns.She }
            Wants = "To have the keeper's chest opened, and every penny given back to the people who paid it." }
        Really =
          "The paper allows the fee for one purpose: to bring the river back. Six keepers have saved every penny, and told nobody, because people would laugh. Now the chest can very nearly pay the diggers. The town would have ships again, and the water would run straight over the only grass that {asker}'s geese have."
        Shown =
          "The crane is greased and the mooring posts are newly tarred. Two lines of pegs, a river's width apart, run from the wharf to the water."
        Pay = Small }
      { Place = "timber raft landing"
        Title = "The Hut on the Raft"
        Asker =
          { Look = "a joiner whose house has no roof"
            Pronouns = Pronouns.She }
        Why =
          "Pilots bring rafts of pine down the river, sell them for timber and walk home. {asker} has paid for the longest raft to roof her house, and her family sleeps under a sail. But its pilot still lives aboard in his hut, and forbids sawing."
        Goal =
          "Go to {place}, get {first}, the pilot, and his hut off the raft, and see the saw go into the first pine."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a raft pilot of seventy, quick on his feet"
                Pronouns = Pronouns.He }
            Wants = "To stay aboard for as long as {second} is on the bank, and to stay out of reach of his arm." }
        Second =
          { Who =
              { Look = "a retired judge with his trousers rolled up"
                Pronouns = Pronouns.He }
            Wants = "To lay one hand on {first} before his knees give out. He is not angry with him at all." }
        Really =
          "They are playing tag. Eleven children began the game sixty years ago, and by its rules a hut that floats is safe ground. These two are the last ones left. The judge has never caught {first}, and {first} is afraid that once he does, he will have no reason to come any more."
        Shown =
          "A chalk line crosses the gangplank. The judge stands with his toes on it and one arm stretched out, and the pilot eats fried onions one inch beyond his fingers."
        Pay = Fair }
      { Place = "shearing barn"
        Title = "Eleven Idle Shearers"
        Asker =
          { Look = "a wool merchant with ink on her cuffs"
            Pronouns = Pronouns.She }
        Why =
          "{first} is the fastest shearer at {place}, but gets a beginner's rate, a third of the others' pay. They will not touch a sheep until the farmer explains it, and he refuses. {asker} has no wool, and pays six spinners to play cards."
        Goal =
          "Go to {place} and get the farmer to put {first} on the full rate, so that the shearers pick up their blades again."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the fastest shearer, in a very good new hat"
                Pronouns = Pronouns.She }
            Wants = "To stay on the beginners' rate, and to have everybody stop being so kind to her." }
        Second =
          { Who =
              { Look = "the oldest shearer, who leads the other ten"
                Pronouns = Pronouns.He }
            Wants =
              "To see her on the full rate like the rest of them. He has gone without a week's pay for her sake, and he is proud of it." }
        Really =
          "{first} asked for the beginners' rate. It is small, but the beginner also keeps the sweepings off the floor, and hatters have begun to buy them for felt. She earns three times what {second} does. The farmer gave her his word to say nothing, because there are eleven others and only one floor."
        Shown =
          "The barn floor is swept as clean as a plate. Behind her stool stand six fat sacks of wool scraps, tied with a hatter's ribbon."
        Pay = Rich }
      { Place = "brick field"
        Title = "One Rude Brick"
        Asker =
          { Look = "a master builder with two small boys and no house"
            Pronouns = Pronouns.She }
        Why =
          "One brick in each load from {place} has a rude rhyme about the owner stamped on it. {asker} built one into the new courthouse. Until the judge has that stamp, he will not pay her, and she and her boys sleep in the cells."
        Goal = "Go to {place}, find the stamp with the rhyme on it, and bring it to {asker} for the judge."
        End = TroubleEnd.Thing
        Thing = Some("a wooden brick stamp with a rude rhyme on it", ThingAt.First)
        First =
          { Who =
              { Look = "the owner of the brick field, a square red man"
                Pronouns = Pronouns.He }
            Wants = "To be laughed at in peace. He offers free bricks to anybody who will stop looking for the stamp." }
        Second =
          { Who =
              { Look = "his cousin, who reads every brick before it is loaded"
                Pronouns = Pronouns.She }
            Wants = "To see one load go out with no rhyme in it. She has brought a stool, and she can wait." }
        Really =
          "{first} stamps the rhyme himself, at night. His grandfather got the field as a gift from a brother who thought him vain, and the deed says that one brick in each load must carry the rhyme. The first load without it gives the field back to the brother's family, which is {second}."
        Shown =
          "Over his desk, stamp and field deed share a nail. Both say: THIS BRICK IS SQUARE, AND THICK, AND RED. SO IS THE BRICK FIELD OWNER'S HEAD."
        Pay = Fair }
      { Place = "water sharing house"
        Title = "A Smaller Hole"
        Asker =
          { Look = "a coppersmith with nothing to hammer"
            Pronouns = Pronouns.He }
        Why =
          "Four farms share a stream, and each has it until a copper bowl with a hole in it sinks. Each farmer has asked {asker} in private to make the hole smaller. He refused, and now nobody brings him a pan to mend."
        Goal =
          "Go to {place} and get the four farmers to agree, aloud and together, that the hole stays as it is and that {asker} was right to refuse."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the old keeper of the bowl, as hoarse as a crow"
                Pronouns = Pronouns.She }
            Wants = "To say her last word, give somebody else the chair by the tub, and go to bed early." }
        Second =
          { Who =
              { Look = "a big farmer with an old scar across his forehead"
                Pronouns = Pronouns.He }
            Wants =
              "To have {first}, and nobody but {first}, in that chair for ever, and the bowl afloat for twice as long." }
        Really =
          "It is not about water. {first} tells a story while the bowl floats, and stops when it sinks. She began it six years ago, when the four still settled their turns with spades, and nobody has been hit since. Now she has run out. Everybody in the story is dead except the horse."
        Shown =
          "Four milking stools stand by the tub, worn shiny. All four are turned away from the bowl and towards the keeper's chair."
        Pay = Small }
      { Place = "white clay diggings"
        Title = "Every Barrel by Hand"
        Asker =
          { Look = "a cider maker, bent like a hook"
            Pronouns = Pronouns.He }
        Why =
          "So much white clay has been dug from under the high road that no loaded cart may cross. {asker} must unload every barrel, roll it over by hand and load it again. His back has gone, and half his cider."
        Goal =
          "Go to {place} and see the hollow under the road filled with stones, from floor to roof, so that the road mender lets loaded carts over again."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "the young owner of the diggings, white to the eyelashes"
                Pronouns = Pronouns.She }
            Wants = "To let no stones in until she has cut the last of the white clay, and to marry her wheelwright." }
        Second =
          { Who =
              { Look = "the road mender, with a lantern and a worried moustache"
                Pronouns = Pronouns.He }
            Wants = "To have nothing more cut, and to talk her out of the wheelwright. He has tried it every week." }
        Really =
          "Her father left the road standing on four pillars of white clay, one for each daughter's dowry. Three daughters are married, and their pillars are dinner plates. {first} is the youngest, and the last pillar is all her share. Nobody told her sisters to stay single for the sake of a road."
        Shown =
          "Under the road stands one thick white pillar, among three white stumps. On each stump lies a dried bridal wreath."
        Pay = Fair }
      { Place = "truffle wood"
        Title = "Three Best Trees"
        Asker =
          { Look = "a cheese seller with a pig on a lead"
            Pronouns = Pronouns.She }
        Why =
          "{first}, {asker}'s father, is the best truffle hunter in the district. He told her in private which oak is best, and she put her savings into a truffle pig. He told each of her sisters a different oak. The pig sleeps in her bed."
        Goal = "Go to {place}, learn from {first} which oak is truly the best, and come and tell {asker}."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "an old truffle hunter, a great talker with clean fingernails"
                Pronouns = Pronouns.He }
            Wants = "To be the best truffle hunter in the district until he dies, and to have no pig brought near him." }
        Second =
          { Who =
              { Look = "his neighbour, with black fingernails and three words a day"
                Pronouns = Pronouns.She }
            Wants = "To have one of his daughters sent over to her, now that he is too old to walk to market." }
        Really =
          "{first} has never found a truffle in his life. {second} finds them all, and cannot bear to talk to people. So for forty years he has sold them, told the stories and halved the money with her. She would gladly take {asker} in his place. He named three oaks because he does not know one."
        Shown =
          "His famous truffle spade still has the shop's blue paint on its blade. On a stump between the two huts lie fresh truffles and two equal heaps of coins."
        Pay = Unpaid }
      { Place = "slipped village"
        Title = "Rent at a Slant"
        Asker =
          { Look = "a turnip farmer who has to buy his turnips"
            Pronouns = Pronouns.He }
        Why =
          "In the rains a village slid down the hill onto {asker}'s only field. The villagers cannot tell whether they now owe rent to him or to their old landlord, so {first}, the innkeeper, keeps it in a box. {asker} has neither rent nor turnips."
        Goal = "Go to {place}, get {first} to hand over the box of rent, and bring it to {asker}."
        End = TroubleEnd.Thing
        Thing = Some("a box with a year's rent for the whole village", ThingAt.First)
        First =
          { Who =
              { Look = "an innkeeper with one short leg to every table"
                Pronouns = Pronouns.He }
            Wants = "To pay somebody, dig a deep drain above the houses, and pour a level glass of beer." }
        Second =
          { Who =
              { Look = "a washerwoman who empties her tubs uphill"
                Pronouns = Pronouns.She }
            Wants = "To pay nobody, sign nothing, and break the spade of anybody who digs a drain." }
        Really =
          "The village is still sliding, a yard or so a month, and {second} keeps the ground wet to help it along. At the foot of the hill is common land, where nobody pays rent. Once the village is there, {asker} has his field back and no tenants. A drain would stop it where it is."
        Shown =
          "Pegs run down the grass, each with a month on it. The lowest house has passed five. By the last, on the common, somebody has already planted cabbages."
        Pay = Fair }
      { Place = "abandoned paint works"
        Title = "Green Sheets"
        Asker =
          { Look = "a laundress with green fingertips"
            Pronouns = Pronouns.She }
        Why =
          "The paint works closed thirty years ago, because its green gave people headaches. But green dust still blows off its walls and over {asker}'s washing line. She hangs sheets out white and takes them in green, and the inn now sends its washing elsewhere."
        Goal =
          "Go to {place} and see the walls scrubbed down to bare brick, so that no green is left to blow over {asker}'s sheets."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a wallpaper hanger with a belt full of jars"
                Pronouns = Pronouns.She }
            Wants = "To leave the walls as green as they are, and come back for another jar whenever she needs one." }
        Second =
          { Who =
              { Look = "the last of the paint makers, with a bucket and a stiff brush"
                Pronouns = Pronouns.He }
            Wants = "To scrub off every speck of the green he made, with his own hands, and then sleep well." }
        Really =
          "The green on the walls is no longer paint. It is a mould that eats the poison in the paint, and it grows nowhere else. {first} dusts it over bedroom walls that are still green, and in a year they are clean. She calls it a powder, because nobody would pay for mould."
        Shown =
          "On a bench lies a shutter in the old green paint. A handful of the dust has sprouted on it like moss, and under the moss the wood is bare."
        Pay = Small }
      { Place = "beast healer's room"
        Title = "The Ring in the Pig"
        Asker =
          { Look = "a cooper with straw in his hair"
            Pronouns = Pronouns.He }
        Why =
          "{asker} and his neighbour share a pig, and a wedding ring has come out of it. Both their wives still wear their own. {asker}'s wife wants to know what other woman has been at the pig trough. Until then he sleeps in a barrel."
        Goal =
          "Go to {place}, where the ring is kept. Find the woman it belongs to, and see it back on her finger, so that {asker} can show his wife."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the beast healer, with a sleeping goose under one arm"
                Pronouns = Pronouns.She }
            Wants = "To keep the ring on her shelf, where she can see it, and not let {second} touch it." }
        Second =
          { Who =
              { Look = "a hedge layer in a new coat, with earth on his knees"
                Pronouns = Pronouns.He }
            Wants = "To bury the ring good and deep, and then go and order a wedding cake." }
        Really =
          "It is {first}'s own ring. Where she and {second} grew up, a couple who part bury their two rings under one tree, and if the rings come up, they are married again. The pig was digging for truffles. {second} has promised to marry somebody else, and {first} finds that she is not sorry."
        Shown =
          "The ring on the shelf trails a muddy ribbon with a chewed end. The rest of the ribbon hangs out of the hedge layer's pocket, tied to a bigger ring."
        Pay = Small }
      { Place = "moor pony pound"
        Title = "The Gate off Its Hinges"
        Asker =
          { Look = "a pedlar with a saddle on her own back"
            Pronouns = Pronouns.She }
        Why =
          "If you catch an unmarked pony on the moor, he is yours once he has stood a whole day in the pound. {asker} has caught one stallion twice, and both nights somebody lifted the gate off. She sold her bed to buy his saddle."
        Goal =
          "The stallion is in {place} again. Go and keep the gate on until his day is done, have {asker}'s mark cut into his tail, and lead him home to her."
        End = TroubleEnd.Thing
        Thing = Some("an unmarked moor stallion", ThingAt.Place)
        First =
          { Who =
              { Look = "the pound keeper, who smells of cough sweets"
                Pronouns = Pronouns.She }
            Wants = "To have the stallion out on the moor again, and never in the same yard as her own mares." }
        Second =
          { Who =
              { Look = "a pony breeder who counts under his breath"
                Pronouns = Pronouns.He }
            Wants =
              "To have the stallion there when the foals are sorted. He is eleven foals short, and he thinks that the horse knows why." }
        Really =
          "Foals will run to aniseed. When a breeder who sells to the mines brings his foals in, {first} rubs it on her own mares, and so the foals are hers and never go underground. But the stallion loves aniseed too. By daylight, in front of everybody, he licks her mares from end to end."
        Shown =
          "Behind the trough is a pot of treacle that smells of aniseed, with a brush in it. The stallion is licking a brown mare, and three foals push in too."
        Pay = Small }
      { Place = "chair leg workshop"
        Title = "Forty Chairs, No Legs"
        Asker =
          { Look = "a chair maker who eats his dinner on the floor"
            Pronouns = Pronouns.He }
        Why =
          "{asker} makes the seats and backs of chairs, and has to buy the legs. The best are turned by {first}, out in the woods. But {second}, who carries them to market by mule, sells him none, and forty chairs lie flat in his shop."
        Goal = "Go to {place}, buy a hundred and sixty chair legs from {first} himself, and bring them to {asker}."
        End = TroubleEnd.Thing
        Thing = Some("a hundred and sixty turned chair legs", ThingAt.First)
        First =
          { Who =
              { Look = "a wood turner with shavings in his beard"
                Pronouns = Pronouns.He }
            Wants =
              "To sell his legs to {asker}, and have one of the chairs to sit on. He has never yet seen a chair with his legs under it." }
        Second =
          { Who =
              { Look = "a mule driver in a very good hat"
                Pronouns = Pronouns.She }
            Wants = "To take every leg where she has always taken it, and to keep the turner happy in his wood." }
        Really =
          "No leg from this hut has ever been in a chair. {second} sells them to the quarrymen over the hill as skittles, for three times what a chair maker can pay, and gives {first} his full share. He is so proud that for nine years she has described to him the judges who sit on his chairs."
        Shown =
          "Out of the driver's saddlebag sticks a chair leg, painted white with a red neck, and dented all over. Under it is a wooden ball as big as a head."
        Pay = Fair }
      { Place = "forest glassworks"
        Title = "Coal in the Best Bedroom"
        Asker =
          { Look = "an innkeeper with coal dust on his apron"
            Pronouns = Pronouns.He }
        Why =
          "The glassworks burns all the trees in reach, then moves its furnace on. The wood behind {asker}'s inn is next, and guests come for its nightingales. He has bought sixty sacks of coal for it to burn instead, and they fill his best bedroom."
        Goal =
          "Go to {place}, get {first}, the glass master, to change from wood to {asker}'s coal, and see the furnace burning it."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "the glass master, whose bed stands under a tree"
                Pronouns = Pronouns.She }
            Wants = "To say yes to the coal and build a house with a floor. She has moved nineteen times." }
        Second =
          { Who =
              { Look = "the stoker, with beetles pinned to his hat"
                Pronouns = Pronouns.He }
            Wants =
              "To go on burning wood, straight through the trees behind the inn. He will not put one lump of coal on his fire." }
        Really =
          "A beetle is killing the forest from tree to tree. {second} picks the wood, and he cuts the trees that have it, so the furnace has been eating the beetle for nineteen moves. With coal, the whole forest will go. {first} thinks that he only wants to keep his job. The beetle is already behind the inn."
        Shown =
          "The bark has dropped off the logs by the furnace. The wood is covered in tunnels as fine as lace, with a fat beetle at the end of each."
        Pay = Rich }
      { Place = "honey tree wood"
        Title = "The Bear That Shuts Doors"
        Asker =
          { Look = "a gingerbread baker with nothing on her shelves"
            Pronouns = Pronouns.She }
        Why =
          "In the honey wood, bees live in hollow pines behind little doors, and each pine has an owner. {asker} has one, for her gingerbread. But a bear opens the door at night, eats the honey and latches it again. This year she got one spoonful."
        Goal =
          "Go to {place} and rid it of the bear, until {first}, the tree keeper, gives his word that there is no bear in the wood."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "the tree keeper, with a ladder on his shoulder"
                Pronouns = Pronouns.He }
            Wants = "To keep the bear. The owners have not had one quarrel since it came." }
        Second =
          { Who =
              { Look = "a tree owner with a badly stung nose"
                Pronouns = Pronouns.She }
            Wants = "To be done with the bear, put all the honey in one barrel, and share it out among the nine owners." }
        Really =
          "There is no bear. Eight of the nine owners rob one another's trees at night. Each thinks that he is the only thief, and each has begged {first} to blame a bear. What they lose from one tree they take from the next, so nobody goes short but {asker}, who is the ninth, and honest."
        Shown =
          "Eight pairs of clogs are drying in the keeper's hut. Bear's paws are carved on the soles, and no two pairs are the same size."
        Pay = Fair } ]
