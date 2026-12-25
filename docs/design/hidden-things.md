# What a place hides before the party comes (#501)

25 December 2026. Paper and offline counts (`spikes/hidden-501/`); no model call of the game, nothing built.

**In short.** Code gives each place a small set, picked from a hand-written row: one hidden thing and four traces, all left by one person for one reason. When the party looks, one closed question says what *kind* of
thing they look for. Code then decides if there is one, if it needs a roll, and which it is, and hands the writers one finished sentence. No model writes or chooses a find.
**It can answer about half of all looks.** The other half ask about the view, the way on or the building, and stay with #500.

## 1. What the saved stories say

323 stories of 22 to 25 December, 4,146 pages out of a fight (`count.fsx`), most of them played by bots or with lines written beforehand.

| | | So |
|---|---|---|
| Pages with Perception or Investigation rolled at the **start place** | 690 of 1,243 (56%) | the start needs its set most, at page 0 |
| Places looked at that are looked at **again** | 301 of 416 (72%); 3 such pages a place | one hidden thing is used up at once |
| First arrivals at a place that was in the world before that page | 135 of 299 (45%) | "before they come" often means: behind the page that brings them |
| Won looks on which the page made a new thing | 303 of 718 (42%) | finds are made up today |

**What do players look for?** One blind reader, the 39 looks of #481's exploring stories (`looks.tsv`):

| Looks for | Looks | Answered by |
|---|---|---|
| anything ("anything curious along the cliff") | 8 | any find |
| a **kind**: writing, tracks, work by hand, how people lived here | 11 | a find of that kind only |
| an earlier find, closer | 1 | the find's second layer |
| something definite: a view, a way up, the depth, the age of damage | **19** | nothing hidden. #500's plain sentence, or a won roll as today |

This agrees with #500, where details made beforehand were "true and beside the point" and left 9 of 14 looks empty. So the set is made of kinds, and it does not pretend to answer the last row.

## 2. What code rolls

**One row is one person's visit.** The rows of `Things.fs` (#364, 89 of them) already hold a thing, who left it and why. Each used row gets new fields:

| Field | Example (written for this page, on the row of the silver snuffbox) | DC |
|---|---|---|
| Thing (there now), and a spot | a silver snuffbox engraved with thanks for saying nothing; behind a loose stone | 15 |
| Writing | the same four words, tried out on the wall with a nail: "I saw nothing, sir" | 10 |
| Tracks | one pair of good shoes, up to the wall and back, many times | 10 |
| Work | the stone has been cut smaller, so that it slides without a noise | 10 |
| Life | a cushion, and the crumbs of a great many lunches | 10 |
| Closer, for each | inside the lid, a second name, scratched out | no roll |
| Why (there now as `Past`) | a court usher was paid to keep quiet; his daughter would like to know by whom | never told by a look |
| Leads | whom or where it concerns: a trade, or a kind of place | |

