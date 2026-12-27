# A map for each act of a big story (#365)

Ryan, 23 December: "Depending on the size of the story, we could emulate bg3 in a map per act?"

**27 December: what is there, what is missing and the smallest build are in `map-acts-build.md`.** **Ryan's answer, 23 December: "One map per act sounds good."** So each act has a map of its own (section 2). Section 6 says what is built. The pictures are in `.run/mockups/map-acts/` of the main checkout. They are drawn by today's map code; the road off the sheet, the red marks,
the map's own name and the leaf of section 4 are added for the mock-up.

## 1. In short

- Each act has a map of its own, made before the party can go there and under cloud except for the places next to where they are.
- One long road joins two maps. It stays open, so nothing is lost by crossing.
- Before the first crossing a leaf lists what they leave. It has two buttons: "Set out" and "Not yet".
- They cross when they choose. A new act never moves them.

## 2. One map for each act

- Act 1 begins on the first map. Each time an act ends, the next act's map is made. A book of three acts has three maps.
- A map of 14 places is about 60 pages: in the 130 largest saved test stories a party came to a new place about every 4 pages. A player who explores more slowly will take longer; that has not been measured.
- An act may end with much of its map unseen. That is why the road stays open and the leaf of section 4 names what is left.
- **Only with a map fixed ahead of time (#327).** Today's stories make places as they go. They keep one map, with a new sheet when one is full.

*Dropped:* the first draft gave a new map only when fewer than 5 places were left to visit, or let the player choose a size at the start.

## 3. What comes along

| | |
|---|---|
| The party, companions, their things, coin and hurts | come along, as on any road |
| People they met | stay where they are. The new map is made from what the story has become, so one or two may turn up there with a reason: somebody who is owed, or who wants something |
| Open quests and promises | stay in the journal, each with the map it belongs to |
| Things that wait at places | go on waiting. No clock runs there while the party is away |
| What ended with its act | stays missed, as on one map. No page says so |
| The threat and whose plan it is | the same through the whole book |

**The way back is always open** in the first version, by the same road. After the first crossing the map's button works both ways, as for any place they have been to.

**A road that shuts** ("you may not come back") would be a special case, for later and only if Ryan wants it. Three rules would hold: the page shows why before they go (the last boat before the ice);
the leaf says "You will not be able to come back" as its first line; and the choice of a shut road is made before the leaf is shown, so the leaf is never wrong. If the story shuts the road after they cross, it does so in plain sight, on a page
where the party can still choose a side of it.

## 4. The crossing

1. **The act ends.** Behind that page code makes the new map (#327 guesses 6 s). The road to it is drawn from a place on this map's edge, with its name and length: "to the High Moors, four days".
2. **They stay as long as they like.** Pages go on as before.
3. **They set out,** by the button on the map or in their own words ("we take the pass"). The first time, no page is written and no time passes. The leaf opens:

   > **Before you leave the Low Country**
   > The road over the pass takes four days. It stays open: you may come back the same way, and what waits here goes on waiting.
   > *Still open here:* The miller's missing son. Aldith Pask owes you 20 gp for the lamp.
   > *Seen, and not yet visited:* Osier Fen, The Red Kiln, Coldweir.
   > There may be more here that you have not heard of.

   It lists only what the players know. The last line is always there, so it tells nothing about what is hidden.
4. **"Not yet"** puts the leaf away. **"Set out"** is one journey by #348's rules: a page for the road, perhaps a stop or a camp, then the new place.
5. **The new map opens** almost all under cloud: the first place, the places next to it, the road back, and the place where they think they must go.

Later crossings, either way, show no leaf.

## 5. How it fits the rest

- **The fixed map (#327):** each region is one roll of about 14 places, with its own cloud. The first act's map is the same thing as the later ones.
- **Travel (#348):** the crossing is a way like any other, a few days long. This is what `travel.md` section 8 already says. New there: the list of places seen and not visited.
- **The party's goal (#337):** the goal may lie on the next map. On this map the red mark then stands where the road leaves, and on the next one round the place. The goal's true place may
  not be on a map that a road has shut. The mark never tells whether the goal is right.
- **A sheet that is only full** is not a new region: no long road, no leaf.

## 6. What is built (24 December), and what waits

| Built, with no model | Where |
|---|---|
| The event `RegionOpened` (a name and its places). A place made later joins the region of the place it is joined to | `World.Regions`, `Evolve.fs` |
| No two regions share a sheet; the sheets that were there do not move | `Layout.add` |
| The leaf: open quests that began here, what people here owe, places in sight. Shown when the button leads to a region where the party has never been | `Chart.Leaf` |
| The region's name on the scroll, the road to the sheet's edge, the leaf with its two buttons | `map.ts` |

The road is drawn straight to the nearest edge with nothing in the way. Where there is none, only the slip tells it.

| Waits | For |
|---|---|
| Nothing writes `RegionOpened` yet, so no story shows any of this. Code must write it for the first map, and again when an act ends | #327's map |
| The region's name, asked with the names of its places | #327 |
| The leaf when the player types the way in their own words. Today only the map's button opens it | #348's play step |
| The red mark where the road leaves | #337 |

**Marks for play, to be set before a run:** no crossing without the leaf; the leaf names nothing the players do not know; no page places them on the new map before they set out; after a return, everything that waited still waits.

## 7. Still open for Ryan

"One map per act" settles section 2. These two were not answered, so the first version does as the note says until Ryan says otherwise:

1. The road always stays open.
2. The leaf lists the open quests and debts, and the places "Seen, and not yet visited".
