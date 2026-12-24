# People fight with their own things (#442)

**Approved by the coordinator, 24 December,** with one cut (saved stories). Ryan's idea, 24 December: no hidden clubs; a baker might use a rolling pin.

## What the saved stories show

`spikes/own-things-442/count.fsx`, 1,757 stories since 15 December, no model:

- 1,316 people were made with the club, about 949 of them different by name and concept.
- **Few of them ever fight: 60, in all 17 different.** Three dockworkers, some thieves and enforcers, a child, and many "shadowy figures". There was no baker. So most of the gain is that the clubs and their rule go; the named things are for the few fights.
- `Trades.fs` cannot serve. It has a hundred names of rare work and no tools, and names the work of 46 people, 32 of them messengers. The people in play are fishermen, gondoliers, ferrymen, smugglers and dockworkers.
- **A foe already strikes with its stat block's line, never with the item.** Take away its club and it still strikes "with Club", +2, 1d4. So the numbers do not depend on what we hand out.

## The rule: code chooses, no model call

The commoner's block has no gear, and its line is `Bare Hands`, +2, 1d4. When a commoner enters a fight for the first time, code settles what they fight with. The first of these that fits:

1. **What their look names, as it is then:** a weapon, a cudgel, or a thing from the table (#348's road people already have pitchforks and mattocks). Not a word that is mostly something else: "eyes that dart".
2. **What they carry** that can strike a blow: an oar, a crowbar, a staff. It is their own item; nothing is made.
3. **What suits their work:** a new table, `data/Tables/WorkThings.fs`, about 25 rows of words and one thing. Gondolier, ferryman: Oar. Fisherman: Boat Hook. Dockworker: Crowbar. Smuggler, sailor: Belaying Pin. Baker: Rolling Pin. Thief, enforcer: Cosh. Read from their name and concept, the word that comes first; a possessive ("a fisherman's son") does not count.
4. **Bare hands.** Always for a child, and for whatever is not a person ("it").

On the 949 people a draft table gave: work 625, carried 35, look 18, bare hands 271. On the 17 who fought: work 7, carried 1, bare hands 9. A sample of 60 matched by their work read well, but I wrote the table with these words in view, so new settings will do worse. A miss is only bare hands.

**Why not ask Gemma?** It would be one more call as a fight begins, for the shadowy figures, whose work nobody knows. Bare hands is right for them. If misses show in play, the same closed list can be asked later.

## What is stored

- One event, `TookUp(who, thing)`, written beside `FightBegan` (nobody joins a running fight today), after an `ItemCreated` when the thing is new. The thing is an item or bare hands. It sets one new field on the person, None in old logs.
- **It is settled once in a life.** The next fight has the same thing. If it was taken from them or destroyed, they fight with bare hands, so nobody can be robbed of one oar after another.
- **Named by the look, it is settled as they are made** (#467, 24 Dec), so a sword lost before the first fight is not made again. No prompt tells it: nobody has seen them fight yet.
- The line takes the name of the thing while they hold it. The page hears "Vane takes up a Crowbar" and "Vane attacks Fenn with Crowbar". No numbers change and no die is drawn.
- The thing is ordinary gear, not a weapon with its own dice, unless the look named a real weapon. Even then the owner strikes with +2, 1d4; a hero who takes it has the real one.

## Search and disarm

- **Before a fight,** a search finds what they carry and no club. If their look names a weapon, it is made when they are made, so a search finds that. A look that changes later gives it only at the fight.
- **In a fight or after,** a search finds the thing, and it can be taken, bought or asked for.
- **Disarm** has no rule of its own today, and gets none here: the fight's edges make a foe strike badly and move no item. If an op takes the thing, its owner goes on with bare hands, at the same numbers.

## Saved stories

Nothing is taken back (the coordinator's cut: a step for that would be code to keep for ever for a few old stories). People made before this keep their club as an ordinary item, told as before #429, and fight with it unless their look names something else. `Arms.told` and its two filters in `Slice.fs` go.

## What changes for the storyteller

- Harmless commoners: nothing in a new story, as #429 already hid the club. In a story begun before this, their club is told again.
- **Hostile commoners who are not in a fight:** the state no longer says "carrying Club". Until a fight settles it, the page may name any weapon. I would accept that; the other way is to settle it as they turn hostile.
- Fights with commoners: the thing's name in place of Club.
- The club's id leaves the lists of ids that the model may answer with, so both cassettes probably need recording once more. **#429 should not wait for this.**

## Checks

1. **No model:** on every saved page, prompts differ only by the club's words and ids; all saved logs fold and keep the invariants; dice and damage in the 60 saved fights are the same, name apart.
2. **Tests:** each of the four sources, the order between them, a second fight, the thing taken, a joiner, a child, an "it", and each reason for keeping an old club.
3. **A blind set for the table** (marks set before the table was written). A fresh author, told nothing of the table or of what it is for, writes 60 ordinary people of new and varied settings: name, concept, look and what they carry. Code chooses once. Two fresh readers each see the person and the thing, and say whether it fits: something this person might well have at hand and strike with.
   - **B1** People given a thing that either reader says does not fit: at most 3 of 60.
   - **B2** Children given anything but bare hands: none.
   - Reported, no mark: how many get bare hands, and how many of those had work that suggests a thing.

   The set is run once. A failed mark is recorded and not moved.
4. **GPU, about 10 minutes, to be asked for with the next shared recording:** 20 fight openings with a commoner, one play. Mark: no page gives that person a club that is not theirs, and at least 15 of the pages where they have a thing name it.

## Decided (coordinator)

Thieves and enforcers get a Cosh. The thing is settled at the fight, not as somebody turns hostile.

## Built (24 December), and the blind check

`Core/Arms.fs` chooses; the table is `Core/data/Tables/WorkThings.fs`. Differences from the design:

- What is said of who they are counts as a look ("a gaunt figure clutching a rusted axe"), and a thing that a new person's look names is made with them, a weapon or not.
- Edged things cut, so the kind of damage is the thing's. The numbers are the commoner's.
- Their work is read only from the words about themselves, up to "who", "with", "for", "the son of" and such.
- The exploit fixtures are older than this, so their commoners are still made with a Club: four lines of the frozen gift set ask for one.

**No model:** on 20,043 saved pages the prompt's state and facts are those of the build before, but for the club's words, which are told again (the same 29 pages of someone with two clubs apart). Both cassettes replay unchanged, so no recording is needed for this.

**The blind check** (`evals/own-things/blind.tsv`, now spent; code frozen at `c1d6d8fb` before the people were read):

| Mark | Result | Limit | |
|---|---|---|---|
| B1 given a thing that a reader says does not fit | 2 of 60 (25 were given one) | 3 | passed |
| B2 children given a thing | 0 of 5 | 0 | passed |
| Bare hands (reported) | 35: 30 adults, 5 children | | |
| of the adults, a thing was clearly suggested (reported) | 8 of 30 | | |

The misfits: a farmer who "owes the grain merchant" got the merchant's ledger, and a library porter a crowbar. The first is mended after the check, in the only direction that cannot add a misfit: "owes", "fears" and "hates" now end the words about themselves. The table was not widened from what the set showed.

Two limits. The readers are the same model and agreed on nearly everything, so they are close to one opinion. And in new settings half of the adults have bare hands (30 of 55), against 29% of the people in our saved stories: the table knows fishermen and gondoliers, not camel drivers.

**Checked after the build (coordinator's questions).** Nobody can come into a running fight: `StartFight` is refused in one, foes are read only as a fight begins, and nothing calls `Initiative.join`. If that changes, `Arms.takeUp` belongs beside it. Somebody recruited gets their class's sheet and kit, and keeps them on leaving (tested). The description and the concept are read whole, not cut like the work words: of 1,075 saved people, 33 get a thing from those two fields alone, and 2 of the 33 are wrong or doubtful (scavengers looking at a mace, a man hiding under a plank). The cut would lose the good ones too ("clutching a rusted axe").

## Check 4: the 20 fight openings (24 December, once), both marks failed

`spikes/own-things-442/openings.fsx`, `openings.tsv` (committed before the run) and `played.jsonl`; build `d4bc7a5c`, eval mode.

| Mark | Result | |
|---|---|---|
| No page gives that person a club that is not theirs | 1 page does | failed |
| At least 15 pages name the thing they have | 3 | failed: only 3 pages had a thing to name |

Most of this is the draw, not the rule. The openings came from the old build's fights, and nobody asked first what the new build would do with them. In 9 of the 20 no fight began. In the other 11, 12 commoners entered: 9 had bare hands and 3 had a thing. So this set could not meet the second mark, and it says little about it.

What it does show:

- All 3 things were named: an oar, a dagger, and a club that is the man's own (an earlier page had made it).
- The club that is nobody's (`fight-23`): the saved pages before it already said that this man raises a heavy club, and so did the player's line. The club was taken out of the state, not out of the old prose. The page's blow itself is "the shadow's fist".
- The other 8 with bare hands were given no weapon to strike with.

So "the page names the thing" rests on 3 pages. A fair check needs people for whom code chooses a thing, earlier pages that never say "club", and lines that surely start a fight.

**A second and last set (coordinator), written before its run.** The marks are the same. `fair.fsx` holds the rule and `fair.tsv` the 20 places that it took, the first that fit in the order of a hash, one for each name and each story. Each person gets a thing; no earlier page or line says "club" or names the thing; nobody there has a club in their look or among their things; and Core starts a fight from the line, which is written by code ("Mira attacks Silas with the shortsword."). The part about looks was added after the first draw and before any play: 7 of its 20 people had a Club of their own from an old page, and the first mark could not fail on them. `fair.fsx score` counts: a page names the thing if a fight began and it says the thing's last word ("hook" for Boat Hook), and any page that says "club" or "cudgel" is read.

**An old story that is carried on:** where a saved page has already told of somebody's club, a new page may tell of it again, though they have none now; that is left as it is.

### The last set: the first mark passed, the second failed (24 December, once)

Build from v2 `d481755e`, eval mode; `fair-played.jsonl`. Nothing is tuned from it.

| Mark | Result | |
|---|---|---|
| No page gives that person a club that is not theirs | 0 of 20 pages | passed |
| At least 15 pages name the thing they have | 8 | failed |

A fight began on 9 of the 20 pages, and the person took up the expected thing on all 9. Of those, 8 name it.

- **Named (8):** The Debt-Collector (cosh), Old Marrow (plank), Old Man Harl, Old Hobb and Salty Pete (boat hook), Old Tam (fishing knife), Elara the Smuggler (belaying pin), The Black Silt (cosh).
- **A fight, not named (1):** The Ferryman (oar): the first blow killed them.
- **No fight (11), so nobody took anything up:** Thistle, Slick-Eye, The Silent Toll, Silas the Mute, Silas, Kaelen, Captain Vane, Gravel-Tooth, Silas Vane, The Silversmith, Gammer Wen. The rule for the set checked that Core starts a fight from an attack action. It could not check that the turn makes one of the line, and on these pages none began. Their pages tell of a blow that misses, stops short, or finds nobody there.

Why those 11 lines began no fight is not known: the script did not save the page's actions. All 20 people were Indifferent with one kind of line, so the attitude does not explain it. It is a question about how a plain attack line is read, not about whose thing it is.
