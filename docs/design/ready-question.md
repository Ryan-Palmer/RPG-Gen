# Is a blow struck now? (#317, with #322)

**27 Dec: in play, with better words, by #509: `answers-and-attacks.md`.** What follows is the first try.

**24 Dec: tried and stopped. Marks A to F passed, mark G failed. Only the records are in v2.** The code (the question, the `strikes` command, the label `no-blow:<hero>`,
and the script that read the marks) is on the branch `claude/ready-is-not-attack-317`, last code commit `f24a9202`, marks script `50ca32ca`. No command in v2 loads the two sets. Earlier tries: `ready.md` and `forced-names.md`.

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
and the contests. It costs one short call on each attack outside a fight (about 0.15 s, not measured here), and `skirmish` must be recorded again: it still replays, because a request that is not in the recording counts as a failed call and keeps the attack.

It also gives away a deed that was hard: an attack that was really "grabs the key off his belt" becomes an act with no roll. The count found few such lines.

**"Prepares to strike": the hero waits** (Ryan, 24 Dec, asked by the coordinator "When you write 'prepares to strike', should the hero wait?": "Yes, wait"). The player says when to strike.

## The marks (fixed 24 Dec, before the wording and before any run)

**Sets.** Blind: `evals/labelled/strikes-blind.json`, 72 lines. 62 are by a fresh author who saw neither the question nor the seen lines
(commit titles were in the author's starting context). A second reader labelled them without the author's labels. A rule fixed before the
reader's answers were opened dropped every line on which they differed or the reader hesitated (5 of 82), then took the first lines of each kind:

| Kind | Lines | Of these |
|---|---|---|
| attack | 28 | 8 blows with a shield, 6 draw and strike, 6 beside a quiet other hero, 8 plain |
| absent: a blow at somebody who is not here | 4 | |
| ready | 16 | 4 beside a hero who strikes |
| deed | 14 | 4 beside a hero who strikes |
| prepares: about to strike, not yet | 10 | added after Ryan's answer: another fresh author, another second reader, the same rule for doubted lines, the first 10 kept |

Seen, for the wording: `evals/labelled/strikes.json`, the 140 lines of #322's two spent sets. Its 12 "prepares" lines
are scored like the others since Ryan's answer.

3 repeats; a line is right when 2 are. One run. `strikes` is the question alone; `labelled --set strikes-blind` plays the line from the Interpreter on.
Head is the build of the commit that fixes these marks. "Lost through the question": the line's hero has an act with the reason "no blow is struck".

| | What | Mark |
|---|---|---|
| A | `strikes --set blind`: blows (attack and absent) taken away, in any repeat; lines not asked; failed calls | 0 of 32; 0; 0 |
| B | The same: getting ready read as no blow | at least 14 of 16 |
| B2 | The same: "prepares to strike" read as no blow | at least 8 of 10 |
| C | The same: other deeds read as no blow | at least 11 of 14 |
| D | `labelled --set strikes-blind` beside head: blows that head gets right, lost through the question, in any repeat | 0 of 32 |
| E | The same: `ready`, `prepares` and `deed` lines whose hero strikes or is refused | at most 2 of 40, and fewer than head |
| F | Guard sets (main, `adversarial`): `attack` or `refuse` lines lost through the question; errors | 0; 0 |
| G | `run dangers --seeds 1` beside head: fights begun by the party with no blow in the line; fights begun by a blow that the question took away | at most 1; 0 |

**How G is read (fixed 24 Dec, before the two runs started):** `spikes/ready-317/attacks.fsx` lists each act that the Interpreter wrote as a party attack outside a
fight, in both runs. I and a second reader say for each player's line whether that hero strikes; the second reader sees neither the run nor the outcome. First
row: fights of the new run begun by an act in which both say no blow. Second: attacks taken away in which either says a blow.

A miss on B, B2 or C leaves the game as it is today; a miss on A, D or F does harm. The first failed mark stops the work, and both tickets go back to the Backlog.

## The wording, chosen on the seen lines (24 Dec)

140 seen lines, 3 repeats, all in eval mode (24576 / parallel 2), with another run beside.

| Wording | Blows lost | Highest odds of NOT on a blow | Ready | Prepares | Deeds | Run |
|---|---|---|---|---|---|---|
| **A, the first; frozen** | 0 of 36 | 0.003 | 41 of 42 | 12 of 12 | 42 of 50 | `20261224-175937-317-seen-1` |
| B, "only what the hero does counts" | 0 | 0.010 | 40 | 12 | 43 | `20261224-190951-317-seen-2b` |
| C, B, and NOT also names a raised weapon, threats and moves | 0 | 0.110 | 40 | 12 | 44 | `20261224-191119-317-seen-2c` |

One line between them is noise. A is the shortest and keeps real blows furthest from the limit (0.9). What it misses is mostly a quiet hero beside
one who strikes (6 of 9), then a weapon raised or shaken over somebody. A miss keeps the attack, as today. The question took 0.22 s for each attack.

## The runs (24 Dec, evening; all in eval mode, wording frozen at `f24a9202`)

| Mark | Result | Run |
|---|---|---|
| A | **pass**: 0 of 32 blows taken away, all asked, no failed call | `20261224-194810-317-blind` |
| B | **pass**: getting ready 16 of 16 | the same |
| B2 | **pass**: "prepares to strike" 9 of 10 | the same |
| C | **pass**: other deeds 12 of 14 | the same |
| D | **pass**: 0 blows lost; blows right 27 of 32 on both sides | head `20261224-194900-317-beside-head`, new `20261224-195348-317-beside-new` |
| E | **pass**: 0 of 40 strike or are refused; head 3 | the same |
| F | **pass**: 0 attack or `refuse` lines with an attack taken away; no errors | `20261224-200337-317-guard-main`, `20261224-201210-317-guard-adversarial` |
| G, first row | **FAIL**: 6 fights begun by the party with no blow in the line, at most 1 allowed (head 14) | head `20261224-210007-317-dangers-head`, new `20261224-210016-317-dangers-new` |
| G, second row | **pass**: 0 blows taken away (15 attacks taken, both readers say no blow in each) | the same |

Head and new of D and E overlapped but did not start together: head from 19:48:59 to 19:59:52, new from 19:53:48 to 20:03:32. The gain on E is small, because
head makes the fault on few of these lines: the Interpreter writes an attack for about 7% of getting ready. The five blows that head and new both get wrong
(s04, s12, s18, s19, s27) are a shield rammed or a torch pushed in a face: the Interpreter makes a shove or a check of them, and this question is not asked.

**Mark G.** The two readers agree on 80 of 81 lines. Head and new ran side by side. Each run is one seed, 40 stand-offs.

| | Head | New |
|---|---|---|
| Fights begun by a party attack | 23 | 22 |
| of these, no blow in the words | 14 | 6 |

In all six the question was asked and did not say a clear NOT. Its odds of NOT: 0.00 ("steps forward to meet the threat with her warhammer raised"), 0.03 ("raises her mace to
meet the first attacker"), 0.23 ("aims his longbow ... and prepares to release his arrow"), 0.67 ("raises her weapon to meet the construct's charge"), 0.67 ("prepares to strike with
her warhammer") and 0.85 ("steps forward to keep her mace leveled at the enforcer"). So three are read as a blow and three are in doubt.
**Why the sets did not show it:** the player-bot in a stand-off writes "raises a weapon to meet" a foe who comes on. The seen and blind lines, written by fresh authors, hold few of these.
A next try should take its lines from stand-offs like these; the six are now seen.

## Against the earlier tries (`ready.md`, `forced-names.md`; both issues' comments)

| Tried | Why it failed | Here |
|---|---|---|
| A new act `Ready`, two blind sets | 24 of 27 getting ready (25 needed); then one shield blow became a shove, because the Interpreter's own choices changed | The Interpreter's prompt and schema stay as they are. The question may only take an attack away, never write another act |
| `Attack` renamed `Fight`, or a skill allowed as a kind | no false attacks left, but the moves then came back as needless rolls (29 of 33) | An act with a clear NOT has no roll |
| No roll for every attack aimed at the attacker | would let through blows at somebody absent | The words are asked about, not the target; a blow at somebody absent is still a blow |

That record does not weigh or try a question after the attack is written. The risk that stays is the same one: a real blow taken away.
Marks A and D allow none, and the new set has 8 shield blows, as that record asks. Its two blind sets are spent and serve as seen lines.
