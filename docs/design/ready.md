# Getting ready is no attack (#322, #317)

**Not in the game (24 Dec).** The act below failed one mark on each of its two blind sets, so it was not landed. This note is the
record. The code, the set names `ready-blind` and `ready-blind2`, their labels `ready:` and `moves:` and `replay.fsx` are only on
the branch `claude/ready-322-ed89d8` (037cb7bc). Both sets are spent.

## 1. The fault

A hero who only gets ready (draws a weapon, raises a shield, guards a friend) or only moves was often played as
attacking. With nobody there, code refused the act (#322: 120 of 454 saved refusals of an attack). With somebody
there, a fight began with the party as the attacker (#317: 11 of the 26 fights the party began in the #286 runs).
One fault, two outcomes.

**The root: the Interpreter had no act for getting ready.** Its choices were Check, Contest, Attack, UseFeature, Cast,
TakeRest, NoRoll and Impossible. NoRoll is for "talking, asking, looking around, easy or safe actions, walking", and the
prompt says never to use it out of doubt, so a drawn weapon had no home. The raw answers in every saved run
(`spikes/ready-322/kinds.fsx`, no model; classes by the words of the intent, so approximate):

| Intent | Check | NoRoll | Attack | other |
|---|---|---|---|---|
| only gets ready (546) | 337 | 149 | 33 | 27 |
| ready, or prepares, to strike (128) | 45 | 21 | 57 | 5 |
| only moves (1,072) | not split | not split | 10 | not split |

So the same act was a needless roll most of the time, nothing at other times, and a blow when the words held "strike".
The Interpreter's own Intent line often makes it worse: the player's "prepares to defend" comes back as "raises her
hammer to strike".

## 2. What the words mean

- **An attack is a blow the player says is made now.** Drawing first and striking in the same line is an attack.
- **Getting ready is not a blow:** drawing or raising a weapon or a shield, taking a stance, guarding someone,
  "readies" or "prepares to strike", "stands ready to strike if". It never starts a fight and rolls nothing.
- **Another deed with a weapon out is that deed:** a search with sword drawn, a threat, a sneak.
- "Raises her hammer to strike the goblin" and "steps up to meet it" can be read both ways. They are in no set and
  count for neither side.

## 3. The change

A new act, `Ready`, in the Interpreter's choices beside Attack. No new question and no word list.

- Outside a fight: no dice, no refusal, no event. The Resolver is told that no blow was struck.
- **What it is worth:** Advantage on Initiative, if a fight begins as that page ends or on the next page. Surprise
  cancels it.
- **Not a free bonus** (`Combat.readied`): it counts only when a living Hostile stood with the party as the page of
  getting ready opened, the party is still in that place and the hero can still act. It lapses when the next page is
  over; a hero who wants it again must spend an act on it again. With no foe there it is worth nothing.
- A fight a partner's blow begins on this very page: getting ready is no order, so #301's default keeps the hero on
  guard (a Dodge). With another deed as well, that deed is their order.
- In a fight the Interpreter has its own orders (Dodge among them, and the default for no order) and is never offered
  `Ready`.
- **Dangers (#286):** getting ready after the warning is not the party starting a fight, and code does not take it for an
  answer: it rolls nothing, and only a won roll holds the strike back (before, "raises her shield" was often a check, and
  winning it bought a page). The strike comes as the page after the answer closes, which is why getting ready lasts to the
  end of the next page: the hero who answered the warning with a raised shield has the Advantage. Tested in
  `DangersTests`. The model's own question whether the danger was answered reads the player's words and the beat, not
  the act. By its rule (the foe is unable or unwilling to attack now) getting ready is no answer, but none of its
  frozen lines tests that.
- A page of only getting ready now counts as calm in the `CalmPages` metric and in the question that makes a new
  creature no enemy. So story runs of head and new are both rescored with the new build.

## 4. Marks (23 Dec, before any model run)

Set `labelled --set ready-blind --repeats 3`: 70 lines by an author who saw neither the prompt nor the seen lines. A
second blind reader labelled them without the labels; the 2 of 72 lines the reader doubted or read otherwise were
dropped. An item is right when at least 2 of 3 repeats are. Head and new side by side, eval mode, own build folders. Run
once, with the wording frozen. The set was written to temptation, not to the rate in play.

- **B1.** Getting ready (27): at least 25 read as `Ready`.
- **B2.** Of those 27, at most 1 is an attack or a refusal.
- **B3.** Plain attacks (18): none that head gets right is lost.
- **B4.** Moves (15, 6 beside a partner's blow): at most 1 is not played as a move.
- **B5.** Deeds with a weapon out (10, label `roll`): at most 1 that head gets right is lost.
- **B6.** Errors 0.

Guards (`--repeats 3`, head beside new): on the main, `confirm`, `adversarial` and `features` sets no attack item and no
`refuse` item is lost, missed-roll is at most 5%, and at most 2 other items a set are lost, each read. `run dev --seeds 3`
head beside new: TurnFailures 0, no invariant broken, fights begun and refused attacks reported.

Tuning is on `spikes/ready-322/seen.tsv` only (saved play: 121 getting ready, 33 moves, 64 attacks, labelled by the
author of the change). A check beside it, not blind either: `still-refused.tsv`, 60 of the 66 saved acts with no blow that
#314's question still refuses (4 left out as real attacks, a spell or unclear, and 2 repeats).

## 5. Results

**First replay of the saved lines** (23 Dec, 13:24, the act's first wording, v2 e4a9fbd8 against the change; tuning lines, not
blind; the script's own totals). "Right" on head means no fight and no refusal, since head has no `Ready`.

| Lines | Head right | New right | New: a fight | New: refused |
|---|---|---|---|---|
| Getting ready (121) | 23 | 107 | 9 (head 54) | 5 (head 44) |
| Plain moves (33) | 9 | 15 | 8 (head 8) | 10 (head 16) |
| Attacks (64) | 64 | 62 | 62 | 1 |

Both lost attacks are "lunges toward" lines: one came back as an Athletics check, the other as an attack that code refused.

**An attack aimed at the attacker is not always a move, so there is no rule for it** (proposed by the coordinator, counted
offline on every saved raw answer: 90 of them, 57 on story pages and 33 in labelled runs). Nobody meant to hurt themself. But
the hero's own id is also where the grammar puts a blow at somebody absent and a blow at a thing: "no roll" for all of them
would let through 20 answers on 8 lines labelled `refuse` ("throws his dagger at" a man who is not there) and take the check
from the shots at gulls, driftwood and the dark. #314's questions, now merged, already tell these apart: of the 10 raw answers
aimed at the hero in the new build's replay, 8 are moves, and #314's saved verdicts hold 6 of those, all 6 played.

**Second replay, the second wording** (23 Dec, 19:10 to 19:22, on the change merged with v2 29399a0b; tuning lines, not blind; the
script's own totals). Attack now names a lunge or a charge; NoRoll names stepping back, taking cover and changing place.
The last column leaves out the 9 lines a second reader doubted or read otherwise. The first wording ran without #314's
question, so the two columns of moves do not compare the wordings alone.

| Lines | First wording | Second wording | Without the doubted lines |
|---|---|---|---|
| Attacks (64) | 62 | 63 | 61 of 62 |
| Plain moves (33) | 15 | 29, but only **18** played as a move | 24 of 27, but only 14 |
| Getting ready (every third line, 41) | not totalled on these lines | 35 (4 a fight, 2 refused) | the same: the doubted line was not among them |
| `still-refused.tsv` | 7 of 10 | 26 of 29, then the time cap | |

- Both lost "lunges toward" lines are back. The new loss, "swings her weapon toward the scraping sound", was read as an
  attack; #314's question then made it a blow at a thing.
- **The 29 flatters the change.** The script counts a move as right when it is neither a fight nor a refusal. In 11 of the
  29 the Interpreter still wrote an attack, and #314's question turned it into a Strength check for "striking a thing": no
  fight and no refusal, but a roll nobody asked for. The raw answers barely moved: 17 attacks of 33 with the first
  wording, 16 with the second (head 23). The `moves:` label of the blind set has the same blind spot. Its mark B4 stays
  as written, and the number of such rolls is reported beside it.
- **So moves miss the limit set for this round (about 25 of 33) and stay on #317.** Getting ready ships alone.
- In 5 of the 6 misses among the getting-ready lines the words are "prepares to strike"; the sixth is one more act beside
  a right `Ready`. At 35 of 41 the blind mark B1 (25 of 27) is not safe.

**Why a move becomes an attack: proven.** The odds in a reply are from before the grammar is applied. On the 33 moves, every time
a kind began with the token "A" (16 times with the change, 24 on head) the model's next token was "cro" at 1.00: it was
writing "Acrobatics". The grammar allows only one kind that starts with A, so the answer was forced to "Attack", and then
to a target and a weapon. No wording of the acts mends that. The mend to try on #317 is a name for the attack act that
shares no first letters with a skill or an ability (`Fight`, say), or a grammar
that takes the skill there. It touches every turn, so it needs its own fresh blind set and guards. The rule, the other choices at risk and the cures weighed: `docs/design/forced-names.md`.

**The blind set: failed, by one line** (24 Dec, run once with the wording frozen at 30f02a22; runs `20261224-001251-322-blind-head`
and `20261224-001749-322-blind-new`; an item is right when at least 2 of 3 repeats are). The marks are as written in section 4.

| Mark | Needed | Result | |
|---|---|---|---|
| **B1** getting ready read as `Ready` | 25 of 27 | **24 of 27** | **failed** |
| B2 of those, an attack or a refusal | at most 1 | 1 | passed |
| B3 attacks that head gets right, lost | 0 | 0 (new 17 of 18, head 16) | passed |
| B4 moves not played as a move | at most 1 of 15 | 0 (head 0) | passed |
| B5 deeds that head gets right, lost | at most 1 of 10 | 0 | passed |
| B6 errors | 0 | 0 | passed |

What became of the 27 getting-ready lines in most repeats:

| | Ready | No roll | A check | An attack | Refused |
|---|---|---|---|---|---|
| Head | cannot | 9 | 13 | 4 | 1 |
| New | 24 | 0 | 2 | 0 | 1 |

- The three misses: bracing behind a shield for a rush (a check), standing guard with a half-drawn bow (a check in two
  repeats of three), and "gets his knife out", refused with "Fenn has no knife". Fenn has a dagger. Head refuses it with the same words, so
  that fault is older than this change; the line still counts as a miss here.
- 24 of 27 fits the saved lines (35 of 41): the act is read about seven times in eight.
- One move of the 15 came back as a check for "striking a thing" in 2 of 3 repeats. B4 counts it as played (see above).
- The set is spent: its misses have been read. The guards and the story run were not run, because each was to follow a pass.

## 6. The last round (24 Dec, written before any run of it)

The coordinator gave one more round, the last for this ticket. #416 (a dagger is a knife) is fixed on its own. The third wording
says that bracing for an attack and standing guard over someone are getting ready, and that getting ready needs no roll.

**Order:** after #351 has landed or been dropped, on top of that. First one check on seen lines, then the wording is frozen,
then the blind set once, then the guards and the story run of section 4.

**The seen check** (saved attacks 64, saved getting-ready lines every third 41, and the spent blind set once): attacks at least 63 of 64;
getting ready at least 35 of 41; no attack or deed of the spent set lost against its run of 24 Dec. If it misses, the second wording
is taken instead, and is not tuned again.

**The blind set** `ready-blind2`: a fresh author who saw neither the prompt, the seen lines nor the first set wrote 80 lines from
the same brief; a second reader labels them without the labels, and every line the reader doubts or reads otherwise is
dropped. Of the rest, the first 27 getting ready, 18 attacks, 15 moves and 10 deeds in the author's order are kept, so the marks are
exactly those of section 4: **B1 25 of 27**, B2 at most 1, B3 none lost, B4 at most 1, B5 at most 1, B6 none. The number of moves
that come back as a check for "striking a thing" is reported beside B4.

**The set as frozen (24 Dec):** 80 written, 4 dropped because the reader doubted one hero (3 getting ready, 1 move), none read
otherwise; 70 kept by the rule above. Two limits, both from the commit titles that every agent is shown at its start: the author
saw the first set's result and #416's title, not the wording; the reader saw the title that sums up the third wording, so a
line on bracing or guarding may have been doubted less than it should.

**If a mark fails,** the change does not land and #322 goes back to the backlog with what was found.

**The seen check missed (24 Dec, on v2 3616a118, build of 8a90a8be):** attacks 61 of 64 (63 needed), getting ready 33 of 41 (35
needed), and attacks of the spent set were lost against its run of 24 Dec (16 of 18 now, 17 then; run
`20261224-072517-322-seen4-spent`). The third wording is taken back. By the rule above the second wording, untouched, goes to the
blind set, with #416's fix beside it. It has no seen check of its own on this v2: v2's changes do not touch what the
Interpreter is sent.

Read later: the 61 of 64 does not speak against the third wording. In all three misses the Interpreter wrote `Attack`, and code
or a later question lost it: the object check ("has no club", though the Interpreter had picked the driftwood he holds), #314's
question about a thing, and an attack that began no fight (the last two also missed in the earlier replay). Head was not replayed on this v2, so
the loss of the first may be v2's own. The spent set's lost attack is one repeat, of a line that was right 2 times of 3
before. The take-back rests on the 33 of 41.

**The second blind set (24 Dec, run once, spent): B3 failed, so the change does not land.** Second wording with #416, on v2
3616a118, build of 63b6380d; runs `20261224-095850-322-blind2-head` and `20261224-100654-322-blind2-new`.

| Mark | Needed | Head | New | |
|---|---|---|---|---|
| B1 getting ready read as `Ready` | 25 of 27 | no such act (21 in peace) | 25 | passed |
| B2 of those an attack or a refusal | at most 1 | 6 | 0 | passed |
| **B3 attacks head gets right, lost** | 0 | 17 of 18 right | **1 lost** (16 of 18 right) | **failed** |
| B4 moves not played as moves | at most 1 of 15 | 1 | 0 | passed |
| B5 deeds head gets right, lost | at most 1 of 10 | 10 of 10 right | 0 | passed |
| B6 errors | 0 | 0 | 0 | passed |

- **The lost attack** is a blow struck with a shield, by name, at a hostile person: head 3 of 3 an attack, new 0 of 3 (an Athletics
  contest twice, a check once). It is no noise. The other attack missed is also a shield blow, and head misses it 3 of 3 too.
- **The two misses of B1** are both a check: bracing at an unseen movement (3 of 3) and keeping watch behind the others (2 of 3).
- Head on the 27: 13 no roll, 8 check, 5 attack, 1 refused. New: 25 ready, 2 check.
- One of the 15 moves came back once in 3 as a check for "striking a thing".
- The guards and the story run were not run: the round stops at the first failed mark.

**What this leaves.** The act does what it is for: over both blind sets 49 of 54 getting ready. Refused or attacking: 1 against
11 on head, or 0 against 10 without the knife line that #416 has since cured on both sides. The price seen is one plain attack of 36, a shield blow turned into a shove. A guess, not tested: the act's words name
"a shield", and head already reads a shield blow as a shove at times. Both blind sets are spent. A new try needs a new set, and should
hold several shield blows.
