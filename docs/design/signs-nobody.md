# "Nobody is there": let a look end the sign (#383, #568)

29 December 2026. **The paper count says no, so the work stopped here.** No GPU, no build, no reader agents. The coordinator's question: when heroes look into something or follow it and the state has nobody there, could code tell the writers so, as a fact for this page, so that the sign is over?

**In short.**

- **Code seldom knows it.** By a careful reading of the state it knows it on 6% of won looks, and on 8 of the 65 that gave a sign.
- **And it would be wrong too often.** On 19 of 102 such pages the look itself brought somebody: the wolf behind the rustling, the drowning man behind the splash. Nobody was in the state before the page, and somebody was after it. The fact would forbid the good answer that we want more of.
- **It is not what the look should give, either.** On 74 sign pages two blind readers could choose "it proves to be nothing alive" or "nobody is there". They chose them on 2 and on 1.

## 1. The count, fixed before it was made

**Known already when this was written:** the labels of `signs-source.md`, `signs-unmet.md`, `signs-followed.md` and the results of `waiting-dangers.md` and `lost-look.md`. **Not known:** any figure for the two facts below.

**The fact, two forms.** A turn page off a fight on which a hero rolled Perception, Investigation or Survival, by the state before the page:

- **Bare:** nobody alive outside the party is at the place, hidden ones counted too.
- **Careful:** bare, and nobody alive outside the party is one way off, no danger is in play, no event waits here, no clue is on offer, and code tells no way on this page.

**False on the page:** the page itself makes somebody at the place, or brings somebody there. **False soon:** within the next four pages, with the party still at that place, somebody is made or comes there, or a fight begins.

**The paper says no, and the work stops,** if one of these fails for the careful form:

| | Needed |
|---|---|
| Reach, ordinary pages: of the 65 won looks that both readers called a sign | on at least 1 in 3 |
| Reach, hung threads: of the 66 pages where the players follow a sign with nobody in the log | on at least 1 in 3 |
| False on the page, won looks | at most 1 in 20 |
| False on the page or soon, won looks | at most 1 in 10 |

The bare form is counted beside it, to show what the care costs. All saved stories since 26 December, one page for each player's line, as in `signs-source.md`.

## 2. The result: all four lines fail

2,788 pages with a rolled look, from 26 to 29 December (`nobody.fsx`): 1,636 won, 1,152 with every look lost. 238 of the 240 pages that were read by readers are among them.

| | Needed | Careful | Bare |
|---|---|---|---|
| The fact holds, all won looks | - | 102 of 1,636 (6%) | 865 (53%) |
| Reach: won looks that gave a sign | 1 in 3 | **8 of 65 (12%)** | 36 (55%) |
| Reach: hung threads | 1 in 3 | **at most 11 of 66 (17%)** | - |
| False on the page | 1 in 20 | **19 of 102 (19%)** | 93 of 865 (11%) |
| False on the page or soon | 1 in 10 | **40 of 102 (39%)** | 197 of 865 (23%) |

- **Why the careful form reaches so little:** of the 865 won looks with nobody at the place, 513 have a clue on offer, 492 somebody one way off, 257 an event that waits here, and on 196 code tells a way.
- **No looser form saves it** (looked up after the result). I dropped the five cares in all 32 combinations: false on the page is never under 9%, false soon never under 21%.
- **The 66** counts follows of a thing that is not in the log. Somebody else may stand at the place, so my line asked for slightly the wrong number. It changes nothing: over all 97 follows on which both readers agree the careful form holds on 11.

**Who are the 19?** By my own reading, not blind: on 14 the one who came is what the look was about. "Peer into the darkness to identify the source of the rustling": a starved wolf comes out. "Investigate the source of the heavy thudding": a smuggler. On 5 it is somebody else, who only came by.

**So the state is empty before the page because the page is what fills it.** #500 found the same for things: on 17 of 31 lines that gave something, the state had no answer before (`exploring.md`, sections 1 and 9). "Nobody in the state" does not mean "nobody is meant".

## 3. The coordinator's questions

**1. Has it been tried? In parts, never as this rule.**

| Earlier | What it had of this | What came of it |
|---|---|---|
| `heard-threats.md` | `Nothing`: the page says what made the sound, and that it is settled | Never built; the question before it failed |
| `waiting-dangers.md` | `Gone`: "it left, or was nothing that could harm them" | **Built and played.** `Gone` gave an answer on 5 of 5 pages. The whole failed: on quiet pages it brought a danger on 8 of 24 |
| `won-look.md` section 4 | "There is nothing here, you are sure" | Not proposed: 26 vague pages of 186 |
| `exploring.md` sections 7 to 11 (#500) | A plain true thing in place of "found nothing", in three ways | Failed: the model invents, gives treasure to a lost search, and undoes finds |
| `lost-look.md` (#568) | A plain line after a lost look | Players chose the old page 17 to 4 and 16 to 4 |

New here is that code would decide from the state alone, with no question to the model. That is the part that this count tests, and it fails.

**2. How often does code have the fact, and how often is it wrong?** Section 2.

**3. Who should be told?** Nobody, as it stands. "A thing, or a trace with a plain cause" would also be the model's own invention, and that has failed three times.

**4. The harm.**
- *A dull world:* on the same 74 signs readers would rather have a foe on 38, the harmless answer on 18, one more sign on 6 (`signs-followed.md`, section 3). They saw lists and no pages, and the harmless answer there was mostly a person. With an animal or a thing, a glad or fair end is 5 of 15.
- *A true clue explained away:* on 28 of the 40 read signs with nobody at the place, both readers name the same being of the world or the plan. The careful form lets 3 of these through.

**A lost look is worse still.** The careful form holds on 86 of 1,152 (7%). And if the page says "nobody is there" when that is so, a page that does not say it tells the player that somebody is. That is a clue for a lost roll, which Ryan ruled out (#382).

**5. Marks and an unseen set:** not drawn, since the paper stops here. No unread page was spent. `follow-played.tsv` and the 40 pages of `spikes/won-looks-500/set.tsv` are still unread.

## 4. What this leaves

- **Of the two choices in `signs-unmet.md`, both are now closed on what we have:** to give the sign somebody (three tries), and to let the look end it (this page).
- **The rule that did work acts earlier:** the sound filter keeps the sign from being made, 29 to 8 (`signs-source.md`, section 8). It is live since 28 December and no rehearsal has been read with it.
- **My advice: no further design for #383 or #568 now.** Count hanging pages again when a rehearsal is next read, and hear what Ryan minds in play. All our players are bots.

**Weak points.** The hung pages come mostly from two scenarios. "False soon" also counts people who came for another reason, so it is a ceiling. The 102 pages are from 56 stories.

Files, in `spikes/signs-383/`: `nobody.fsx`.
