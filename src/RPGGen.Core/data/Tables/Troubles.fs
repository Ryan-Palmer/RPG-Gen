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
        Thing = Some("a bundle of letters in green ink", ThingAt.Place)
        First =
          { Who =
              { Look = "the wall sweeper"
                Pronouns = Pronouns.He }
            Wants =
              "To let nobody take a letter out of the wall. He has read them all, and thinks that these are the best in it." }
        Second =
          { Who =
              { Look = "a letter writer with a folding desk"
                Pronouns = Pronouns.She }
            Wants = "To have the letters left where they are, and to know if {asker} ever asks who wrote them." }
        Really =
          "{second} writes them. She loved {asker} thirty years ago and never said so. She found that she could tell a dead man everything, so she decided that he was one."
        Shown = "The price list on her folding desk is written in the same green ink."
        Pay = Small }
      { Place = "cliff edge row"
        Title = "The Couple Who Won't Move"
        Asker =
          { Look = "a young bricklayer with a baby on her arm"
            Pronouns = Pronouns.She }
        Why =
          "The houses at {place} are shared out by lot, and nobody may move until everybody does. {asker} has drawn a safe house at last, but one couple will not leave the edge, so her child sleeps two doors from the drop."
        Goal =
          "Go to {place} and get {first} and {second} to carry their bed out of the end house, so that the whole row can move."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "an old net mender in the end house"
                Pronouns = Pronouns.He }
            Wants = "To stay in the end house and be thought stubborn, for as long as his back holds out." }
        Second =
          { Who =
              { Look = "his wife, who gardens on what is left"
                Pronouns = Pronouns.She }
            Wants = "To tell the neighbours, and to have some help with the bricks." }
        Really =
          "The two of them are holding up the cliff. Every night they go down through their kitchen floor and brick up what the sea has opened. Whoever moves in after them would have to do it too, and the bricks come out of the town's sea wall."
        Shown = "The kitchen mat is wet, and under it is a hatch with a barrow standing on the steps."
        Pay = Small }
      { Place = "hay cliff"
        Title = "The Eleven-Year Rope"
        Asker =
          { Look = "a rope maker with burnt palms"
            Pronouns = Pronouns.He }
        Why =
          "{first} is seventy and mows the highest ledge on a rope that {asker} sold her eleven years ago. He has sent her a new one three times and had it back. If the old one breaks, it was his rope."
        Goal = "Take the new rope to {first} at {place}, and bring {asker} the old one, so that he can burn it."
        End = TroubleEnd.Thing
        Thing = Some("a new rope with a red thread in it", ThingAt.Party)
        First =
          { Who =
              { Look = "a woman of seventy who owns the best ledge"
                Pronouns = Pronouns.She }
            Wants = "To keep everybody from looking closely at whoever is on the end of her rope." }
        Second =
          { Who =
              { Look = "a goatherd of nineteen with grass in his hair"
                Pronouns = Pronouns.He }
            Wants = "To mow the ledge under his own name, and to be seen doing it by one of the neighbours' daughters." }
        Really =
          "{first} has not been over the edge for four years. {second} mows in her coat and hat while she sits behind a rock and shouts at herself. A ledge goes back to the village when its owner stops mowing, and his goats winter on that hay."
        Shown = "The figure on the ledge wears her coat, and boots three sizes bigger than hers."
        Pay = Fair }
      { Place = "cockle sands"
        Title = "Two Lines of Branches"
        Asker =
          { Look = "a donkey driver with one donkey left"
            Pronouns = Pronouns.She }
        Why =
          "Two lines of branches now mark the way over the sands. {asker} followed one of them and lost a good donkey and a month's cockles up to the ears."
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
            Wants = "To keep her line standing without having to say why." }
        Really =
          "The guide's line is the wrong one. The sands moved in the spring, and he did not see it, because he can hardly see at all. {second} sets the new line at night, and has told nobody, since he taught her every step of the old one."
        Shown = "He says good morning to a post, and counts his steps under his breath."
        Pay = Fair }
      { Place = "swallow hole"
        Title = "What the Bath Is Made Of"
        Asker =
          { Look = "a retired glove maker with healed hands"
            Pronouns = Pronouns.She }
        Why =
          "The baths at the inn cured the skin of {asker}'s hands after twenty raw years, and she sold her house to live beside them. Now people laugh that it is only brook water, and the innkeeper talks of filling in the bath."
        Goal =
          "Go to {place}, where the brook goes underground, and find out what is in that water that heals. Then come and tell {asker}."
        End = TroubleEnd.Answer
        Thing = None
        First =
          { Who =
              { Look = "a shepherd with very clean sheep"
                Pronouns = Pronouns.He }
            Wants = "To go on using the brook, and for nobody at the inn to hear what for." }
        Second =
          { Who =
              { Look = "a schoolteacher with a basket of painted corks"
                Pronouns = Pronouns.She }
            Wants = "To publish where the brook comes out, with a map and her name on it." }
        Really =
          "It is sheep dip. {first} washes four hundred sheep in the brook against the itch, and what cures a sheep cures a glove maker. The guests have been paying to lie in it for six years."
        Shown = "Behind the hedge upstream is a long trough, stained yellow, that smells exactly like the inn."
        Pay = Small }
      { Place = "almshouse row"
        Title = "Rent in Buttons"
        Asker =
          { Look = "a button maker with a face like thunder"
            Pronouns = Pronouns.He }
        Why =
          "Three gross of {asker}'s best horn buttons have gone, a pocketful at a time. He has turned off his apprentice for it. Now he hears that a woman at {place} pays her rent in buttons."
        Goal = "Go to {place} and bring {asker} back his jar of horn buttons."
        End = TroubleEnd.Thing
        Thing = Some("a big jar of horn buttons", ThingAt.First)
        First =
          { Who =
              { Look = "the almshouse warden, a careful man"
                Pronouns = Pronouns.He }
            Wants = "To keep every button in the jar, counted, with a receipt for each." }
        Second =
          { Who =
              { Look = "the founder's sister, in darned silk"
                Pronouns = Pronouns.She }
            Wants = "To be asked no questions about buttons, and to die owing nobody anything." }
        Really =
          "The buttons keep eleven old people housed. By the founder's deed, the row can be sold on the day that nobody in it pays rent. The others have nothing, so {second} pays for all, in the only thing she could get. Nobody but the warden knows."
        Shown = "Over the warden's desk hangs the deed, with one line underscored and a button sewn beside it."
        Pay = Fair }
      { Place = "coffin road"
        Title = "The Empty Coffin"
        Asker =
          { Look = "a hill farmer with trampled barley"
            Pronouns = Pronouns.She }
        Why =
          "Any path that a coffin takes is free to all for ever. {asker}'s neighbours carried one straight through her barley, and she saw with her own eyes that it was empty. Now forty cows a day go that way."
        Goal =
          "Go to {place} and get {first}, who carried it, to swear before the constable that there was nobody dead in that coffin."
        End = TroubleEnd.Person
        Thing = None
        First =
          { Who =
              { Look = "a coffin bearer with one low shoulder"
                Pronouns = Pronouns.He }
            Wants = "To swear to nothing. A bearer who talks about what he has carried does not carry again." }
        Second =
          { Who =
              { Look = "the path warden, new to the work and pale for it"
                Pronouns = Pronouns.He }
            Wants = "To stay dead." }
        Really =
          "There was somebody in it, alive. {second} owed more than he could earn in two lives, so he had himself buried. He climbed out at the third stone to stretch his legs, and that is what {asker} saw. The barley was only the shortest way."
        Shown = "The coffin in the bearers' shed has a row of holes bored in the lid, and crumbs in it."
        Pay = Small }
      { Place = "underwater crawl"
        Title = "The Hall He May Not See"
        Asker =
          { Look = "a bargeman who dives for lost anchors"
            Pronouns = Pronouns.He }
        Why =
          "{first} is his sister, and she has found a dry hall under the hill. She has taken strangers through to it, and she will not take him. They have not eaten at one table since."
        Goal = "Go to {place} and bring {first} round, until she agrees to take {asker} through the water with her."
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
            Wants = "To have the wall washed clean, so that everybody can stop lying to {asker}." }
        Really =
          "Their father was lost in the caves when they were young. He reached the hall, and lived long enough to scratch on the wall that the rope came undone, and that nobody must tell the boy. {asker} tied that knot. He was nine."
        Shown = "The writing goes round the hall at the height of a man sitting down, and stops."
        Pay = Fair }
      { Place = "book bindery"
        Title = "The Other Half of the Will"
        Asker =
          { Look = "a cook with a scorched recipe book"
            Pronouns = Pronouns.She }
        Why =
          "In the spine of her recipe book {asker} found half a will. It leaves a town house \"to my own dear\", and there the paper ends. Her mother cooked for that man for thirty years, and died in a rented room."
        Goal = "Go to {place}, find the other half of the will, and bring it to {asker}, whatever name is on it."
        End = TroubleEnd.Thing
        Thing = Some("the lower half of a will", ThingAt.First)
        First =
          { Who =
              { Look = "a bookbinder with glue to the elbows"
                Pronouns = Pronouns.She }
            Wants = "To sell the other half dear, or to be told that she may at last stop laughing alone." }
        Second =
          { Who =
              { Look = "a paper seller, very well lodged"
                Pronouns = Pronouns.He }
            Wants = "To go on living in the house as its caretaker, which he has done for nine years." }
        Really =
          "The house was left to Biscuit, who was a dog. Biscuit is dead, and had no children that anybody will swear to. The lawyers are still writing letters to find a Mr Biscuit, and {second} answers them."
        Shown = "On the wall hangs a small portrait of a spaniel, in a frame that cost more than the shop."
        Pay = Small }
      { Place = "castle for sale"
        Title = "Sixty-One Steps"
        Asker =
          { Look = "a farmer with hens in her kitchen"
            Pronouns = Pronouns.She }
        Why =
          "{asker} spent the money for a new barn roof on a castle staircase, sixty-one steps of good stone. She has the receipt, and no steps. The hens have moved in with her."
        Goal = "Go to {place} and have the sixty-one steps loaded on a cart for {asker}, to the last one."
        End = TroubleEnd.Thing
        Thing = Some("a staircase of sixty-one numbered steps", ThingAt.Place)
        First =
          { Who =
              { Look = "a stonemason who sleeps in the gatehouse"
                Pronouns = Pronouns.She }
            Wants = "To take the staircase down last of all, since the wall that is left leans on it." }
        Second =
          { Who =
              { Look = "a sales clerk with three pens"
                Pronouns = Pronouns.He }
            Wants = "To find a reason why nobody can have the staircase yet." }
        Really =
          "{second} has sold the staircase to three people. The castle's owner stopped sending money in the spring, and he paid the masons' wages with it. He thought that nobody would ever come for a staircase."
        Shown = "Each step is numbered three times, in red, in white and in blue."
        Pay = Fair } ]
