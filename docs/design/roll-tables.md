# Roll tables: the parts a world is rolled from (#364)

23 December 2026. Data and tests only: nothing in play reads the tables yet. They are for #327 (world first), #348 (the road), #338 (the night) and #272 (side jobs).

## The tone, for Ryan

**Everybody wants something, for a reason you could tell a neighbour.** The troubles are made by people, not by dark powers. Surprise comes from one plain fact out of place. Rows
are funny when people are, sad now and then, and dangerous when something heavy, hungry or armed is near. Nothing hurries the player. There are no prophecies, cults or hooded strangers.

**What I am unsure of:** the first cut was witty and too gentle, so bolder rows were added to the places, the road and the camp. The wants and secrets are still mostly small and comic.
If you want it darker, stranger or more heroic, say so with these twenty in front of you. Some are shortened here.

| | |
|---|---|
| **Threat** | Poles and old nets close off the best fishing grounds, and armed boats turn every crew back. *Because every crew swore to rest the herring for a year and every crew cheated.* |
| **Threat** | Old soldiers from both sides of a finished war are getting letters that call them, with their weapons, to the same valley. *Because neither side ever paid the pensions it promised.* |
| **Threat** | Five villages have been talked into a holy fast with no last day, and carts take away the food they save. *To feed a town whose council will not admit that it is starving.* |
| **Want** | to find out who mends the nets at *a place* after dark, and does it so badly |
| **Secret** | painted the red warning post green, because there was green paint left over, and two boats have hit it |
| **Secret** | is hiding a runaway sailor at *a place*, and has found the sailor very hard to live with |
| **Manner** | asks for bad news first, then asks to hear it again more slowly |
| **Place** | Siege tunnel. Besiegers dug under the castle wall, which still stands on their props, packed round with dry brushwood and lard. *The garrison wants the brushwood carried out by hand, without a lamp, and so far the only volunteer is the cook.* |
| **Place** | Upright wreck. A tall ship stands on the reef with her sails still set, and leans a little further after each gale. *The wages of a whole fleet are bolted to her cabin floor, and the paymaster on the beach cannot swim.* |
| **Place** | Midstream island. Prize fights are held where the constables of neither bank may land. *The best boxer has lost four fights running to the ferryman's son, and has just begun to build a house.* |
| **Road, a threat** | Scouts lying in the grass wave everybody down with their bows. In the valley below, an army with no flags is eating dinner. They want somebody harmless to stroll through and learn whose it is. |
| **Road, need** | A prisoner is carrying the constable she is chained to, who has a fever. She asks for help getting him to a bed, and mentions which of his pockets holds the key. |
| **Road, a ride** | A carter is hauling a coffin with nobody walking behind it. The dead man left orders that he must go to his grave in company, so she is offering free seats. |
| **Road, weather** | Fog has swallowed the road. The graveyard beside it has a lamp on every stone, left for the dead, and they light a clear path through to the far gate. |
| **Camp, a sign** | On the other side of the wall, somebody practises the sentence "I was at home with my mother", and tries it sadly, then cheerfully, then with surprise. |
| **Camp, a dream** | A wave as high as a church has stopped above a fishing town, and everybody there, the dreamer included, is going about on tiptoe. |
| **Rumour, half true** | They are auctioning the old man's bed with the old man still in it. *He called the auction himself, to see which of his children would bid.* |
| **Rumour, false** | There's soldiers camped up on the heath. I saw twenty smokes with my own eyes. *They are beekeepers, and they wonder why nobody comes up to buy honey.* |
| **Thing** | a gold ring sawn through at the back. *A bailiff cut it from a washerwoman's finger for a bill that she had already paid, and has been looking for her since.* |
| **Names** | Sovolen, Tharbek, Calennor, Kestarin, Gunduven, Spirivel, Yarrollen, Straldric (one from each sound) |

## What there is

In `src/RPGGen.Core/data/Tables/`, one file a table; the types are in `Rows.fs`. The F# files are the source: edit them by hand.

