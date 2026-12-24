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
        Pay = Fair } ]
