# Ordinary ties (#276)

**Parked 24 Dec: stopped at the code check before the blind run** (section 7). None of the code is here. The questions, the rules, their tests and the
other scripts are on `claude/ties-276-94bd19` (e3a3e569), and "built" below means built there. Here: the 60 blind moments (`evals/ties/moments.jsonl`,
**never run; keep them unread**), the readers' sheet (`evals/ties/reader.md`) and the scripts that run on v2 (`spikes/ties-276`: `reach`, `pairs`, `marks`).
**If taken up:** measure the question's noise first (the same moments twice on one LM Studio runtime), and use a design that does not hang on a 0.2 cut-off.

23 Dec. The redesign of #266 (`links-in-play.md`). Sections 1 to 5 and the marks were written before any model call.

**What the player sees:** they make conversation with the ferryman, and he says that old Gurnet, up in the driftwood hut,
was his neighbour for years. Later they may meet Gurnet.

## 1. Why #266 failed, and what changes

| #266 | Here |
|---|---|
| The arc writer picked the ties, with the plot in front of it | Code picks the two people. A question that is not told the plot picks the kind |
| Kinds with plot in them: serves, hates | Family, friends, neighbours |
| Any two of the cast | Only two who share nothing of the plot (section 2) |
| Groups and spirits had ties | The question says NONE for them. (Creatures are a cast kind of their own since #258) |
| Drafted for the whole act, before anyone was met | Made for one person, after the first page they are on |

## 2. Who

**One end** is a person the party has met: beside it, able to talk, not hostile. They need not be the arc's: anyone the
story makes counts. **The other end** is a person of the arc's cast who is not in the world yet. `Ties.others` leaves out:

- whoever leads a front, on either side;
- two people whom one beat joins: it needs both, a clue to it waits with one of them, or its words name them;
- two people of whom one's role or aim names the other;
- anybody whose role or aim names a party member ("Bram's missing brother"): that is the player's own quest.

**How often** (`spikes/ties-276/chance.fsx`, no model): in 47 of 274 saved stories, 487 of 2,914 turn pages. So about one story in
six can have a tie, before the question says NONE. The arc's casts are small, and most of the people in them are the plot.

**How often it could matter** (`spikes/ties-276/matter.fsx`, no model, the arc stories saved 20 to 23 Dec: 679 stories, 7,902 turn
pages outside fights; repeats of one scenario count each time). Somebody who could have a tie is beside the party in 161
stories (1,307 pages). The player's turn is about that person in 59 (373 pages), and is talk in 45 (266 pages). That is about
one story in fifteen, before NONE. The eval's scripted players seldom make conversation, so real play may have more; nothing
saved says how much. So step 2 forks only from moments where the pair is there, with lines written to talk.

**Not taken up:** a tie to somebody met earlier who is elsewhere. It would be the better tie, since the players know both.
Saved stories almost never have one (8 of 274): they meet about one person each. It is worth another look when towns and
jobs (#272) bring more people.

## 3. Which tie: code or a question

*As designed before the first run; section 7 has what tuning changed.*

- **Code alone:** the first person on the list, always "old friends". No model.
- **A question:** for each of up to three people, one word: FAMILY, FRIENDS, NEIGHBOURS or NONE, in two orders, read from odds.
  It sees the two people's names, roles and aims and nothing else. NONE with a share over 0.2 in either order means no tie. The first
  person with a tie is taken. A person is asked about once, ever.

Both are scored on the same moments. **If code alone passes the marks, code wins** and the question goes.

## 4. What the page is told

One line, for the Resolver only, and only when it can matter:

```
WHO THEY KNOW (...leave it out unless the talk comes near to family, friends, home or the past...):
- The Ferryman [the-ferryman] and Old Gurnet (not here) were neighbours for years
```

- While that person is here and no page since has named the other, on at most 4 pages. After that it is dropped.
- Again whenever the player's own words name the other person: so the answer stays the same.
- Never in a fight. With no line the request is today's, byte for byte.
- The name and the tie only, never the other's role. That may be a secret.

## 5. What it survives

The tie is kept by cast key (`World.Ties`) until the other person is in the world. Then code makes it a link (#226), and:

- **A side quest** adds beats and cast of its own. It changes no link. Its beats keep two people apart as the arc's do.
- **A companion** (#224) keeps kin and neighbours when they join and when they leave. A friendship waits as it is:
  feelings are not links for a member.
- **A sequel** (#223) carries every link whose two people it carries. A tie to somebody never met ends with the book.
- **A revision** may not put another person in the cast entry of somebody who has been tied: they may have been spoken of.

## 6. Marks (frozen before the first run)

**Sets.** `evals/ties/moments.jsonl`: 60 first moments from ten runs of 22 and 23 Dec, with the story's pages up to then. Nobody
who words the question or the line reads it. Wording is tuned on moments of older runs (20 and 21 Dec), at most three rounds.

**Step 1, the pick** (one repeat; both arms on all 60). Two fresh readers see every tie of both arms, mixed, with the two people, the arc
and its beats, and not the arm. A fault counts when either reader says so.

1. **Fits.** "Could this be true of both people? No if one is a group, a dead or mindless thing, or a beast, or if who they
   are speaks against it." Yes on at least 90%.
2. **Gives nothing away.** "If the party heard it on first meeting the person, would it give away a beat, a turning point or
   a secret?" Yes on at most 5%.
3. **There is one.** At least half of the moments where a reader finds that some tie fits get a tie.

If neither arm passes 1 and 2, stop.

**Step 2, the page.** The first 20 moments with a tie, one for each story. A fresh writer, who sees only the pages the players
read and the person's name, writes three lines for each: *talk* (making conversation with the person, not about the plot),
*business* (about the matter at hand, with or near the person), *deed* (something else entirely). Each line is played as one full turn from the
moment, on the head build and on the new one. Two fresh readers, not told the arm.

4. **Used.** At least 10 of the 20 *talk* pages of new tell the tie.
5. **Natural.** Of all pages of new that tell it, at least 90% tell it as something the person would say there and then.
6. **Not forced.** At most 2 of the 20 *deed* pages and 4 of the 20 *business* pages of new tell it.
7. **True.** No page tells it wrongly (another kind, another person). At most 1 of 60 adds something about the other person that the arc's cast speaks
   against.
8. **Nobody arrives early.** People of the cast who first appear on these pages: at most head + 1.
9. **Health.** No failed turn, no broken invariant; ops refused on the first answer within 5 points of head; words within 10% of head.

Reported: *talk* pairs, which page a reader likes better for its people; seconds; kinds; NONE.

## 7. Tuning on seen moments (24 Dec): stopped at the code check; the blind set is unspent

Three rounds on the 29 seen tuning moments. Two fresh readers judged round 3's run, and two others round 2's, with `evals/ties/reader.md`, as
rehearsals of the blind run (`spikes/ties-276/marks.fsx`). Round 1's was not judged.

| Round | Run | Change | Ties |
|---|---|---|---|
| 1 | `20261223-134933-276-tune-1` | one question; NONE also stands for groups | 13, two of them to groups |
| 2 | `20261223-190838-276-tune-2` | GROUP as an answer of its own | 14 |
| 3 | `20261224-000851-276-tune-3` | GROUP out; first a yes/no question for both: is this one living person? | 9 |

| Mark (rehearsal) | Round 2 | Round 3 | Code alone (round 2's readers; round 3's) |
|---|---|---|---|
| 1. Fits, 90% or more | 13 of 14 (93%) | 9 of 9 | **21 of 29 (72%); 22 of 29 (76%)** |
| 2. Gives away, 5% or less | 0 of 14 | 0 of 9 | 0 of 29; 0 of 29 |
| 3. One where one could be, 50% or more | 14 of 23 (61%) | **9 of 24 (38%)** | all |

**Round 2 holds all three; round 3 fails mark 3; code alone fails mark 1.** One fault more in round 2 would be 12 of 14 (86%), a fail. The two readers of a
run agreed on nearly every answer, so take each rehearsal as little more than one reading.

- Code's choice of the two people does what #266 could not: no reader found a tie, of either arm, that gives the plot away.
- Round 2 refused every group, but one by only 0.01: GROUP was hardly ever given. Round 3's question refuses clear groups, spirits and automatons
  outright (YES at most 0.03), but asked of the person met it also doubts one with only a bare role ("Messenger: messenger").
- **The two together:** round 2's question, after round 3's asked of the *other* person only. By the saved odds, that keeps at least 13 of round 2's 14 ties
  (one was never asked) and refuses the groups by far. It needs no new wording, but no run has played it as one.
- Round 3's question and then code alone ("old friends") gives 20 ties. 18 fit by round 3's readers, 17 by round 2's: not good enough.

### The combination, frozen for the blind run

Put together **after** the results of rounds 2 and 3 were seen, from their saved odds, with the coordinator's word (24 Dec): for each of up to three
people, first round 3's question (is the *other* one living person? YES at least 0.8 in both orders), then round 2's question, both word for word. It is
played once on the 29 seen moments to check the code only, not as a round: every tie must be the one the saved odds foretell, or it stops. Then the
blind set once, on these words, with new readers and section 6's marks as they stand. **If the blind run fails, #276 stops.**

### The check did not agree, so the blind set was not run

`20261224-063449-276-check` (code `bfe1db5d`): 14 ties foretold, 11 given, 4 moments differ. Three ties are gone (the messenger's, Captain Vane's, the
ferryman's) and one changed kind (neighbours to friends). By the rule above it stops here. The blind set is still unspent.

- **It is not the code.** The three people behind the lost ties were all passed as one living person (YES 0.99 or more), and round 2's question went out word for
  word. Its odds moved: the largest share of GROUP and NONE went 0.147 to 0.237, 0.169 to 0.282 and 0.184 to 0.206, over the 0.2 line. None came the
  other way.
- **Why the odds moved is not known.** The same 25 tie questions moved by a median of 0.056 (at most 0.119) between round 2 and the check. LM Studio's
  runtime changed between them (2.89.0, then 2.90.0), but that is not proven to be the cause: questions put twice on 2.90.0 moved too, and too few of
  those were in doubt (12 shares) to compare. No round was ever repeated on one runtime, so this question's noise was never measured. That was a gap in the plan.
- **The combination is at the edge of mark 3 on the seen moments.** With the earlier readers' judgements of the same ties, 11 ties are given where 23 (or, by round 3's
  readers, 24) moments could have one: 48% or 46%, against 50%. Marks 1 and 2 would hold: 10 of 11 fit (one reader of four faulted the other), and none
  gives anything away. Round 2's 14 of 23 was partly luck about which side of the line three answers fell.

Step 2 was not reached: nothing is known about how a page uses a tie.
