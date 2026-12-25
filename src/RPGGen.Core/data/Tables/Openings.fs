/// How a book can begin (#514): a short scene in one place, with a way out that leads into a region.
module RPGGen.Core.Tables.Openings

open RPGGen.Core
open RPGGen.Core.Tables.Rows

let openings: OpeningRow list =
    [ { Id = "night-ferry-two-tickets"
        Place = "night ferry"
        Map = PlaceKind.Water
        Happens =
          "Two passengers have been sold the same bunk, and each has a stamped ticket and a reason to stay awake beside the other."
        Ends = "The ferry ties up at the quay and lowers its ramp."
        Leads = "Both tickets were bought by a third person, who gave a town as the address."
        Settings = [ Setting.Coast; Setting.Water ]
        Needs = [] }
      { Id = "wedding-short-of-guests"
        Place = "wedding table"
        Map = PlaceKind.Building
        Happens =
          "A wedding feast is laid for sixty and nine guests have come, so the couple have sent out for anybody with a clean shirt."
        Ends = "The cart that brought the wine is going back, with room on it."
        Leads = "The missing fifty all come from one place, and not one of them sent word."
        Settings = []
        Needs = [] }
      { Id = "toll-queue-shut-gate"
        Place = "toll queue"
        Map = PlaceKind.Road
        Happens =
          "Forty carts wait at a toll gate that has not opened today, and people have started to cook, trade and argue."
        Ends = "The gate goes up, and the queue begins to move."
        Leads = "The toll keeper has left a note with one line on it, and the name of the next district."
        Settings = []
        Needs = [] }
      { Id = "auction-of-unclaimed-bags"
        Place = "left luggage auction"
        Map = PlaceKind.Building
        Happens = "A coach office sells the bags that nobody came back for, unopened, one after the other."
        Ends = "The coach for the next town is called, and the office empties."
        Leads = "One bag holds a room key, a paid bill for the whole year, and a drawing of the way there."
        Settings = [ Setting.City; Setting.Farm ]
        Needs = [] }
      { Id = "jury-short-of-one"
        Place = "court room"
        Map = PlaceKind.Building
        Happens =
          "A small court cannot begin until it has enough jurors, and the usher has come out into the street to find some."
        Ends = "The verdict is given and the doors are opened."
        Leads = "The person who was judged asks the jury to carry the news to the ones it matters to most."
        Settings = [ Setting.City; Setting.Farm ]
        Needs = [] }
      { Id = "bakers-hill-of-loaves"
        Place = "bakery yard"
        Map = PlaceKind.Town
        Happens = "A baker has been paid for nine hundred loaves, baked them, and now has nobody to give them to."
        Ends = "The last loaf is loaded and the cart horse leans into its collar."
        Leads = "The order was in neat writing, with half the money in a coin that is used one region away."
        Settings = [ Setting.City; Setting.Farm ]
        Needs = [] }
      { Id = "raft-of-logs"
        Place = "log raft"
        Map = PlaceKind.Water
        Happens =
          "A raft of tree trunks as long as a street comes down the river with its crew's hut on it, and the crew want a fourth for cards."
        Ends = "The raft grounds on a gravel bar at the river's bend."
        Leads =
          "One trunk is hollow, plugged at both ends, and marked for a timber yard that the crew have never heard of."
        Settings = [ Setting.Water; Setting.Wild ]
        Needs = [] }
      { Id = "last-day-of-the-fair"
        Place = "fair ground"
        Map = PlaceKind.Camp
        Happens =
          "The fair is being taken down round the last visitors, and everything that is hard to carry is half price."
        Ends = "The show carts roll out at the field gate in a line."
        Leads = "The puppet man was paid to play a certain story in every town, and has only now wondered why."
        Settings = [ Setting.Farm; Setting.City ]
        Needs = [] }
      { Id = "hired-to-carry-a-chair"
        Place = "front hall"
        Map = PlaceKind.Building
        Happens =
          "A family is moving out, and has hired everybody in sight to carry one enormous chair down the stairs."
        Ends = "The chair goes through the front door at last, and onto the wagon."
        Leads = "A letter is found in the stuffing, written to whoever sits there next."
        Settings = [ Setting.City ]
        Needs = [] }
      { Id = "snowed-in-chapel"
        Place = "roadside chapel"
        Map = PlaceKind.Building
        Happens =
          "Seven strangers have been snowed in for two days with one stove, and have begun to divide up the jobs."
        Ends = "The snow plough team breaks through to the chapel door."
        Leads = "One of the seven has slipped out ahead of them all, and left something behind on purpose."
        Settings = [ Setting.Mountain ]
        Needs = [] }
      { Id = "school-with-no-teacher"
        Place = "village school"
        Map = PlaceKind.Building
        Happens =
          "The children have come to school, the stove is lit, and the teacher is not there, so they have started without her."
        Ends = "The school bell is rung for the end of the day."
        Leads = "On the board is tomorrow's lesson, and it is a map."
        Settings = [ Setting.Farm; Setting.Mountain ]
        Needs = [] }
      { Id = "well-digging-day"
        Place = "new well"
        Map = PlaceKind.Open
        Happens = "A whole village stands round a hole to see if there is water, and has bets on it."
        Ends = "The well is lined and the ropes are coiled up."
        Leads = "What the diggers struck is a wall, well built, and it has a mason's mark that somebody knows."
        Settings = [ Setting.Farm; Setting.Wild ]
        Needs = [] }
      { Id = "prisoner-exchange-lunch"
        Place = "bridge meadow"
        Map = PlaceKind.Open
        Happens =
          "Two bands of tired soldiers are handing back each other's prisoners, and have found that they have the same songs."
        Ends = "The last name on the list is called and both sides pack up."
        Leads = "One prisoner belongs to neither side, and asks the party for the way home."
        Settings = []
        Needs = [] }
      { Id = "ship-that-is-sold"
        Place = "harbour deck"
        Map = PlaceKind.Water
        Happens =
          "The crew wakes to hear that the ship has been sold in the night, and the new owner is coming to look at it."
        Ends = "The gangplank goes down and the crew are paid off."
        Leads = "The old owner sold it for one coin, and went inland on foot."
        Settings = [ Setting.Coast ]
        Needs = [] }
      { Id = "mine-shift-change"
        Place = "pit head"
        Map = PlaceKind.Under
        Happens = "The night shift is coming up and the day shift is going down, and the two counts do not agree."
        Ends = "The cage reaches the top, and the gate is opened to the daylight."
        Leads = "The extra lamp on the hook has the mark of another mine, a long way off."
        Settings = [ Setting.Under; Setting.Mountain ]
        Needs = [] }
      { Id = "funeral-of-a-stranger"
        Place = "graveside"
        Map = PlaceKind.Open
        Happens =
          "A town is burying somebody who died on the road, and has done it properly, with a band, though nobody knew them."
        Ends = "The band puts its instruments away and the gate is held open."
        Leads = "The dead traveller's boots were made to measure, and the shoemaker signs his work."
        Settings = []
        Needs = [] }
      { Id = "quarantined-inn"
        Place = "closed inn"
        Map = PlaceKind.Building
        Happens =
          "A doctor has shut the inn's doors with everybody inside, because of a rash, and supper is being shared out."
        Ends = "The doctor washes her hands and takes the board off the door."
        Leads = "It was the soap, and the soap came from a stall that has moved on along the road."
        Settings = []
        Needs = [] }
      { Id = "flood-on-the-roof"
        Place = "barn roof"
        Map = PlaceKind.Height
        Happens =
          "The river has come up in the night, and a farm family, a dog, a piano and some travellers are on the barn roof."
        Ends = "A flat boat pushes in among the chimneys and throws a line."
        Leads = "The water did not come from the rain, and the farmer knows which way it came."
        Settings = [ Setting.Farm; Setting.Water ]
        Needs = [] }
      { Id = "gate-of-the-returned"
        Place = "city gate"
        Map = PlaceKind.Town
        Happens =
          "A crowd waits at the gate for soldiers who were sent home, and the guards want each to be known by somebody."
        Ends = "The gate is opened to both sides and the crowd goes through."
        Leads = "One of the soldiers asks the party to know them, and tells them what to say."
        Settings = [ Setting.City ]
        Needs = [] }
      { Id = "talking-milestone"
        Place = "milestone"
        Map = PlaceKind.Road
        Happens =
          "A milestone tells everybody who sits on it how far it is to a place, politely, and there is a line of people waiting to ask it."
        Ends = "The line has gone, and the road lies open past the stone."
        Leads = "To the party it gives another place than it gave to everybody else, and the distance is short."
        Settings = []
        Needs = [ Need.Magic ] } ]
