# The bugs of the third rehearsal

30 December 2026. The 18 stories of `play-29` (build `14f4940e5`), one blind reader for each, with the game's log beside every page. No scores, and no gate. Files: `spikes/rehearsal/bugs.fsx`, brief `bugs-reader.md`, answers `spikes/rehearsal/readers/bugs-29/`.

The readers wrote 142 finds. They are joined below into 15 faults. For each fault I opened its worst pages in the log. **"Stories" counts the stories where a reader found it**, so it is a floor. A find that I did not open is marked with `*`. No fault here was played again on today's v2.

Story names: `bell-36`, `compass-36`, `bell-curious`, `compass-long`, `greyhollow-long`, then the seed.

| # | The fault | Stories of 18 | Worst cases (story, page) | Ticket |
|---|---|---|---|---|
| 1 | **The page and the log disagree on where the party is.** The page walks there and the log stays, or the other way round. Every later page, person and thing is then in the wrong place | 9 | compass-36 5 p20-29: ten pages on the jetty, the log in the Pine Woods, beside the two enemies they ran from. compass-36 1 p10-14. compass-36 2 p26-30: in the cave by the log, outside it on the page. compass-36 3 p24-25: Saltmarsh is reached and never shown. The walk is swallowed: bell-36 6 p3, bell-36 7 p3, greyhollow-long 1 p5 | #435, #574. #288's typed going may mend some of the swallowed walks |
| 2 | **One hero goes and the log moves both, or neither** | 4 | compass-long 2 p23: Bram lies in the surf, the log has him on the ledge with Mira. compass-long 1 p10: the unconscious man is moved too. bell-36 1 p24. compass-36 7 p32-35: Bram is on the beach on the page only | #435, #574 |
| 3 | **A hero takes a thing on the page and does not have it** (or has it when the page says that it was lost) | 8 | bell-36 6 p22: Fenn wins the roll and grips the icon, nothing in the log; p26: he loses the roll, the page says no, the log gives it. compass-36 6 p26 iron box. bell-36 7 p9 satchel. Papers picked up and read: bell-36 1 p10, bell-curious 1 p3, bell-curious 2 p8, bell-36 3 p32, bell-36 5 p11* | #450, #455 (parked until "finds go missing in play") |
| 4 | **A danger on the page that the log does not hold there.** It comes nearer for pages and never arrives. A blow at it is refused, and the page tells a miss | 5 | compass-36 7 p18-36: the horror steps on to the beach, the log keeps it in the woods; three blows refused. bell-36 3 p20, bell-36 1 p24-26: no such creature. compass-36 5 p34-36: a man who was never made. bell-curious 2 p22-24* | near #425; no ticket that I know of |
| 5 | **A won roll is told as a failure, or gives nothing** | 9 | bell-36 1 p34 (won Intimidation, "could not breach"), bell-36 2 p35, bell-36 5 p29, bell-36 6 p18 (23 against 10, "nothing but damp decay"), compass-36 1 p33, compass-36 5 p32, compass-36 7 p32 (won Medicine, he gets worse); compass-36 3 p36*, greyhollow-long 2 p12* and p20* | #303 for looks (it found almost none empty); no ticket for the rest |
| 6 | **A fallen hero is told wrong, and the player loses turns** | 2 | compass-long 2 p19-24: Bram has 2 hit points and is awake, and the page keeps him limp for five pages. greyhollow-long 1 p21: Pip at 9 of 11 "lies motionless"; p24: Hilde wakes on the page, the log has her Down | no ticket that I know of |
| 7 | **The man they came to help becomes an enemy, and a hero kills him** | 1 | compass-36 6 p10-11: Bram "tries to secure" Silas, Silas joins the fight as a foe, next page Bram cuts him down though the player wrote "then they ask Silas". The log pays experience for him | no ticket that I know of |
| 8 | **A plain act is refused for a wrong reason** | 4 | "Only magic could do that": bell-curious 1 p1 (look into the water), bell-36 2 p28 (search the chapel), bell-curious 2 p7 (watch the shadows). compass-long 1 p23: "there is no kaelen here to attack", though Kaelen is there and nobody attacks him; both heroes lose the turn in a fight | #129 for magic; `Targets.refusal` for the other |
| 9 | **A refusal is not told.** The page tells a try that failed, so the player tries it again | 7 | greyhollow-long 1 p19: Pip does not know Light, the page has the spell fizzle. compass-36 7 p24, bell-36 3 p20, bell-36 1 p26 (blows). bell-36 2 p28. compass-long 1 p23. greyhollow-long 2 p2* (no dagger) | no ticket that I know of |
| 10 | **People stay behind, or are in two places** | 7 | bell-36 3 p24: Ysolde leads Vane, who has the bell, to the tavern; the log leaves him, and he is never seen again. bell-36 7 p33: the guards take the informant, the log keeps him beside the party. bell-36 6 p4, bell-36 5 p19; bell-36 2 p11-16, compass-36 1 p7-9*, compass-36 5 p5* | #435 (`who-moved.md`) |
| 11 | **A dead man lives in the log, and a new man takes his place** | 1 | bell-36 5 p27-30: the man in torn livery comes to the market and dies there; the log makes a new man, alive, and keeps the first at the Customs House. On p30 a third man "in torn official livery" stumbles in | #563, #425 |
| 12 | **One thing is made twice** | 9 | compass-36 7: one sack becomes four. compass-36 6 p25: a second iron box. greyhollow-long 2 p14: a second chest and a second Scavenger's Cache. compass-36 2 p15-16: one parchment is a map and a parchment. bell-36 1 p33 ledger, bell-36 3 p28* purse, bell-36 7 p25 key, bell-36 2 p18* chest, compass-36 3 p22 linen | #450; mechanics sheet fault 29 |
| 13 | **A thing to find is made, and no page tells of it** | 3 | bell-36 2 p32: a won search makes a ledger, the page does not name it. compass-36 2 p14*, compass-long 1 p3 | no ticket that I know of |
| 14 | **To guard a fallen friend does nothing** | 1 | compass-36 6 p19-20: Bram stands between them with his shield raised, twice, with no roll; the captain strikes the fallen Mira with advantage and she dies | near #232 |
| 15 | **First aid heals a dying hero to full** | 1 | compass-36 6 p14: one Medicine roll of 12 takes Bram from 0 to 12 of 12; the page says that he is still weak | mechanics sheet fault 24 |

