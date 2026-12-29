/// Which of our lands lie beside each other, for a map in each act (#365, docs/design/map-acts-build.md): the 16 that have an
/// opening. The road between two is on foot, since a journey's pages tell of a march. The reason names the
/// ways of the two rows that it follows; where those stop short of each other, the piece between is ours.
module RPGGen.Core.Tables.Neighbours

open RPGGen.Core.Tables.Rows

let private pair one other days why : NeighbourRow =
    { One = one
      Other = other
      Days = days
      Why = why }

/// What the map calls each land, by its row's Id. Saved stories hold these names: never change one.
let maps: (string * string) list =
    [ "berry-bogs-of-the-one-sluice", "Redwater"
      "ladder-town-in-the-quarry", "Marrowmount"
      "ship-breakers-port", "Keelmarket"
      "raft-town-on-the-kelp", "The Eight Streets"
      "tide-farms-and-drowned-lane", "The Isles of Halfday"
      "cider-valley-cellars", "Merrow Vale"
      "city-on-the-bridge", "Bothbanks"
      "cheese-caves-and-herd-lift", "Highmilk"
      "college-warm-tunnels", "Aldermoot"
      "slate-mountain-cartway", "Harrowslate"
      "hanging-houses-cave", "Chandelier"
      "charcoal-forest", "Oldcoppice"
      "valley-of-the-long-bones", "Ribbonvale"
      "caravan-that-never-left", "Tomorrow Morning"
      "mushroom-terraces-rented-light", "Dimmerhold"
      "city-of-painted-streets", "Vellamy" ]

let neighbours: NeighbourRow list =
    [ pair
          "ladder-town-in-the-quarry"
          "city-on-the-bridge"
          3
          "The marble goes down the stone road to the river, and the left bank road comes up from the bridge to those hills."
      pair
          "charcoal-forest"
          "city-on-the-bridge"
          3
          "The sled road ends at the river wharf, and the city stands over the same river."
      pair
          "city-of-painted-streets"
          "city-on-the-bridge"
          4
          "The left bank road goes to the king's towns, and the players' road has a stage in every village on the way."
      pair
          "caravan-that-never-left"
          "city-on-the-bridge"
          5
          "The right bank road goes out over the plain, and becomes the north track with its water jars where the sand begins."
      pair
          "hanging-houses-cave"
          "city-on-the-bridge"
          3
          "The long ramp comes up among the hills that the left bank road goes to."
      pair
          "mushroom-terraces-rented-light"
          "hanging-houses-cave"
          2
          "The oil road leads to the next cavern, and the hanging houses fill one."
      pair
          "college-warm-tunnels"
          "city-of-painted-streets"
          4
          "The post road runs south from the colleges, and joins the players' road."
      pair
          "charcoal-forest"
          "valley-of-the-long-bones"
          3
          "The blazed trees reach the far edge of the wood in two days, and the rib road begins a day beyond."
      pair
          "valley-of-the-long-bones"
          "berry-bogs-of-the-one-sluice"
          3
          "The rib road goes out past the last bone to dry heath and sheep, where the duckboards from the bogs end."
      pair
          "berry-bogs-of-the-one-sluice"
          "cider-valley-cellars"
          2
          "The jam road goes to the market towns, and the apple road's carts bring their loads to the same ones."
      pair
          "cider-valley-cellars"
          "cheese-caves-and-herd-lift"
          3
          "The stream path climbs to the hill farms, and the great lift comes down to the valley road below them."
      pair
          "cheese-caves-and-herd-lift"
          "slate-mountain-cartway"
          3
          "The ridge path with its cheese rinds meets the drovers' path over the slate tops."
      pair
          "slate-mountain-cartway"
          "ship-breakers-port"
          2
          "The cartway goes down to a harbour, and the timber road comes inland from one."
      pair
          "ship-breakers-port"
          "raft-town-on-the-kelp"
          3
          "The board path goes along the mud to the fishing villages, and the cart road from the surf stage serves the same shore."
      pair
          "raft-town-on-the-kelp"
          "tide-farms-and-drowned-lane"
          3
          "The cart road behind the surf stage follows the coast to the shore end of the covered lane." ]
