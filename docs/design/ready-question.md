# Is a blow struck now? (#317, with #322)

**Draft, 24 Dec. Nothing is built and no model was run.** Earlier tries: `ready.md` and `forced-names.md`.

## The count (saved runs since 20 December, bots' play)

`spikes/ready-317/attacks.fsx` lists every act that the Interpreter wrote as a party member's attack outside a fight: 714 acts,
245 different lines (one for each hero). Two readers sorted the lines, the second without the outcomes; they agree on 212.

| Both readers say | Lines | Acts | Started or joined a new fight | Refused, "nobody here" | Other |
|---|---|---|---|---|---|
| A blow | 101 | 381 | 164 | 130 | 87 |
| **No blow** | **108** | **235** | **100** | **119** | 16 |
| of these: gets ready or guards | 45 | 110 | 57 | 52 | 1 |
| "prepares to strike" | 32 | 83 | 26 | 52 | 5 |
| another deed (steps back, reaches for a torch) | 25 | 33 | 11 | 15 | 7 |
| the readers differ on which of the three | 6 | 9 | 6 | 0 | 3 |
| Says nothing ("we keep fighting"), or in doubt | 36 | 98 | 53 | 20 | 25 |

- **80 of the 283 fights that the party began had no blow in them** (49 of 131 different lines).
- **How often:** by the words of the act only, so roughly: 85 of 1,162 acts of getting ready became an attack (7%), and 140 of 299 that also
  name a blow (47%).
- **Which step: the Interpreter, every time.** The attack step (#180, #314) changed the target in 1 of these 100 fights; it is only asked
  whom and what with. Core does as it is told.
- **#322 is the same fault.** With a foe there a fight starts; with nobody there the act is refused.

## The change

One closed question on each party attack outside a fight, before the attack question (`SideQuestions.askAttack`): does this hero strike now?

> STRIKE: the hero strikes, shoots, throws at, lunges at or charges somebody or something now.
> NOT: no blow yet. The hero gets ready, guards, or does something else.

It is asked with the first word's odds. **Only NOT at 0.9 or more in both orders takes the attack away;** in doubt the attack stays. The second order is asked
only after a clear NOT. The act then becomes one with no roll, and the storyteller is told that no blow was struck. So it starts no fight, is not refused and rolls nothing.

**Why this and not the act `Ready`:** `Ready` changed what the Interpreter reads on every turn, and that cost a plain attack. This question is asked only
after an attack is written, and it can only take one away. It also catches the moves that the grammar forces into `Attack`.

**What it does not do:** getting ready read as a needless check stays (737 of the 1,162). Fights keep their own orders. #456 has the object check
and the contests. It costs one short call on each attack outside a fight (about 0.15 s, not measured here), and `skirmish` must be recorded again.

**For Ryan:** is "prepares to strike" a blow? Proposed: no, the hero waits, and the player says when to strike.

## Draft marks (fixed before any run)

A new blind set of 72 lines, by an author who sees neither the question nor the seen lines, checked by a second reader: 32 plain attacks
(8 of them blows with a shield, 6 that draw and strike in one line, 4 at somebody absent), 16 getting ready, 10 "prepares to strike", 14 other deeds.
3 repeats; a line is right when 2 are. Run once.

| | What | Mark |
|---|---|---|
| A | The question alone: plain attacks taken away, in any repeat | 0 of 32 |
| B | The question alone: getting ready and "prepares to strike" let through as no blow | at least 22 of 26 |
| C | The question alone: other deeds | at least 11 of 14 |
| D | From the Interpreter on, beside head: attacks and refusals of somebody absent that head gets right, lost through the question | 0 |
| E | The same: lines with no blow that attack or are refused | at most 2 of 40, and fewer than head |
| F | Guard sets (main, `adversarial`): attack or `refuse` lines lost through the question; errors | 0; 0 |
| G | `run dangers --seeds 1` beside head: fights begun by the party with no blow in the line; fights begun by a blow that the question took away | at most 1; 0 |

A miss on B or C leaves the game as it is today; a miss on A, D or F does harm. The first failed mark stops the work.

## Against the earlier tries (`ready.md`, `forced-names.md`; both issues' comments)

| Tried | Why it failed | Here |
|---|---|---|
| A new act `Ready`, two blind sets | 24 of 27 getting ready (25 needed); then one shield blow became a shove, because the Interpreter's own choices changed | The Interpreter's prompt and schema stay as they are. The question may only take an attack away, never write another act |
| `Attack` renamed `Fight`, or a skill allowed as a kind | no false attacks left, but the moves then came back as needless rolls (29 of 33) | An act with a clear NOT has no roll |
| No roll for every attack aimed at the attacker | would let through blows at somebody absent | The words are asked about, not the target; a blow at somebody absent is still a blow |

That record does not weigh or try a question after the attack is written. The risk that stays is the same one: a real blow taken away.
Marks A and D allow none, and the new set has 8 shield blows, as that record asks. Its two blind sets are spent and serve as seen lines.
