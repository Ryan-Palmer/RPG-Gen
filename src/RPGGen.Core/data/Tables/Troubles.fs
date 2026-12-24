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
          "The houses at {place} are shared out again by lot every seven years, and nobody may move in until everybody has moved out. {asker} has drawn a good one. One old couple will not leave, so she and the baby still live over a stable."
        Goal =
          "Go to {place} and get {first} and {second} to carry their bed out of the end house, so that the lots can be taken up."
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
          "Both lines are true, and both are false. The river under the sand has two beds and changes from one to the other every week, so each line is safe while the other drowns people. Each of the two has told the other so, and each calls it a lie."
        Shown =
          "Two slates hang on the tide post, his and hers. The days that he has marked safe are the very days that she has crossed out."
        Pay = Fair }
      { Place = "swallow hole"
        Title = "The Bath That Healed"
        Asker =
          { Look = "a retired glove maker with healed hands"
            Pronouns = Pronouns.She }
        Why =
          "The baths at the inn cured {asker}'s hands after twenty raw years, and she sold her house to live beside them. Now people laugh that it is only brook water, and the innkeeper talks of filling in the bath."
        Goal =
          "Go to {place}, where the brook goes underground, and find out what is in that water that heals. Then come and tell {asker}."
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
            Wants = "To go on until the account is closed, which is two winters off." }
        Really =
          "{second} carved buttons for {asker}'s father for nineteen years, and was turned out with nothing. Every Sunday she lets herself into the shop with her old key and takes one week's wages in buttons, never one more. She did not know about the apprentice."
        Shown =
          "On her wall are nineteen rows of chalk strokes, a stroke a week, and more than half have a button drawn through them."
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
            Wants = "To put the thing down for good. He has been paid to carry it five times, and to say nothing." }
        Second =
          { Who =
              { Look = "a woman of ninety in excellent boots"
                Pronouns = Pronouns.She }
            Wants = "To go once more, by the flat way through the barley." }
        Really =
          "The coffin is {second}'s, and she was walking behind it. She is practising her funeral, because she has been to four hundred and never saw one done properly. If {first} swears, the flat way is closed, and on the day itself they must carry her over the hill."
        Shown = "In the bearers' shed stands the coffin, with a list pinned to it of who is to weep, and where."
        Pay = Small }
      { Place = "underwater crawl"
        Title = "The Hall Under the Hill"
        Asker =
          { Look = "a bargeman who dives for lost anchors"
            Pronouns = Pronouns.He }
        Why =
          "{first} is his sister, and she has found a dry hall under the hill, on the far side of the water. She has taken a lamp seller there, and she will not take {asker}. They have not eaten at one table since."
        Goal = "Go to {place} and talk to {first}, until she agrees to take {asker} through the water with her."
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
          "The house was left to Biscuit, a spaniel, and after him to whoever fed him. {asker}'s mother cooked his dinners for eleven years. Then the old man died, and {second} took the dog in and fed him until the end."
        Shown =
          "On the shop wall hangs a portrait of a fat spaniel, and the frame says: BISCUIT, OF THIS TOWN, HOUSEHOLDER."
        Pay = Small }
      { Place = "castle for sale"
        Title = "Sixty-One Steps"
        Asker =
          { Look = "a farmer with hens in her kitchen"
            Pronouns = Pronouns.She }
        Why =
          "{asker} spent the money for a new barn roof on a castle staircase, sixty-one steps of good stone. She has the receipt, two letters that say \"soon\", and no steps. The hens have moved in with her."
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
            Wants =
              "To see the steps carted off as they lie, right side up, and no questions about the other staircase." }
        Really =
          "The steps are gravestones. Some lord had them out of the old burying ground two hundred years ago and laid them with the writing down. Half the names on them are names that people in the town still have, and {asker}'s is one."
        Shown = "One step lies turned over in the grass. It says: HERE LIES ANN OF THE MILL. SHE WAS RIGHT."
        Pay = Fair }
      { Place = "midstream island"
        Title = "The Boxer's New House"
        Asker =
          { Look = "a carter who pulls her own cart"
            Pronouns = Pronouns.She }
        Why =
          "{asker} always bets on {first}, the best boxer on the river island. Now {first} thinks only of the house that he is building, and has lost four fights running to the ferryman's son. {asker}'s mule went on the fourth."
        Goal =
          "Go to {place} and get {first} to give his word that he will fight the ferryman's son once more, and stay on his feet. {asker} will bet her cart on it and win back the mule."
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
          "The law of neither bank reaches the island. Its one rule is an old joke, that the winner takes the purse and the loser keeps the ground he falls on. Nobody ever claimed any until {first}, who has lived in other people's back rooms for thirty years. He has fallen in a neat square, and still needs a floor."
        Shown =
          "Each wall of the new house is exactly as long as the boxer, and has a board on it that says which round he fell in."
        Pay = Small }
      { Place = "log raft camp"
        Title = "Boots on the Pine"
        Asker =
          { Look = "a bootmaker with a shop full of boots"
            Pronouns = Pronouns.He }
        Why =
          "When a raftsman drowns, his boots are nailed to a pine above the rapids. One pair there has {asker}'s mark on the soles, and no raftsman will buy from him now. Yet their owner is alive, and has just sold {asker} a hat."
        Goal =
          "Go to {place}, have that pair of boots taken down from the pine, and bring them to {asker} to stand in his window."
        End = TroubleEnd.Thing
        Thing = Some("a pair of raftsman's boots, nailed up by the soles", ThingAt.Place)
        First =
          { Who =
              { Look = "the head of the raft crew, with a claw hammer"
                Pronouns = Pronouns.She }
            Wants = "To pull the boots down. That pine is for the drowned, and the owner of these is selling hats." }
        Second =
          { Who =
              { Look = "the camp cook, who has hidden the only ladder"
                Pronouns = Pronouns.He }
            Wants = "To keep the boots on the pine, though he will not say why, and goes red when he is asked." }
        Really =
          "The hat seller sold those boots to a new hand on the night he left, and said goodbye to nobody. The new hand drowned in them next day. {second} gave him his only breakfast, forgot to ask his name, and is ashamed to say so. The boots are all the grave that the man has."
        Shown =
          "In the cook's tent hang twelve tin mugs, each with a name scratched on it. The thirteenth is the best polished, and it says NEW MAN."
        Pay = Fair }
      { Place = "saffron field"
        Title = "Two Hundred Returned Buns"
        Asker =
          { Look = "a spice seller eating a stale bun"
            Pronouns = Pronouns.She }
        Why =
          "{asker} bought a jar of saffron from a picker at a saffron farm, with the farm's seal on it. It was dyed marigold. Two hundred wedding buns were sent back, she had to pay for them all, and she is still eating them."
        Goal = "Take the jar of marigold back to {place}, and bring {asker} a jar of true saffron in its place."
        End = TroubleEnd.Thing
        Thing = Some("a jar of dyed marigold with the farm's seal on it", ThingAt.Party)
        First =
          { Who =
              { Look = "the eldest of three cousins, with the farm's seal round her neck"
                Pronouns = Pronouns.She }
            Wants = "To give a true jar to whoever tells her the name of the person who sold the false one." }
        Second =
          { Who =
              { Look = "a saffron picker with purple fingers"
                Pronouns = Pronouns.He }
            Wants = "To pay {asker} back himself, a little every week, and have no name spoken." }
        Really =
          "The jar was made to be stolen. Saffron goes missing here every autumn, so each of three cousins stands a jar of marigold by the door, under the true seal, and waits for somebody to complain of it. {second} took this one. {asker} paid him half the price, and did not ask why it was cheap."
        Shown =
          "By the farm door stand two sealed jars, and a ring in the dust where a third was. Painted under each, and under {asker}'s, is: FOR THE THIEF."
        Pay = Fair }
      { Place = "blown field"
        Title = "The Field Over the Hedge"
        Asker =
          { Look = "the farmer from West Farm, in very clean boots"
            Pronouns = Pronouns.He }
        Why =
          "One night the wind took the soil off {asker}'s best field and piled it over {first}'s hedge, as high as the gate. {first} has sown beans in it and will not give it back. {asker} has nine acres of stones, and no ox."
        Goal =
          "Go to {place} and see the soil carted home over the hedge, until the gate opens again and {asker} has a field to plough."
        End = TroubleEnd.Place
        Thing = None
        First =
          { Who =
              { Look = "a bean farmer who has waited years for good soil"
                Pronouns = Pronouns.She }
            Wants = "To keep the soil and pick her beans, and let West Farm see how it likes stones." }
        Second =
          { Who =
              { Look = "her old father, with a spade as worn as a spoon"
                Pronouns = Pronouns.He }
            Wants = "To dig the gate free and send the soil home, because he knows what it is to plough stones." }
        Really =
          "When {second} was a boy, the wind blew the other way. The same soil came off this farm and landed on West Farm, where {asker}'s grandfather sowed beans in it, went to law, and won. What the wind brings, beans may keep. Nobody ever told {asker} how his best field came to be so deep."
        Shown =
          "The old gatepost is half dug out of the bank. Cut into it is: WHAT THE WIND BRINGS, BEANS KEEP. JUDGED IN FAVOUR OF WEST FARM."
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
            Wants = "To take him to live where it never snows. She says that he is the unluckiest man alive." }
        Really =
          "{first} has never once been caught by the snow. He is thin enough to crawl into a drift, so he goes in to whoever is buried, and sits and talks with them until the shovels come. Those five keep his secret, because his wife would stop him. If he digs, nobody goes in."
        Shown =
          "On the slate of people dug out, his name comes second every time, and each time he came out of somebody else's house."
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
          "Two rods lean on the burnt wall, and each is stamped ONE ROD. The black one from the ashes is a third shorter than the new one."
        Pay = Rich }
      { Place = "mule ledge"
        Title = "Sacks of Straw"
        Asker =
          { Look = "a salt carrier with a hoarse voice"
            Pronouns = Pronouns.He }
        Why =
          "On the cliff road an unloaded mule must wait for a loaded one. Some drivers now load empty mules with straw. Every evening {asker} comes home unloaded, and stands an hour at the roadside while straw goes by. The dog gets his supper."
        Goal =
          "Go to {place} and get {first}, who speaks for the drivers, to promise that no mule will go out loaded with straw again."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a mule driver with sugar in every pocket"
                Pronouns = Pronouns.He }
            Wants = "To keep the straw going up and down, and be called a cheat sooner than explain." }
        Second =
          { Who =
              { Look = "a road mender, lying flat to look under the edge"
                Pronouns = Pronouns.She }
            Wants = "To have every needless hoof kept off the ledge, because the outer side is cracking." }
        Really =
          "There is only one straw mule, and she is very slow. Mabel has walked the ledge for twenty-nine years. She is too weak for salt now, and without a load she will not eat, so the drivers take turns to walk her. The stable's owner sells any mule that is past work, so they say nothing."
        Shown =
          "Inside the stable door hangs a list of who walks with Mabel on which day. Under it is chalked: STRAW ONLY. DO NOT LET HER SEE."
        Pay = Small }
      { Place = "fasting caves"
        Title = "Half a Stone Heavier"
        Asker =
          { Look = "a seamstress in a much patched shawl"
            Pronouns = Pronouns.She }
        Why =
          "A new guild master must fast for twenty days, and a rich one paid {second}, {asker}'s husband, to do it for him. The cave warden's scales say that he gained half a stone. So he gets no paper, no pay, and no rent money."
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
          "The scales are right, and he never cheated. One bowl of broth a day is more than {second} eats at home. For two years he has come in at night and said that he had supper at work, so that there would be enough for {asker}."
        Shown =
          "Outside each cave a slate names the dish that is missed most. The others say goose and plum cake. His says: NONE. THERE IS SUPPER HERE EVERY DAY."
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
          "Where plaster has dropped off the back wall, an iron hoop as broad as a hand runs across a crack. It is stamped: THE BAND. ONE TURN A YEAR."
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
            Wants = "To have the snake left alone among the bats, where she eats well and nobody asks whose she is." }
        Really =
          "She is a show snake. {second} toured the fairs with her for fifteen years, and when he grew too old he let her go where there was food. She still climbs any ladder she sees, lies along it, and waits for applause. If somebody claps, she comes down and puts her head in their lap."
        Shown =
          "In the ladder hand's hut hangs an old show bill, with a snake along a ladder and a man in spangles. It says: PLEASE CLAP, OR SHE WILL STAY THERE."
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
          "That sack holds the only seed corn in the village. In the hungry winter every other family crept up, ate its own seed, and filled its sack with sawdust. Each of them believes that it was the only one. The people who went away went because they would not eat theirs."
        Shown =
          "Under every sack but one lies a pinch of sawdust. The only mouse in the loft is sitting on the beam above that one."
        Pay = Unpaid } ]