- **One author writes a whole row, for the kinds of place it suits.** #275 showed that ready-made scenes with gaps to fill do not fit the story, so there are no gaps but `{person}` and `{place}`.
- **How much:** the start and a real destination get the whole set. Passing ground (a stair, a ledge) gets two traces and no thing.
- **Worth:** at most half of what one page may give, and one treasure a place. Code sets it. No powers.
- **A place with a trouble (#272) gets no row.** The trouble's `Shown` and `Really` are its set.
- **Not reused:** `Secrets` ("hid {thing} at {place}") needs a real person to own it. That comes with #327's people. The 27 finds of the road stay on the road.

**When.** Code only, so no wait: the start behind page 0, any other place behind the page that makes it. The seed is the story's and the place's, so the order of travel changes nothing. Rows of the player's last books are left out.
A story saved before this gets its sets on its next page.

**How it bears on something else** is `Leads`. In the first slice it is only words in the closer look. Later, once the thing is found, code makes that person real at a place nearby, and they can want it back: a reason to go somewhere, with no clock.

## 3. How a look finds it

1. **One closed question, for a look only,** after the Interpreter: *what are they looking for?* ANYTHING, WRITING, TRACKS, WORK, LIFE, FOUND (closer at an earlier find), OTHER. It does not see the set, so it cannot give it away, and it can be
   tested without a world. I would not add this to the target question (#135): its sets are measured, and its answers are the things in plain sight.
2. **Code decides:**

| Answer | Of that kind there is | Then |
|---|---|---|
| a kind, or ANYTHING | something unfound | roll against its DC; ANYTHING meets the easiest one |
| the same | nothing, or all is found | **no roll (#403)**: "there is no writing here, you are sure", and something plain |
| FOUND | | no roll: the closer look |
| OTHER | | as today, and #500's note if it fails |

3. **A won look:** code records the find as an event, makes the thing if it is one, and gives both writers one sentence that the page must tell: "They find: ...". The Resolver may not put another find in its place.
4. **A failed look:** #500's plain sentence, and no hint. The piece stays.
5. **A second look agrees with the first,** because a found piece is a fact in the state and an unfound one never changes. Nothing found is taken back (#499).

**The model never reads an unfound piece.** It is in the state, but in no request, on no map and in no answer of Ask the DM. The DM screen shows it behind the spoiler toggle.

**The dice give something away:** no roll means that nothing is there, so a failed roll means that something is. With no clock, a player could try until they win. My proposal: each hero has one roll for a kind at a place until the
party has had a long rest. This is Ryan's choice (section 6).

## 4. Beside the other tickets

| Ticket | Border |
|---|---|
| **#500**, failed looks (a58da7cc) | It owns what a failed look and an OTHER look are told. This lands after it and uses its sentence. It also gives #500 what its section 9 lacked: code that knows that nothing is there |
| **#486**, clues that heal (81bc27bb) | **An unfound piece is one more carrier on its list:** "a writing hidden at the mill". The clue then replaces that piece's words, at DC 10. Its kind is known, so the look question finds it, and code marks the clue found with no clue question. Two rules: a found piece never becomes a clue, and a place where all is found gets no new piece. A missed roll must not end an act, so at most one of the three clues is hidden like this |
| **#469**, the act's place (7b1623e6) | It owns which place and how far. That place gets a set like any other. A piece may name the place only as a clue of #486's; `Leads` never does |
| **#336**, events at places | Parked, and it stays so. It failed because Core has the party somewhere that the page does not (25 to 39% a page after a move, #435). A find suffers less: the player has just looked, and its words name no place. The set may then belong to the wrong place, and that is accepted |
| **Today's clues in the notebook** | 813 of the 1,243 look pages (65%) had one on offer. In the first slice nothing changes for them, so a page may give both |

I have read these sessions' pages. None of them has answered this one yet.

## 5. The smallest first slice

Twenty-four rows with traces, written by hand; the start and every place the party stands in; the look question; finds, closer looks and "no roll". **Not in it:** clues in pieces, people made from `Leads`, troubles, #327.

| Step | What | Marks, set now | GPU minutes |
|---|---|---|---|
| **0. Rows** | 24 rows, each beside a saved story's place picked by code; two blind readers | belongs in this place **and this story**: 20 of 24 for both. Two traces and the thing plainly come from one person: 20 of 24. If it fails, stop here | 0 |
| **1. The question** | wording on the 39 lines; then 60 fresh looks, labelled first by two readers, asked once | right on 51 of the 60. A definite question taken for a search: at most 3 | 5 |
| **2. Pages** | 48 saved looks, head against new: 24 won, 8 closer looks, 8 second looks of another kind, 8 with nothing left. Two blind readers | the find is told: 22 of 24. Another find in its place: at most 1. It disagrees with the first find or the page before: 0 of 16, and no more than head. "Nothing" is told as sure, not as mist: 7 of 8. A hint of an unfound piece: 0 | 12 |
| **3. Stories** | 6 exploring stories of 12 turns, head against new, #358's sheet, two blind readers | would play on: at least 0.5 over head. Dropped: at most 0.3 over head. Clues found: no fewer than head | 35 |

**About 52 minutes in all, and `compass` may need recording again.** The times are estimates from #500's and #481's runs. Head is v2 with #500 in it, or the two cures cannot be told apart. Six stories against six show only a large change.

**What I expect:** step 1 passes. Step 0 is the real test, since #275 failed on "belongs in this story" (6 and 8 of 15). A find of a passer-by asks for less than an obstacle in the main plot, but nobody has measured that.

## 6. For Ryan

1. **May a hero look for the same kind of thing only once until a long rest?** I advise yes. The other way is to try as often as one likes, and then the roll means little.
2. **May most finds have nothing to do with the main story?** I advise yes: it is what makes the world larger than the plot. The cost is that a reader may call them dropped threads until `Leads` makes people real.

**Least sure of:** whether a small find by a stranger makes anybody want to play on. In #481 won looks already gave something on 23 of 26 pages, and those stories still got 2.25. This makes finds true, lasting and connected, which is not the same as making them exciting.

## 7. Limits

- The 39 looks are one author's lines, and one reader (a model) labelled them.
- The counts take every Perception or Investigation roll as a look. Many are not searches ("we sit down and wait"), so the need is smaller than 1,243 pages.
