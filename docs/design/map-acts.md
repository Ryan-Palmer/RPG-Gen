# A map for each act of a big story (#365)

Ryan, 23 December: "Depending on the size of the story, we could emulate bg3 in a map per act?"

**Nothing here is built. It waits for Ryan's yes.** The pictures are in `.run/mockups/map-acts/` of the main checkout. They are drawn by today's map code; the road off the sheet, the red marks,
the map's own name and the leaf of section 4 are added for the mock-up.

## 1. In short

- A story begins with one map. When an act ends and little of the map is left to find, the next act gets a new map. Else it plays on the map they are on.
- One long road joins two maps. It stays open, so nothing is lost by crossing.
- Before the first crossing a leaf lists what they leave. It has two buttons: "Set out" and "Not yet".
- They cross when they choose. A new act never moves them.

## 2. One map or more

Nobody says at the start how big a story will be, and an act has no number of pages. So the size is read from play, at each act's end:

| At the end of an act | The next act |
|---|---|
| 5 or more places that they have not visited | plays on this map |
| fewer than 5 | gets a new map |

- **Why this rule:** it follows the player. A slow explorer fills the first map and gets up to three. A quick reader stays on one, and nothing they left unseen is taken from them.
- **Why 5:** an act needs places not yet visited: where they think they must go, where it truly is, and two or three things that can be missed (#288).
- **How big is that?** In the 130 largest saved test stories a party came to a new place about every 4 pages. So a map of 14 places is about 60 pages. A player who explores more slowly will take longer; that has not been measured.
- **Only with a map fixed ahead of time (#327).** Today's stories make places as they go, so nobody knows what is left to find. They keep one map, with a new sheet when one is full.

*The other way:* ask on the setup page for a short or a long tale. It is simpler, but the player must know before page 1. It can be added later, to hold a story to one map.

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

- **The fixed map (#327):** each region is one roll of about 14 places, with its own cloud. A story of one map is the same thing done once.
- **Travel (#348):** the crossing is a way like any other, a few days long. This is what `travel.md` section 8 already says. New there: the list of places seen and not visited.
- **The party's goal (#337):** the goal may lie on the next map. On this map the red mark then stands where the road leaves, and on the next one round the place. The goal's true place may
  not be on a map that a road has shut. The mark never tells whether the goal is right.
- **A sheet that is only full** is not a new region: no long road, no leaf.

## 6. What there is to build

| | |
|---|---|
| There already | several sheets, turning between them, links from one to the other, each place's sheet in the log, the button and its one rule (`Travel.maySetOut`) |
| New in Core | an event that opens a region (its number, name, the places at both ends of the road), the rule of section 2, what the leaf lists, whether it was shown |
| New on the page | the road off the edge, the region's name on the scroll, the leaf |
| New for the model | the region's name, asked with the names of its places |

It comes after #327's map and #348's play step. No GPU until then.

**Marks for play, to be set before a run:** no crossing without the leaf; the leaf names nothing the players do not know; no page places them on the new map before they set out; after a return, everything that waited still waits.

## 7. For Ryan

1. Should a new map come when the old one is nearly explored (section 2), or would you choose the size of the tale at the start? *I would let play decide.*
2. Should the road always stay open? *I would say yes in the first version.*
3. Is the leaf right: does it list enough, and does "Seen, and not yet visited" spoil anything for you?
