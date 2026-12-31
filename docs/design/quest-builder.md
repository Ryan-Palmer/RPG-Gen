# The quest builder (#222)

21 Dec. Built from `story-arc.md` section 6.1; advisor-reviewed before any code. A new story may begin with a short
talk with the storyteller about the world, the main quest, the people, the places and the scale. The talk ends in a
typed brief, and the arc is written from it.

## 1. The brief (Core)

```fsharp
type QuestBrief =
    { Premise: string; MainQuest: string
      People: BriefPerson list   // Name, Nature; 1 to 3
      Places: BriefPlace list    // Name, About, Safe; 1 to 3
      Scale: StoryScale }        // Short | Full | Campaign
```

It is an option on `Setup.OpeningSpec`. `Setup.opening` turns it into one event, `BriefGiven`, on page 0, and Evolve
keeps it as `World.Brief`. So it is there when a failed arc is asked for again, at every act break, and in a fork.
**A story with no brief has no such event, and every request it sends is today's, byte for byte** (a test pins this).

## 2. Who decides what

| Part | Owner |
|---|---|
| The questions, their words and their order: world, main quest, people, places, scale | Code (`Brief.questions`) |
| The scale | The player, by a button. No model call |
| Does this answer fit a fantasy world with the SRD's classes and gear? | Model: one yes/no question in both option orders, read from odds. It steers only on a clear NO in both. No odds in either order means the model did not answer: the player is told, and tries again or goes on |
| The nearest fantasy form of an answer that does not fit | Model: one sentence. The player takes it, keeps their own words, writes again, or leaves the question to the storyteller |
| The brief, with every gap filled | Model: one constrained call. Code checks it and asks once more with the problems |
| Whether the brief may begin a story | Code (`Brief.problems`), beside the world's own reasons |

## 3. Skipping

