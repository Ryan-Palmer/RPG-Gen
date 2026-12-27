# The storyteller has a foe at the heroes that stands next door (#541, the cause)

27 December. Ryan asked: "Would another fix be preventing the storyteller attacking with foes outside the room?" Saved answers only; no model played, nothing built. Scripts, brief and verdicts: `spikes/outside-foes-541/`. The count that this starts from is in `next-door.md`.

**In short: yes, and it can be done where the fault begins. The Resolver writes its beat first ("a corpse lunges into the torchlight") and then names a place for the foe that does not fit it. One question about the beat alone, "is this foe with a hero, or somewhere else?", would reach 30 of the 39 acts if the model reads as well as the readers do. That is not tested. #541's rule stays behind it for the rest.**

## Who has it at the heroes first?

The 39 acts were aimed at 22 foes. For each foe two blind readers read the beat alone, and two others the page alone, for every page from its making to the act. They agree on 93 of 102 beats and 99 of 102 pages.

| | Foes | Acts |
|---|---|---|
| The **Resolver's beat** has it with a hero, on the page that makes it | 14 | **30** |
| Only the **page's text** has it there; the beat had it away (4) or the readers differ (1) | 5 | 6 |
| Neither, on that page: it is still coming, or the readers differ | 3 | 3 |

- **It is seldom an attack.** Before the hero's act the beat had an attack for 4 foes (15 acts), the page alone for 1 (1 act). The other 17 (23 acts) had only stepped into the light, blocked the way or turned round, and the hero struck first. So "the storyteller may not attack from outside" would miss most of them. The question must be about **where it stands**.
- **The foes truly next door:** the beat has 25 of the 27 somewhere else, by both readers. On 2 they differ. It has none of them with a hero.
- **So the beat already tells near from far,** and the place written after it does not. All 28 foes with the heroes since 24 December: the beat has 18 with a hero, 8 away, 2 not settled.

## Way 1: beat and place may not differ. One closed question

**Which wins:** the beat, when it has the foe with a hero. The page is told from the beat: all 14 struck foes above whose beat had them there were told there too (on one page the readers differ between coming and near). When the beat has the foe elsewhere, the place stands.

> *(the beat)* As this text ends, where is the Skeleton Guard? **WITH**: beside a hero, before them, or near enough to strike them or be struck in a step or two. **ELSEWHERE**: in another place, only heard, only watching, still on the way, or gone.

Asked once, in both orders, when a page makes a **Hostile** foe elsewhere: 74 of 10,349 pages. A sure WITH in both puts it where the party is, before the page is written, unless the encounter budget refuses that. No op of the model is refused and nothing is written again.

| | |
|---|---|
| **Mends** | at most 30 of the 39 acts (14 of 22 foes) |
| **Harms** | none of the 27 if it reads as the readers do; 2 are in doubt |
| **Costs** | two one-word answers on 1 page in 140; a small step in code |

**Would it fail as the danger question did?** That question asks for a threat, and something that scrapes on the stairs *is* a threat, so YES was a fair answer. Of the 13 foes next door that it was asked about, it said yes to 8. In 7 of those 8 both readers of the beat have the foe elsewhere. So the new question asks for the thing that we need, and of a text of three sentences and not a whole page.
**But this shows only that the answer is there to read, not that Gemma reads it.** The old question also had a rule that one far off or only heard does not count, and Gemma passed over it. Only a run can tell.

**A slow explorer:** more foes will stand here, as the beat tells it already. The danger step may then warn of them, and strike if nobody answers. That is why harm is the first mark.

## Way 2: tell the page's writer where the foe is

**Today it is told nothing.** Its fact line is "Skeleton Guard appears: (looks)", with no place. The state above it lists the guard under another place, and nothing says that he cannot reach anybody.

| | |
|---|---|
| **Mends** | at most 6 of the 39 acts: those where only the page brought the foe near |
| **Harms** | none of the 27; it may keep 2 of them away whom the page brought near |
| **Costs** | one line of code; about 1 page in 100 reads a changed fact (103 pages made somebody elsewhere) |

On the other 30 acts the fact would say the opposite of the beat. By #544 the page then follows the beat, and the next page follows that page. So alone it is weak. Behind way 1 it is true each time, and could follow later.

## Way 3: the prompt or the schema

**The Resolver is not told.** The prompt says only that Place takes "here" or a place's id. Nothing says that a foe elsewhere cannot be struck and cannot strike. It writes the beat before the ops, so it knows at that moment what it told.

| | |
|---|---|
| **Mends** | not known; it can hardly be more than way 1's 30, since the same beat is the ground |
| **Harms** | not known: a watcher in an alley may become "here" as well |
| **Costs** | every Resolver request changes, for a fault on 1 page in 200 or so: the labelled set, whole stories old against new, both recorded stories again |

A field for it in the schema costs the same, and changes the form that every page is written in. Not worth it while way 1 is untried.

**Seen beside it:** for 3 foes (1 of the 39 acts) the Resolver did write "here", but before the op that moved the party, so code left the foe behind. Way 1 asks about these too.

## The pick

**Way 1, on the page that makes the foe. Keep #541's rule behind it.** Even a perfect way 1 leaves 9 of the 39 acts (8 foes): the beat had the foe away, and the page or a later one brought it near. #541's rule takes those that are blows, costs no model call, and cannot start a fight by itself. So #541 need not wait for this, and this does not replace it.

## Marks for way 1, before any run

**The set:** the 60 pages of `spikes/next-door-541/marks.tsv` (1 to 23 December; 25 foes with the heroes, 24 next door, 11 not settled, read from the pages by blind readers). Their beats have not been read for this. The question is asked of the beat, 3 tries each; a foe counts as moved when 2 of 3 say WITH. Wording may be tried only on the pages of this count; then it is frozen, and the 60 are run once.

1. **Harm:** at most 1 of the 24 next door is moved.
2. **Catch:** at least 13 of the 25 with the heroes are moved. (Here the beat has 29 of 46 different ones with a hero, so about 16 of 25 is the most to expect.)
3. **The hunt's own page** (grey-bot 6): moved in 3 of 3 tries.
4. **Nothing else** (no model): only pages that make a Hostile foe elsewhere ask anything, and every other request stays the same.

If 1 or 2 fails, nothing is built. **GPU: about 2 minutes** (the last run, 95 pages with more questions each, took 2.2).
If they pass, a second look comes before landing: about 10 of the moved foes played one page on, read for a fight that the player did not ask for.

## Limits

- "At most" means: if the model read as these readers do. They are one model with one brief; the players are bots.
- "With the heroes" was read from the page. On some, a hero had stepped into the next place while the log kept the party behind ("Pip steps into the stairwell"). There the foe is brought to the party; which of the two should move was not looked into.
- Only Hostile foes. One made calm (by the budget, #529) or neutral is not counted.
- Two windows: the 39 acts since 1 December, the 28 and 27 since 24 December. 4 foes are in both, so there are 46 different ones with the heroes, not 50.
