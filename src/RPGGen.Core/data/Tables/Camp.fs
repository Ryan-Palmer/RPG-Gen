/// Seeds for the night and for waking (#364, for #338).
module RPGGen.Core.Tables.Camp

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let seeds: AtCamp list =
    [ { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = [ Setting.City; Setting.Farm; Setting.Coast ]
        Text =
          "A meeting is going on under the floorboards, with a motion, a vote and a recount, and then a long silence after somebody asks who is going to tell him."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A pigeon has settled near the bedding, with one wing painted blue by one owner and the other painted red by somebody who disagrees."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Indoors
        Settings = []
        Text =
          "Low on the wall by the bed, two past guests have scratched a contract, by which one will stop snoring and the other will stop mentioning it."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Under ]
        Text =
          "A pit pony plods by in the dark with no driver, stops at a shut door further on, and stands waiting for somebody to open it."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Mountain ]
        Text =
          "A line of lanterns comes slowly down the opposite hill round something large, and one voice says over and over to mind the corners."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "An eel as long as a street goes by under the floor in the dream, and the boards lift and settle one after another beneath the dreamer's bed."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} once promised a dying father to hate the neighbours, and asks a stranger whether the promise still holds, now that the neighbours have been so kind."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text = "{person} asks if the smoked fish was meant to be that colour, having already eaten most of it."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The dreamer and an old neighbour are folding a meadow like a bedsheet in the dream, walking towards each other while the sheep slide into the middle."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The fines in these parts are collected by {person}, who saw a light and hoped for some talk with people who owe nothing."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "In the dream a sheepdog is herding the furniture of a whole house across a green field, and the dreamer sees one small stool keep breaking away."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} has begun to write down a set of rules for the party, has got as far as rule one, which is about onions, and wants to discuss it."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = [ Setting.Farm ]
        Text =
          "After putting a boundary stone back where their grandfather stole it from, {person} badly wants to tell somebody who does not own a field."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A donkey sits at a kitchen table in the dream and reads the dreamer a letter, turning the pages with its lip and skipping one of them."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = [ Setting.Farm; Setting.Wild; Setting.Mountain ]
        Text =
          "{person} comes to warn that two parishes both claim this ground, and that greeting one constable first will offend the other."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The dreamer is climbing a ladder in the dream, and each time the top is near, a bricklayer up there adds another row and apologises."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text = "{person} asks how everybody else learned to swim, then admits to never having learned."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Indoors
        Settings = [ Setting.City; Setting.Coast ]
        Text =
          "A bill has been pushed under the door, politely worded and itemised down to the soap, for a bath that somebody else had."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Text =
          "An old man goes past along the road in an armchair, carried by four people who all have his nose, and he gives directions the whole way."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = []
        Text =
          "On the other side of the wall, somebody practises the sentence \"I was at home with my mother\", and tries it sadly, then cheerfully, then with surprise."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = [ Setting.City; Setting.Coast; Setting.Farm ]
        Text = "Under the floor somebody is working a hand pump, and stops at once each time a board creaks overhead."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Mountain; Setting.Wild ]
        Text =
          "A pot lid sticks out of the warm mud beside a hot spring in sight of the camp, and the smell of baking bread is coming from under it."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "All twelve people on the jury in the dream are the dreamer at different ages, and the youngest is not listening, but drawing a ship."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Halfway through carving a headstone for a friend, {person} comes to ask how to spell \"beloved\", having had three different answers at home."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = [ Setting.Farm ]
        Text =
          "{person} has tasted a pinch of the soil, as their mother taught them, and asks whether it would be kind to tell the farmer that beans will never grow here."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Dogs are queuing at a counter where a clerk hands out names, and in the dream the dreamer stands between two spaniels, holding a ticket."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} voted against an old friend in a secret ballot, has been thanked by that friend ever since, and wants to admit it to a stranger."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Only buyers have come to the market in the dream, and they stand in rows between empty stalls, each holding out money to the dreamer."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Farm; Setting.Wild; Setting.Mountain; Setting.Coast ]
        Text =
          "A map of good places to sleep is nearly finished, and {person} stops to ask what this one ought to be called."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} asks in a whisper what the others would say to a dog with one eye, supposing that it had already been given some of the supper."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "In the dream a kitchen floor is being ploughed in straight furrows, and the dreamer walks behind the ox while the people at supper lift their feet."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} has heard there are strangers here and has come to see whether one of them walks like a cousin who left long ago."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A river comes down the stairs of the dreamer's first home in the dream, and the family stand politely against the wall to let it pass."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} has given a different home town to every gatekeeper who ever asked, and wants to explain why to a friend."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Farm ]
        Text =
          "At the far side of the field, one person pulls up a row of boundary pegs, while another follows some way behind and puts them all back."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Coast ]
        Text =
          "A donkey with a baker's empty panniers is standing at the edge of the camp, as if this were its usual stop."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Coast; Setting.Water ]
        Text =
          "A rowing boat goes by with a wardrobe standing up in the middle and a couple at either end, each telling the wardrobe what the other did wrong."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A paper has been pinned up nearby that forbids sleeping here, with a second line in the same hand to say that the writer did not like to wake anybody."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Indoors
        Settings = []
        Text =
          "Every door along the passage has been chalked with a number in a clerk's neat hand, and this one has a question mark as well."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Farm; Setting.Mountain; Setting.Wild ]
        Text = "A flat stone near the beds has a message painted on it: \"This is our doorstep. Please put it back.\""
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = [ Setting.Coast; Setting.Water ]
        Text =
          "A crowd is hauling a boat up a bank to a song with rude words, and they hum the worst parts whenever an old woman's voice joins in."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The dreamer watches a mule carry a staircase up a bare hill, where a crowd in nightshirts is waiting to go up to bed."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The dreamer is a lock keeper in the dream, and swings open two enormous gates for one small duck, which has the right money."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} shows with one hand how far the river once came up the stairs at home, and asks what the others would have carried up first."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Before a first cattle fair, {person} would like to try selling the party a cow that is not there, and be told where they stopped believing in it."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Looking down in the dream, the dreamer has somebody else's hands, broad and scarred, and they are already halfway through making a chair."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = []
        Text =
          "With many apologies, {person} comes to explain that here only the dead sleep with their feet to the door, and that the neighbours have seen the beds."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "In the dream a cobbler has the road itself lying on the bench, wrong side up, and nails a new sole on it while the dreamer waits in socks."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} is wide awake with a piece of rope, and wants to teach somebody a knot that a father swore would be needed one day."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = [ Setting.City; Setting.Farm ]
        Text =
          "{person} comes with news too good to keep, that two families have been at law for nineteen years over a plum tree which a gardener now says is a cherry."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "The dreamer sees a dark field of sleeping cows, each with a lit window in its side, and people indoors laying the table."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = []
        Text =
          "Through the wall, two people are dividing up everything they own, very politely, and have been stuck for some time on the kettle."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Indoors
        Settings = [ Setting.Farm; Setting.City ]
        Text =
          "Bees are humming inside the wall, and above the bed is a small wooden tap, with a clean saucer hung beneath it for the honey."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = [ Setting.City ]
        Text =
          "From the lock-up across the yard comes a duet, with the prisoner on the high part and the gaoler on the low, until they fall out over the second verse."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = [ Setting.Under ]
        Text =
          "Tapping comes through the rock from one side, more tapping answers from the other, and then two muffled voices each tell the other to go left."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text = "Somebody not far off is calling a dog by one name after another, as if trying to guess the right one."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Indoors
        Settings = [ Setting.Farm; Setting.Mountain ]
        Text =
          "Steady munching comes from overhead, where a goat has got onto the turf roof, and somebody outside is offering it a carrot in a very sweet voice."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} asks who at home should be told if anything ever goes wrong, and then cannot think of a name to give in return."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "In the only cell of a small prison the sea sits on the bunk with its hands folded, and the dreamer has brought it soup."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = [ Setting.Farm; Setting.Mountain ]
        Text =
          "{person} wants to know whether the two thorn trees on the hill stand in line when seen from here, because from their own kitchen they no longer do."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A will is being read in the dream, and it leaves each person in the room a different part of a horse, which is standing beside the dreamer and listening."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} asks everybody how long a guest may stay, because a brother-in-law who came for one night has now planted leeks."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A hill in a Sunday coat comes to the door in the dream, wipes its feet for a long while, and asks the dreamer whether it might sit down."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = [ Setting.Farm ]
        Text =
          "{person} looks in to warn the party that the farm dogs are loose, and goes through them one by one, with what each can be bribed with."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A border runs down the middle of a dinner table in the dream, and the dreamer has to show papers to reach the salt."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "It turns out that {person} told somebody on the road that the party are travelling players, and now needs to know what the play is called."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} has come to ask what a day's work pays where the party comes from, and on hearing it asks for the figure again."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "Every letter the dreamer never answered is perched along a roof in the dream, and they all shuffle up to make room for one more."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Mountain; Setting.Coast ]
        Text =
          "Halfway up a sheer cliff with no path to it, somebody opens a lit window, shakes out a tablecloth and pulls the shutter closed."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Indoors
        Settings = [ Setting.City ]
        Text =
          "A runner crosses the roofs opposite with a brass weathercock under one arm, jumps the gap above the street, and leaves two pursuers arguing over who jumps first."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Night
        Shelter = Shelter.Either
        Settings = [ Setting.Under ]
        Text =
          "Chain is running out down a deep shaft close by, on and on, and when it stops a voice at the bottom calls for more."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Mountain ]
        Text =
          "Across the valley a boulder as big as a cottage is rocking on its ledge, and the people wedging props under it keep shouting to each other not to shout."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Waking
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Wild; Setting.Mountain ]
        Text =
          "Strung between two trees in sight of the camp is a net of rope as thick as a wrist, neatly mended in three places and newly torn in a fourth."
        Needs = [] }
      { Kind = CampKind.Sign
        Moment = CampMoment.Either
        Shelter = Shelter.Outdoors
        Settings = [ Setting.Water; Setting.Coast ]
        Text =
          "The floats of a long fishing net go under one after another, from the far end to the near, and then all of them bob up together."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A wave as high as a church has stopped above a fishing town in the dream, and everybody there, the dreamer included, is going about on tiptoe."
        Needs = [] }
      { Kind = CampKind.Dream
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "A lion lies asleep with its mouth wide open in the dream, and the dreamer's own front door key is on its tongue."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = [ Setting.Wild; Setting.Farm ]
        Text =
          "An old boar was once shot at from this very spot, {person} comes to say, and it still walks over to look hard at anybody who sleeps here."
        Needs = [] }
      { Kind = CampKind.Visitor
        Moment = CampMoment.Waking
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} brings news that a garrison nearby has shut its gates against its own captain, who is outside them reading the rules aloud."
        Needs = [] }
      { Kind = CampKind.Companion
        Moment = CampMoment.Either
        Shelter = Shelter.Either
        Settings = []
        Text =
          "{person} has worked out how the party could leave this place at a run, and wants somebody to find the fault in the plan."
        Needs = [] } ]