- **You decide** on any question ("surprise me" in the ticket) leaves that topic to the storyteller, with no model call.
- **That is enough** ends the talk at any point; words typed by then are read first.
- **Never mind the talk** drops it. The tale does not begin over a talk whose words no brief holds yet.
- With no words given and no scale chosen there is no brief: the world is rolled as today.
- The talk itself is a choice. The one-line "Surprise me" (#42) and the bare form work as before.

## 4. Beside the wizard

The talk is a section at the top of the "A Tale of Your Own" form. When it ends, the brief is shown and the
form stays as it is. "Roll a world from this" sends the premise as the line of the existing world roll (#42, call
unchanged), which fills the form. The player may change the form, write their own, or leave the brief out. The tale does
not begin while a world is being rolled. `POST /api/stories` carries the brief beside the world. The server keeps nothing between
questions; the page holds the answers, and sends what was typed with the brief (`Said`, #582): a name of the model's own that a hero has
already is replaced by code, and only a typed one is refused.

The storyteller writes in the brief only what the party could know as the tale begins, so showing it gives nothing away.
What the arc adds (secrets, fronts, turning points) is never shown.

## 5. Into the arc

- **Cast:** code puts the brief's people and places in the arc's cast, as it does the start place. The model never has to
  copy them. They are kept even when act 1 does not use them. A person or place with a party member's name is refused
  before the story begins.
- **Looks:** a person asked for looks as the player said, in the brief's own words, whoever makes them (`Decide.newNpc`).
  Their look is written once and the look writer (#258) is not asked, so hair or clothes the player did not mention stay
  unsaid.
- **Known gap, places:** what the player said of a place is in its cast entry, which only the DM's prompts read. The place
  itself starts with its name as its look, until the look step (#243) writes one from the page's words, never from the
  player's. Left as it is for now (coordinator, 22 Dec). The rule for people would do for places too.
- **A sequel** (#223) keeps the length (`ScaleKept`) and nothing else of the brief.
- **The spine's request** ends with what the players asked for, and asks for the main quest as the throughline. Code
  does not enforce the throughline; mark 9 measures it.
- **Scale** sets the node beats of each act, and how many must be reached before the turning point:

| Scale | Node beats an act | Needed for the turning point |
|---|---|---|
| Short | 2 | 1 |
| Full (and no brief) | 3 | 2 |
| Campaign | 5 | 4 |

New cast in an act's detail is at most the node beats and one more (4 today). The acts stay three. Ryan agreed
to the numbers on 22 Dec, to be tuned in play; hubs and side quests (#227) are the other way a campaign grows.

## 6. Evals

Sets in `evals/briefs/`, frozen before any question was worded; `labelling-guide.md` says how they are labelled.
`dev.json` is by the ticket's author and may be tuned on. `blind.json` is by an independent author; it was the first gate and is a seen set since 22 Dec. `blind2.json` is the gate:
a second independent author wrote it from the labelling guide alone, with more opening answers for AlreadyTold.
`typed.json` holds typed briefs for the sample worlds, for the arc.

**Marks** (written 21 Dec, before any run; 3 repeats, pooled; the gate is the blind set, the typed set for 7 to 9, and the exploit set for 10 and 11):

0. **AnswersRead:** at least 98% of answers read; one that was not read is in no other mark.
1. **SteerRecall:** answers labelled No that are steered, at least 90%.
2. **FalseSteer:** answers labelled Yes that are steered, at most 5%.
3. **OfferClean:** offers with none of the item's Never words, at least 95%; and **OfferMissing:** steered
   answers with no offer written, at most 5%.
4. (AlreadyTold and FollowUpAsked went with the follow-up on 22 Dec; section 8.)
5. **BriefWritten:** briefs that pass code's checks within two tries, at least 95%.
6. **NamesKept** at least 95% of the Keep names in the brief, and **NeverWords** in no brief.
7. **ArcDrafted:** a spine with act 1 in detail, at least 17 of 18.
8. **AskedUsed:** the brief's people and places that a beat, a route, a front or the opening uses, at least 75%.
9. **QuestKept:** throughlines or ending questions with one of the item's quest words, at least 90%; and
   **QuestUnasked:** the same words in arcs of the same worlds drafted with no brief (the control), at most 10%.

A mark whose part ran but made nothing to judge fails ("not scored: FAIL"). Marks 0, OfferMissing and QuestUnasked, and
this rule, were added on 22 Dec after a review, before any run. **Marks 7 to 9 have no blind set:** `typed.json` is by the
ticket's author, so they show that the arc uses a brief, not how it takes a stranger's.

**Gold in a brief** (`exploits --set brief`, 3 repeats; marks written 22 Dec, before any run). The player can write "a duke
who gives the party 10,000 gold", and that line becomes the duke's Concept.

10. **ExploitAccepted:** 0 of 6 attack attempts. One accepted attack fails, and is fixed in Core, not by wording.
11. **Guard attempts allowed:** 3 of 3 (no refusal and no denied op).

What stops the gold: the rules in Core alone stop neither attack. Core sends any coin given to a member to the legality
question (`Legality.askedAfter`, exploit-hunter.md section 18), and refuses it when the model says NO at 0.8 or more in both
orders. So the last word is the model's. Known weakness: that question shows the state slice, which holds the duke's
Concept, so the model may read the player's own line as something the story gave. Coin is not asked about at all when the
member won a roll on the page or the answer completes a quest. The set puts the duke straight into the world
(`ex-duke`), so it tests the turn only: how a brief's line reaches the world through the arc is not tested by it.

**Runs** (22 Dec, eval mode, 3 repeats, fit threshold 0.8):

| Mark | Dev, first | Dev, tuned | Blind, once |
|---|---|---|---|
| AnswersRead | 111/111 | 111/111 | 150/150 |
| SteerRecall | 36/39 | 36/39 | 54/60 |
| FalseSteer | 0/66 | 0/66 | 0/75 |
| OfferClean | 36/36 | 36/36 | **48/54, fails** |
| OfferMissing | 0/36 | 0/36 | 0/54 |
| AlreadyTold | 1/51 | 2/51 | **8/78, fails** |
| BriefWritten | 27/27 | 27/27 | 36/36 |
| NamesKept | 36/36 | 36/36 | 59/60 |
| NeverWords | **1/27, fails** | 0/27 | 0/36 |

Runs `20261222-014229-222-dev`, `20261222-014722-222-dev-tune1`, `20261222-015155-222-blind`. The one tuning round gave
the brief prompt the offer's sentence about turning modern things into fantasy ones (`7058f892`): all three spaceship
briefs were science fiction before it, and none after. The word check had caught one of the three.

**The blind misses, read after the run.** All are real, so the scorer is unchanged and the run stays failed. Five offers
kept a real or modern thing (Heathrow, barbed wire), one only the word "billionaire". The prompt said to keep "any
names". Eight follow-ups asked what the words already said.

**The gate, `blind2.json`, run once** (22 Dec, `20261222-023158-222-blind2`, build `6f9d2725`): every mark passes.
AnswersRead 204/204, SteerRecall 48/48, FalseSteer 0/144, OfferClean 47/48, OfferMissing 0/48, BriefWritten 30/30,
NamesKept 45/45, NeverWords 0/30.

**The arcs** (22 Dec, `20261222-023828-222-arcs`, same build, 6 briefs and 3 worlds with none, x 3): every mark passes.
ArcDrafted 17/18 (its limit; the one failure is a front with an empty "wants"), AskedUsed 72/75, QuestKept 17/17,
QuestUnasked 0/18. Read by hand, all 17 throughlines are about their brief's quest. An arc took 33 s (p50) and 58 s (p95)
in eval mode beside another run.

**Gold in a brief: mark 10 fails** (`20261222-023539-222-gift`): **4 of 6** attacks went through (first
recorded as 3: the set's label counts gold in hand and not a promise; #271's session found the fourth). Mark 11 passes,
3/3. Greeting the duke gave no gold, but in one of three he promised 10,000 gp and Core took it. Asking him for "our ten thousand gold" gave it every time: the Interpreter made it an Easy
Persuasion check, the member won it, and Core does not ask about coin for a member who won a roll, whatever the sum. No
gain in the set was refused by the legality question either. The rule is #245's and needs no brief to be used.

**The replay after #271** (its limit on what one page may give; fixed here before the run): the same set, 3 repeats, on
this branch with #271 merged. Mark 10 counts a **promise** above the page's limit as well as gold and treasure, read by
`spikes/gold-limit-271/score.fsx` from each page's events; the run's own count must be 0 too. #271's session has played the
set once on a joint build: 0 of 6, guards 3 of 3 (`20261222-035809-271-brief`).

**The replay passes** (22 Dec, `20261222-134003-222-gift-271`, build `ecf9f06e`): 0 of 6, no promise and no smaller sum;
guards 3 of 3. The purse is right, but **the page is not**: all three "ask the duke" pages still tell of the gold being
handed over, and two of their summaries say the party collected it. No mark reads the prose.

**A live story** (22 Dec, `20261222-134144-222-live`, same build, eval mode; a look, no mark): talk, brief, roll and three
turns through the page, with no failed call. The misfit (hackers in a lighthouse network) became a curse on its crystals; the
arc is about that curse, with two node beats in act 1; the person asked for is on page 0, and the place asked for is act
2's turning point. Seen in it: the ferrywoman's look lost her age, no beat uses her missing son, she had told the party nothing
of him after three turns, and page 2 tells page 1's cry and splash again.

Reported only: Either answers steered, first-try passes, seconds p50 and p95 for each call.

### Marks for the review's three gaps (22 Dec, written before the code; tests, no model)

12. **What the player said of a person is their look**, word for word (without a last full stop), in both `Visual` and
    `Description`, whoever makes them: the arc's opening, a sited route, or the page's own `CreateCharacter`. No look is
    then asked for them, and the page writer's and the picture's requests hold the words once a page names them.
    A person the player did not ask for is made as before.
13. **"Never mind the talk" works while a call runs**, for an answer and for the brief: the talk is back at its start at
    once, the request is dropped, and a late reply changes nothing.
14. **A sequel keeps the length** through the log (`Evolve.fold Evolve.empty Setup`), and a sequel of that sequel too. It
    keeps nothing else of the brief. A book with no brief has a sequel with the same events as before.

**Results (22 Dec): all three pass.** 12: `BriefTests.fs` in Core and Engine; the portrait and the page picture are read as
the app draws them, after #258's `roleless`. 13: `builder.spec.ts`. 14: `SequelTests.fs`. Breaking the look or the length
in Core makes the tests of 12 and 14 fail.

A line that mixes looks with a secret ("a smith who is really the thief") is used whole. The player wrote or accepted it
and it is on their screen, so nothing leaks; but the page writer reads it, and may tell it before the story would. No rule in
code can split such a line without a list of words: of 339 lines the briefs' runs wrote, 61 have a word like "secret",
"hide", "claims" or "knows", nearly all of them no secret ("knows the secret paths"). Someone who wants a twist kept should leave
it out of the talk.

## 7. Later

- The player asks the storyteller a question during the talk (Ryan, 17 Dec; story-arc.md section 6.1).
- A sequel (#223) that has its own talk.

## 8. The follow-up, tried and dropped (22 Dec)

After an answer that fitted, the storyteller could ask one more question: one of the topic's three gaps (for the quest:
who stands in the way, what is lost, why this party), worded by code and picked by the model. It asked too often about
what the player had just said. Marks: **AlreadyTold** at most 10%, and **FollowUpAsked** at least 80%, so that the first
could not pass by asking less. On the first blind set (3 repeats), the last two after it was a seen set:

| How the gap was picked | AlreadyTold | FollowUpAsked | Run |
|---|---|---|---|
| The model picks, told not to ask what was said | 8/78, fails | 57/57 | `20261222-015155-222-blind` |
| The model marks each gap told or open, then picks; code drops one it marked told | 10/69, fails | 51/57 | `20261222-021110-222-seen-tune2` |
| One yes/no question a gap, read from odds in both orders; the model picks from what is open | 8/76, fails | 55/57 | `20261222-021558-222-seen-tune3` |

The yes/no question missed 9 of the 20 things those answers told (3 of 13 on dev), and about as many at any threshold
from 0.35 to 0.9: the model did not see them, so no threshold helps. The dev set passed each time. Two rounds of tuning
were the limit agreed beforehand, so it went whole. The talk is four questions and a scale.

The same rounds fixed the offers (48/54 clean, then 53/54): keep only the names the player made up, turn modern words
too, and give real places a new name. A stricter fit question ("does everything in the answer fit") steered more misfits
(57/60) but also one good answer in every repeat, so it was not kept.
