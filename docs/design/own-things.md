# People fight with their own things (#442)

**Design, not built.** Ryan's idea, 24 December: no hidden clubs; a baker might use a rolling pin.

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

- One event, `TookUp(who, item option)`, written beside `FightBegan` or `CombatantJoined`, after an `ItemCreated` when the thing is new. None means bare hands. It sets one new field on the person, None in old logs.
- **It is settled once in a life.** The next fight has the same thing. If it was taken from them or destroyed, they fight with bare hands, so nobody can be robbed of one oar after another.
- The line takes the name of the thing while they hold it. The page hears "Vane takes up a Crowbar" and "Vane attacks Fenn with Crowbar". No numbers change and no die is drawn.
- The thing is ordinary gear, not a weapon with its own dice, unless the look named a real weapon. Even then the owner strikes with +2, 1d4; a hero who takes it has the real one.

## Search and disarm

- **Before a fight,** a search finds what they carry and no club. If their look names a weapon, it is made when they are made, so a search finds that. A look that changes later gives it only at the fight.
- **In a fight or after,** a search finds the thing, and it can be taken, bought or asked for.
- **Disarm** has no rule of its own today, and gets none here: the fight's edges make a foe strike badly and move no item. If an op takes the thing, its owner goes on with bare hands, at the same numbers.

## Saved stories

The log is never rewritten. At the start of the next turn code writes one event, `ClubTakenBack(who, item)`, for each person who still has the handed-out club: it removes the item and renames the line. Only people made by an old build have a line called "Club", so it can happen once for each and never to anybody new.

They keep it if

- they have fought (56 of the 1,316), since the page has named it;
- their look names it (33);
- it was given away, put down or changed by a later event (at most 62): then it is an ordinary thing of the story.

About 1,165 clubs (89%) go. Where an old page already told of a harmless person's club, the text still says so and the state does not. #429 has the same gap (five of its nine misses).

`Arms.told` and its two filters in `Slice.fs` then go. How it knows the handed-out club moves into the step that takes it back.

## What changes for the storyteller

- Harmless commoners: nothing, as #429 already hides the club.
- **Hostile commoners who are not in a fight:** the state no longer says "carrying Club". Until a fight settles it, the page may name any weapon. I would accept that; the other way is to settle it as they turn hostile.
- Fights with commoners: the thing's name in place of Club.
- The club's id leaves the lists of ids that the model may answer with, so both cassettes probably need recording once more. **#429 should not wait for this.**

## Checks

1. **No model:** on every saved page, prompts differ only by the club's words and ids; all saved logs fold and keep the invariants; dice and damage in the 60 saved fights are the same, name apart.
2. **Tests:** each of the four sources, the order between them, a second fight, the thing taken, a joiner, a child, an "it", and each reason for keeping an old club.
3. **A blind set for the table:** 60 people from new settings, written by somebody who has not seen it. Mark, set now: at most 3 get a thing that does not fit them. Bare hands is never a miss, and is counted.
4. **GPU, about 10 minutes, to be asked for:** 20 fight openings with a commoner, one play. Mark: no page gives that person a club that is not theirs, and at least 15 of the pages where they have a thing name it.

## To decide

1. **Thieves and enforcers get a Cosh?** I recommend yes: it is their own tool. It is also the nearest thing to a club here.
2. **Settle at the fight, or already when somebody turns hostile?** I recommend at the fight, as the ticket says.