| Table | Rows | Shape, as its reader asked |
|---|---|---|
| Threats | 85 | what is happening; what drives whoever is behind it, fit for any trade; where it can happen |
| Wants, secrets | 83, 83 | a closed kind; slots `{other}` `{thing}` `{place}` |
| Manners, trades | 75, 100 | |
| Names | 8 sounds, 465 to 564 each | starts and ends, clumsy ones struck out |
| Places | 151 | the map's kind (#340's names), open or rough, safe, hub, trades, one thing to see and one to ask about |
| On the road | 213 | #348's seven kinds, a fixed id, people as looks, an SRD foe for threats. 179 of them can be told on a page (#461): 49 travellers, 30 news, 35 needs, 38 sights, 27 finds |
| Journeys | 11 lists | #461: the ways to tell a walk, its nights, a quiet stretch and foes ahead, picked in turn |
| Camp | 79 | seeds for #338's writer, never whole events: 29 signs, 22 dreams, 17 visitors, 11 companions |
| Rumours | 80 | true, half or false, and what is so. No reader yet |
| Shut ways | 12 | #459 (`shut-ways.md`): a place off the road with something in the way, three honest ways past, and the place behind it. No reader yet |
| Things | 89 | plain, treasure, or gear by its SRD key; no price |

`Settings` says where a row fits (empty: anywhere); `Needs` marks the few rows that need magic, gods or a harsh tone in the world (`Harsh`: people in chains, poisoned or forced from their homes, or the dead laid in the street; on threats only). `PlaceKind` goes when `World.PlaceKind` is in v2.

## How they were made

Eight writers, each from another seed (trades, weather, water, law, custom, animals, family, crafts), drafted 2,800 rows. Two other readers scored every row and grouped those alike in shape;
an editor kept about a third; one more read across the tables. A second round added 53 bolder rows. Two fresh readers then read the kept tables, and I took out all rows that both called
unclear, stock or empty, and one of most pairs that both called the same idea. The brief is `spikes/tables-364/brief.md`. **All of them are one model, so they share its taste.** Ryan is the first other reader.

**Threats got their settings on 24 December (#327).** Two labelled them apart: a session that knew which of #327's plans had failed, and a blind reader. A setting stays only where both named it (two rows were settled by hand). Twelve rows are new, six each for Under and Wild; the same blind reader read their last wording too, but for one reason (the moved stones). A gentle world with no magic and no gods keeps:

| City | Coast | Water | Farm | Mountain | Under | Wild |
|---|---|---|---|---|---|---|
| 13 | 22 | 18 | 33 | 20 | 13 | 13 |

A harsh world has 1 to 3 more in each. City, Under and Wild are the thin ones.

## How alike they are

- **In words** (`sameness.fsx`): two rows of a table share 1 to 2% of their telling words. No pair is over 25%, but for two pairs of very short manners.
- **As ideas**, by the two readers: of all pairs in a table, both called the same idea at most 0.34% (threats, 9 pairs) and in the camp none. After the last cuts nobody has read them again.
- **Two stories**, by simulation:

| Rolled | Stories that share any | Shared on average |
|---|---|---|
| 1 threat of 73 (before they had settings; now 3% to 8% in a gentle world of one setting) | 1% | |
| 6 wants of 83 (the first table of #327: 7 of 10) | 37% (100%) | 0.4 (4.9) |
| 6 names of one sound | 6 to 8%; #327's mark is 10% | |
| 5 stops on the road of 121 (before #461) | 19% | 0.2 |
| **14 places, in a world of one setting** | **nearly all** | **3.9 to 5.4** |
| 14 places, in a world of two or three settings | nearly all | 2.3 to 3.0 |

**Places are still the weak table.** To share fewer than one, a setting needs about 200 rows. Until then code should leave out the places of the player's last stories.
Known habits of the whole set: two people who each claim one thing, graves, tolls, ferries and tax clerks. Code should not roll two rows of one story that share such a word.

Nothing here shows that the stories get better. That needs a run by whoever wires a table in.
