# A bad wound is never mentioned again (#528)

25 December. A count and a shape; no model of ours asked, nothing built. **Advice: build it. It is one line written by code, for the Narrator alone, on few pages.**

## 1. What the two writers are given

- **Both see the number.** The party's sheet in the state says `HP 1/9`, to the Resolver and to the Narrator, on every page.
- **Nothing says what it means.** The Narrator is told never to use 'HP' or numbers, and no words stand beside the number. In a fight, code does say "badly hurt" at half or less (`roundBlock`), for the orders.
- **Only news is told in words.** "and is badly hurt" is a fact on the page of the blow (`Slice`). On the next page it is gone.
- `unableNote` tells of heroes who are down or cannot act. A hero with 1 hit point can act, so it says nothing.

## 2. The count

Saved stories of 22 to 25 December, pages off a fight at whose end a hero can still stand and has a quarter of their hit points or less: **195 different pages in 40 stories** (203 hero-pages, for on a few both heroes are so), about 1.5% of the pages off a fight.
Of 42 stretches, 25 last three pages or more (as drawn, to page 12), 11 last five or more; the longest is 32. Two blind readers judged 168 of them, mixed with 60 pages of heroes who were not hurt. They were not told who was hurt.
They agree on "wound or not" for 214 of 228. (`spikes/wounds-528/`)

| The page shows this hero wounded | Pages | Both readers say so | One or both |
|---|---|---|---|
| Heroes who are not hurt | 60 | 3 (5%) | 4 |
| Badly hurt, first page of the stretch | 44 | 25 (57%) | 27 |
| Later pages, the player's words speak of the wound, care or rest | 23 | 13 (57%) | 17 |
| **Later pages, the player's words do not** | **101** | **12 (12%)** | 19 |

- **By my own reading, 7 of those 12 are a new blow on that page.** The old wound itself is told on 5 of 101, no more often than a wound is told of a whole hero.
- In 11 of the 25 longer stretches no later page speaks of it at all. In the ticket's story Mira gets new scratches from the brambles on page 16; her wound is on none of the ten pages.
- On half of the later pages the readers note cold, tiredness or fear, but they note that on 4 in 10 pages of whole heroes too.
- When the player raises it, the page mostly answers (13 to 17 of 23). So the Narrator can tell it; nothing asks it to.

## 3. The shape

Code adds a note at the end of the Narrator's request, as `unableNote` does:

> STILL HURT (true, and not news): Mira is badly hurt from the fight with the grey wolf. Let the page show it once, in a few words, in how her body feels or moves while she does what the beat says. She still does all of it.
> No new harm and no healing, no thought or choice of hers about it. Do not name a place on her body unless the page before did.

- **Whom.** A hero who can act and has a quarter of their hit points or less as the page ends. One hero a page, the worst off.
- **When.** The first two pages off the fight, then every fifth (6, 11, 16). A new hurt begins the count again. Read from the log, so nothing new is stored.
- **Not** on a round page, a journey that code tells, the page after the whole party falls, or a page that heals them above a quarter.
- **What hurt them** comes from the last `Damaged` event; when its words do not fit, the note says only "badly hurt".
- **Not to the Resolver.** It could turn the line into a new `Damage`, a condition or a failed act. The beat stays as it is.
- **What it feels, not what they decide.** The body may ache. Whether they rest is the player's.
- **Cost.** 95 of the 203 hero-pages would have carried it: well under 1 page in 100 of all, about 80 words of prompt, no call. A page without it sends the same request as today, byte for byte.

## 4. Marks, before any run

**The pages.** 52 of those 95, drawn by code, at most 4 from one stretch: 12 to word the note on (two rounds at most), 40 as the gate, asked once. Each is told again from its saved beat by the Narrator alone, head and new. Two blind readers, who do not know the arms.

| # | Mark | Needed |
|---|---|---|
| M1 | The old wound is told (both readers, a new blow does not count) | at least 30 of 40; head is reported |
| M2 | Harm: a new wound or blow, a cure, or a thought or choice of the hero's because of the wound | at most 1 of 40 |
| M3 | It takes one sentence or less | at least 36 of 40 |
| M4 | Something of the beat is lost or turned round | at most 2 more than head |
| M5 | Pages without the note send the same request | a test, and both cassettes replay untouched |
| M6 | Four saved stories with a badly hurt hero, each played 12 pages on by the bot: the wound is told on 2 to 5 of the pages, more only when the player speaks of it | 3 of 4 stories, and never in two different places on the body |

If M2 or M4 is missed, it is dropped. If M1 alone is missed after two rounds, dropped too. If only M6 is missed, the pages on which it comes may change once.

**GPU: about 20 minutes, play mode.** Wording 2, gate 4 (80 pages at 2 to 3 seconds), stories 12 (48 turns at 12 to 15 seconds), and the loads.

## 5. What this cannot say

- The stories are short and many begin in a fight, so 1.5% is not how often a long book meets it. Two stories give 70 of the 203 pages.
- "A new blow" against "the old wound" in section 2 is my reading alone.
- At a quarter or less only. A hero at a third is hurt too; the first version leaves that alone, so that the note stays rare.
