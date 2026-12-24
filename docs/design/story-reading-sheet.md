# Reading saved stories: the sheet and the count (#358)

Written 23 Dec, before any story was read. It is not changed after the reading starts; a change of mind goes in
`story-reading.md` with its reason. No model runs on the graphics card: the readers are Claude subagents.

## 1. The stories

65 eval stories from the builds of 22 and 23 December (`spikes/story-reading/sheets.fsx` holds the list):

| Group | Runs | Stories | The player |
|---|---|---|---|
| long | `soak32-*` (6 stories, 60 turns each), `288-head1`, `288-head2` (12 stories, 24 turns each) | 18 | a bot that reads each page and answers it |
| short | `325-dev-new` (24), `281-dev-new` seed 1 (8), `297-combat-clear` of 23 Dec (9), `311e-talk` (3), `311e-lone` (3) | 47 | lines written beforehand, 8 to 12 turns |

- Left out: experiments (`288-place`), head arms of an A/B whose new arm is in, and the danger set (it goes on from
  other saved stories). None of Ryan's stories is read.
- All stories start from one of three worlds, with the same opening page for each. So a habit shared by many
  stories can come from the world as well as from the storyteller.
- In the short group the player's lines cannot follow the story. The reader is told so, and does not count it.

## 2. The readers

- Each story is read by two readers (A and B). Every reader is a fresh subagent that sees only its stories, this
  sheet's section 3 and nothing else: no build, run, ticket, other reader or expected fault.
- A soak story is a batch of its own; long stories go two to a batch, short ones four or five. A's and B's batches
  are drawn apart, by seed, so two readers share a story but not a batch.
- A story file shows what the player sees: their line, the dice, the page's words, and the changes on the heroes'
  sheet. It does not show the plan, the notebook or the Resolver's beat.

## 3. What the reader is told

> You are reading a storybook that is written by playing D&D. The player writes what the heroes do; the storyteller
> (a DM) writes the next page. Read each story from its first page to its last, in order, as the player who wrote
> those lines and wants a rich world, reasons to go places and people worth meeting. Judge each story alone.
>
> The file says who wrote the player's lines. If they were written beforehand, a line can miss what the last page
> said; that is not the storyteller's fault, but how the page deals with the line is. A story simply stops at its
> last page; do not count that. The dice and the sheet lines are the game's own.
>
> After reading a story, list its faults with the codes below. Use the code that fits best, and one code for one
> fault. For each code you use, give: `spoil`, how much it spoiled this story for you; `count`, on how many pages it
> happens; `pages`, up to 8 of them, each with a quote copied word for word from that page (at most 25 words); and a
> one-sentence `note`. Leave out a code you did not see. Do not look for a fault of each kind: a good story has a
> short list.
>
> `spoil`: 1 = I noticed it, no harm. 2 = it weakened a scene or pulled me out. 3 = it weakened the whole story.
> 4 = I would stop playing.

| Code | The fault |
|---|---|
| `ignored` | What the player wrote does not happen, or something else happens in its place, and the page does not say why |
| `puppet` | The page makes a choice, a speech or a feeling for a hero that the player did not write |
| `dead-end` | A try fails, is refused or finds nothing, and leaves nothing: no cost, no news, no new way |
| `contradiction` | The page disagrees with an earlier page (who, where, what, when) or with itself |
| `forgotten` | Something that should matter later (a threat, wound, promise, find, person) is dropped |
| `no-cause` | Something or somebody arrives, leaves or changes with no cause a reader can see |
| `against-dice` | The page tells the opposite of what the dice or the sheet say |
| `same-image` | The same image, gesture or phrase again and again |
| `same-shape` | Pages are built the same way: the same order of parts, the same kind of opening |
| `same-ending` | Pages end the same way |
| `retold` | The page tells again what the reader knows: the place described again, the last page repeated |
| `same-people` | People speak, move and act alike |
| `empty-person` | A person has nothing they want, or acts against who they were with no reason |
| `no-talk` | The heroes talk to somebody, and the answer is reported, vague or missing where words were due |
| `goes-nowhere` | A scene goes on, and nothing changes in it |
| `vague` | A clue, answer or danger says nothing the player can use |
| `never-fed` | A question or mystery is raised, and no later page feeds it |
| `too-easy` | Things are given with no effort, risk or choice: secrets told at once, foes who give up, no stakes |
| `unfair` | Harm, a refusal or a bad turn that the player could not see coming or had no way to answer |
| `forced` | The story pushes the heroes along one way, whatever they do |
| `tone` | The page does not fit the world or the moment |
| `overwritten` | So many images or grand words that the page tires, or the deed is lost |
| `unclear` | The reader cannot tell who, where or what |
| `other` | Another fault that a good human DM would never make; the note says what |

> Then for each story: `readOn`, would you play on (1 = no, 5 = gladly); `worst`, one sentence on what most
> weakened it as a story; `best`, one sentence on what most worked, with its page. After your last story: `shared`,
> what these stories had in common that a reader of several would tire of, or nothing.

## 4. How it is counted

- **The rank.** For each code and story: the mean of the two readers' `spoil` (0 when a reader does not use the
  code). The code's mark in a group is the mean over its stories. The rank is the mean of the long mark and the short
  mark, so that 47 short stories do not outvote 18 long ones. This is "how often" times "how much": the share of
  stories with the fault, times its mean spoil, is reported beside it.
- **The interval.** 2,000 resamples of the stories within each group; the middle 90% is reported. Two codes whose
  intervals overlap are not said to be in order.
- **Agreement.** (a) Story: for each code, the share of stories on which both readers agree that it is there, and
  Cohen's kappa, which takes out agreement by chance. (b) Page: of the pages A marked, the share that B marked with
  the same code within one page, and the other way round, on the short stories. (c) The rank: Spearman's correlation
  of A's ranking of the codes and B's.
- A code with a kappa under 0.2 is reported as **readers do not agree**: its rank is a hint, not a finding, however
  high it is.
- **Quotes.** Code checks each quote against its page (`StoryJudge.quoteOnPage`, or the player's line, dice or sheet). A
  page mark whose quote is not there is dropped and counted. A code all of whose quotes fail for a reader and story
  counts as not used.
- `other` is read by hand and reported apart. Codes are not merged after the reading; where two look like one fault,
  the text says so and both marks stand.

## 5. The causes

For each of the ten highest codes, 12 page marks are drawn by seed, pages that both readers marked first. For each one a
fresh reader gets the page's whole record (the Interpreter's answer, rolls, ops, refusals, events, beat, notebook,
words) and the prompts, and names the first step where the fault can be seen. The counts are reported by step. I check
a sample of each by hand.

## 6. What this cannot say

- All readers are one model family. They can share a blind spot, and two that agree are not two people who agree.
- There is no good DM's story in the set to compare with, so a mark says which fault is larger, not how good a story is.
- Bots and scripts are not Ryan. The long group is the nearer of the two.
