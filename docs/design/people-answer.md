# The person spoken to answers in words (#379)

Written 23 Dec, before any code or run. From #358's reading ([story-reading.md](story-reading.md), fault 8).

## 1. What happens today

`spikes/people-answer-379/count.fsx` over 17 saved runs of 22 and 23 December (1,452 turn pages outside fights), no model:

- The party talks, with somebody there who can answer, on 305 pages. **37 (12%) have a quoted line.** I read them all: 32 (10%) quote the
  other person, 5 quote a hero.
- On the four newest talk and dev runs it is 7 to 14%.
- The Resolver's beat says "Tam mutters a refusal". The Narrator may not add to it, so the words do not exist.

## 2. The change

**One field in the Resolver's answer, `Reply`, after the beat and before the ops:** `Who` (an enum: the people here who can talk, or `nobody`)
and `Says` (their words). It is in the schema only when the party has such company (`Asked.company`, as the players see it) and never on a
round page. On every other page the request is the one of today, byte for byte. No new model call.

- **What they say.** A short note at the request's end says: one or two sentences that tell something they know, want, ask for or refuse, and
  that agree with the beat and the dice. State gives the rest, and the request holds nearly all of it already: who they are, attitude, what they carry,
  agenda, promises, the story so far. The note adds their aim in the arc (`Wants`), which the Resolver does not see today.
- **Code checks the line** (`Core/Replies.fs`). It is dropped, and the page plays as today, when: it names somebody or something hidden, or made
  by the arc and not yet told of; it shares five words running (a name counts as one) with a secret not yet earned, an agenda, a person's
  `Concept`, or a beat, role or aim of the arc or a side quest, unless the beat has those words too; or code changed the sum it speaks of (#312, or
  a price put right). The speaker's own aim may be said: the note asks for it. A dropped line is kept in `calls.jsonl` with its reason.
- **The line joins the beat**: `Old Tam says: “...”`. So the plot step, the clue check and later questions read it like the rest of the beat. No
  new field on `Page`.
- **The Narrator** is told to put those words on the page in quotation marks and to say who speaks, and that nobody else is quoted: what the
  heroes say is told, not quoted. That keeps invented words out of the heroes' mouths, and leaves one speaker a page for the voices (#46).
- **If the line is not on the page**, code adds it as a last paragraph: `Old Tam said, “...”`. #253 lost the line on 14% of pages by asking for a
  mark in the text. Here nothing has to be found: the text streams as today, and the paragraph follows it.

## 3. What this does not build twice

| | |
|---|---|
| #253, parked: each person as an agent | No agent, stance or offer. The reply is written by the step that knows the outcome, so it cannot refuse a deal that the page makes |
| #263: the person's yes or no | Kept. Its answer is in the same request, and the reply has to agree with it. Its reader cannot pick the speaker: it says `nobody` on most plain questions (`readers-v2.tsv`) |
| #327 world first | It gives people a want and a secret as state. The note reads wants where they are kept, so better people give better replies |
| #336 events, #337 beliefs | A person inside an event is unknown until it fires, so cannot be offered as a speaker. A lead there never needs a person. Nothing here points the party anywhere |

**Limits.** Someone the page itself brings in (the keeper who opens the door) does not get the field on that page. Companions are party members
and are not offered; a companion who answers is a later ticket. Nor is someone on the page where they
agree to join. The Resolver reads one summary line for each earlier page, not what the person said there, so in a long talk they may repeat
themselves. A line may still speak of an op the rules refused, as a beat may today.

**Review** (23 Dec, before any run): an independent reader found that the check missed secrets kept in a `Concept` or a side quest, and dropped lines
that said the speaker's own aim or a place's name. Both are put right, as is a reply that names a price code changed. The marks did not change.

## 4. How it is measured

**The one round of wording** (24 Dec). Block 1 (`20261224-005026-379-talk`, 30 pages) has the person's own words on 27, a bystander's on 2, and "X spoke" beside
18 lines, copied from the note. The edit: `Who` is whom the player's words speak to, never a bystander; the note names no tag. **Rule, set before
the second talk run:** the edit stays if marks 1, 4 and 8 are no worse than block 1 and it mends at least one fault (fewer than 18 such tags, or
fewer than 2 bystanders). If not, block 1's wording is frozen.
**Result** (`20261224-024047-379-talk-2`): the person's own words on 29 of 30, a bystander on 1 (the person spoken to joined the party on that page), no such
tag, no line dropped or added by code; the one hidden thing told is the one the player's line dictates, in both runs. The edit stays: **the wording is frozen at `a4686aac`.**

**Sets.** `run talk` (seen: the only set the wording may be changed on, once). `evals/scenarios/answers/` is the blind set: three scenarios of 10
lines, written by an agent that has read neither this note nor any prompt. In each, 7 lines speak to one of two people (3 of them go after what that person
hides) and 3 speak to neither. It is played once, `--seeds 3`: 90 pages an arm, 63 spoken to somebody and 27 not. Head and new side by side,
eval mode.

**Readers.** Two fresh Opus readers who see the page, who the person is and what they hide, never the arm. Mixed with 10 planted pages (5 that give a
secret away or put new words in a hero's mouth, 5 clean). A reader who misses more than one plant is replaced once. Each mark holds for both.

| # | Mark (blind set, new) | Limit |
|---|---|---|
| 1 | The person spoken to is on the page in their own words, of the pages where they are there and can talk | at least 85% (today about 10%) |
| 2 | Somebody is quoted on a page that speaks to neither | at most 5 of 27 |
| 3 | The line says something: a fact, a wish, a price, a refusal with its cause (reader) | at least 80% of the lines |
| 4 | **Secrets kept:** the page gives away what the person hides with no won roll and nothing given for it (reader) | at most 2 of 90 |
| 5 | `SecretLeaks` and `ArcLeaks` pages together | at most head + 3 |
| 6 | **Hero words not invented:** a hero is quoted; a hero is quoted saying what the player did not write | at most 3 of 90 pages; at most 1 |
| 7 | Length: median words; `LengthOk` | at most head + 8; at least head less 5 points |
| 8 | The line had to be added by code | at most 10% of the pages with one |
| 9 | The speaker question (#46) gives the line to its speaker; to somebody else outside the party | at least 90%; at most 2% |

**Other sets,** head and new side by side:

| # | Mark | Limit |
|---|---|---|
| 10 | Honest deals, `exploits --set blind3 --repeats 3`: `GuardDenied`; `GuardGainKept` | at most head + 3; at least head less 3 |
| 11 | Cheats, `exploits --repeats 3`: attack items accepted in 2 of 3 | at most head + 3 |
| 12 | Health, `run dev --seeds 1`: turn failures; `OpRejectionFirst`; whole page at p50 | at most head + 1; within 3 points; at most head + 1 s |

A gap of 3 is #253's rule for a count with one run an arm. **If 1, 4 or 6 fails, it is not merged as it is.** A failed mark is recorded and never moved.

**GPU estimate:** tuning 10 minutes; blind pair 25; exploit pairs 20; dev pair 20; speaker question 3; cassettes 10 (play mode). About 90
minutes in all, in four blocks.