The order is by how bad and how often together, and it is my judgement. 7 comes before faults that are more common because it cannot be undone.

## The cause of fault 8

In all three cases the player typed a plain look. The Interpreter gave the second hero a purpose that nobody typed: "examine the water for magical traces of the vial", "scan the area for magical residue", "to sense any lingering divine or unholy presence". Then the no-magic question judged that purpose, and refused it. In each case it was the two heroes doing one act together.

## Left out

- **Mended since the build:** Bram struck and killed with no fight and no attack roll (compass-36 6 p29-30, #578).
- **Mended in part:** Hilde felled by stones (greyhollow-long 1 p20). #583 leaves only a healthy hero at 1 hit point, and she had 3 of 12.
- **By design:** a last wounded enemy falls when the fight is won (greyhollow-long 2 p23, #401).
- **Seen once and small:** the word slips, a crossbow that Pip does not own, a walk that takes one hour out and six back*, both heroes' acts lost on the page of a paid ransom (bell-36 5 p17), a hero's lantern that changes hands*.
- **Not found:** the dead who talk. **No story stopped for good.** The nearest are compass-36 5 p31-36* (the cave is never entered), compass-36 7 (fault 4), and bell-36 6 p34-36: Ysolde finds the way out, two pages later the page has no opening, while the log has two.
