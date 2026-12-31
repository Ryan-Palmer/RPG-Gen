# Looks that stay, and a stair that is a stair

31 December. Three finds of a second evening played by hand. No model was used: counts on saved pages (`spikes/looks-and-roads/`), then code, each part with a test that was seen to fail.

## 1. A hero's look

The storyteller's answer wrote passing states over how a hero looks, such as being awake again. They stay on the sheet and in every later request, and each one asks for a new portrait.

- **Count:** in 94,025 saved pages the answers did this to members of the party (heroes and companions) 7,289 times, 4,182 of them different. I read 70 of those. None is a lasting change.
- **Now** (`Looks.dropRewritten`): the answer never rewrites a hero's look. The op is dropped with its reason on the DM screen, and asks for no repair. When a repair is asked for something else, a dropped look still weighs as an op that stood, so the choice between the two answers is as before.
- **What was lost and what was not:** the look that the player typed is kept apart (`Visual`) and was never changed; it draws the portrait. The line under the hero's name on the sheet, and "Now:" in the requests, are what was overwritten. A hero in a saved story keeps the last passing state there.
- **What the player tells the DM still works** ("Mira has a scar now"): that goes another way (`Ask`).
- **Lost:** a lasting change that the story itself makes, such as a scar. The player has to tell the DM.
- **Should a typed line change the sheet by itself? No, for now.** Of 20,416 different saved lines, the search for hair, beards, dyes, disguises and clothes put on picks 33 (`spikes/spoken-to/own-changes.fsx`), and none changes a hero for good: boots taken off, a mask, a helmet as a trophy. Most lines are scripted or written by a model, so this says little about real players. "For good" and "for now" look the same to code, so it would need a new question on the page, for a case nobody has met. Telling the DM adds it to the sheet today, and it is now the only way. Reopen when a player does it in play.
- **The player's own words may do it too** (hair cut off, a dyed cloak, a disguise): then the page tells it and the sheet does not. I searched the players' lines on the pages with a rewrite for such words (`asked.fsx`): 90 different rewrites, all read. None is such a change; the nearest is a dead guard's helmet put on as a trophy. But most saved lines are fixed or written by a model, so this says little about a person at play. If it is missed in play, that is the case to take up.
- A companion's look may still change, as they often join in a passing state.
- The rule that kept a spell just begun out of a look (`rehearsal-small.md`) is taken out, for this one covers every hero. A companion under a new spell is not covered any more; nobody has counted that.

## 2. The look of the dead

- **Count:** 25 different new looks for somebody who was dead before the page. About 5 belong to somebody else (the rage of a brute that the same page brought). The other 20 are mostly the body told again, with a detail or two.
- **Now:** all 25 would be dropped. A body that is burned or searched later keeps its first look. The look given on the page of the death stays, for that is mostly a good one (198 different).
- **Not mended:** a wrong look on somebody alive. Code cannot tell it from a right one.

## 3. A body that got up

A dead foe's body was made again as a living zombie, with a second set of the foe's gear, under "Dead" and a part of its name (as "Dead Wolf" beside a dead Lean Wolf, in a saved run). The rule against it compared whole names.

- **Now** (`Names.isBodyOf`): on a fight's page, a name that begins with a word such as "Dead" and has only words of the dead one's name is that body, and is refused as before.
- **Count:** five new people in the saved runs share only a part of the name. Four are such bodies. The fifth, "Drowned Corpse" beside a dead "Drowned Hand", is a new monster, and is still made.

## 4. The stair of 280 minutes

The stair was measured: seven miles of rough land, before the first page. The place had no words but its name, so the question of how long the way is had nothing to go by, and code rolled the miles for its answer. So a bound on the answer's own hours would not have helped, and none is built. Of 5,160 different walks (`walks.fsx`), 103 took two hours or more over a way without a length, and I read them all: nights in camp and waits for dark or dawn, a few trips over more than one way, and this stair twice. On 32 walks a length was written by the page itself: most are roadsides, which code makes, and eight are ways back that the answer's own miles measured, 1 to 3 miles. None is a stair.

- **Now** (`RoadStep.measureNew`): a way is not asked about when all that is known of one end is its name. It is a short walk of ten minutes.
- **Count:** 768 different ways had a length. Of those, 92 had 3 miles or more and an end known by its name only. Among them are a landing, a crevice, an alley and a scrap heap.
- **Lost:** a village known by name only is then ten minutes off too (about seven of the names sound like villages). Its road was a guess as well.
- **Not mended:** a story that is saved already keeps its miles. A place with a description can still be guessed too far: one of the evening stays seven miles off.

## 5. The recorded fight

Its answers rewrite a hero's look twice, so later recorded requests no longer matched. Four of the 161 requests were mended by hand, and a request that changes gets a new file name. In three, her line had "Now:" and the rewritten look, and has her own words again. In two (one of them also among the three), the rewritten look was a line of the facts, and is gone. No prompt's own words changed, and the recorded answers are untouched, so those four answers were given to slightly other requests. Nothing was asked of a model; the next real recording replaces this.

The sample heroes begin with a passing state ("soaked to the skin and grumbling about it"), which now stays. To change it means to record both cassettes again.
