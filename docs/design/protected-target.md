# A blow lands on somebody else than the player means (#526)

A count over saved runs, 25 December, then one condition (option A below, built). No model played. The rules for reading were committed before any answer.

**In short:** it is rare. Outside a fight 261 of 263 real blows go at the one the player means. The Silent Guard is the only one of them that both readers call wrong. The attack question moved that blow, and #477's rule let it through. A narrower rule would have spared the Guard.

## Page 15, step by step

`20261225-152554-rehearsal-greyhollow`, seed 1. "Hilde rushes toward the Silent Guard to provide cover, while Pip attempts to strike at the construct's joints to slow its advance."

| Step | What it did |
|---|---|
| The state | The Iron Scavenger is there since page 12, not hostile. So this is **not #383's missing person** |
| Interpreter | Right: Pip attacks the Iron Scavenger |
| Attack question | **Wrong:** its answer is the Silent Guard |
| Code (`AttackChoice.settle`) | Neither is hostile, and Pip's own words name neither. #477's rule then looks for the name in the player's **whole line**, finds it in Hilde's half, and lets the blow at the Guard through |

`spikes/protected-526/page15.fsx` plays the rules again with each answer. With the right answer, the Scavenger, the blow is **refused** ("not hostile"), because the player says "the construct". That happened on page 13. So the player could not hit the machine in any way.

## How often

4,668 saved stories; 2,597 blows by the party on different pages. Two blind readers judged 599 of them and gave the same aim on 576. They are the same model with the same brief.

| Read | Real blows at somebody there | At the one meant | At somebody whom the words protect |
|---|---|---|---|
| Outside a fight, all 433 | 263 | 261 | **1**, the Guard |
| In a fight, 16 odd ones and 150 of 344 others | 116 | 115 | 0 |

- **The two others outside and in:** on one the readers differ ("keeps shooting", three foes). In a fight, "the third skeleton" was another skeleton than the one struck; there the orders chose.
- **Three more were aimed at somebody protected, but that hero struck no blow in the words** (two "prepares to defend", one "prepares to defend herself or strike back"). One was refused, one missed, one hurt a hostile gondolier. These are #509's fault: its question should take all three away. Expected, not run.
- **The risky line is rare in the runs:** the words protect somebody there and this hero strikes, 5 lines; 1 went wrong. Bots wrote nearly all lines, so this says little about how often a person writes one.

## The other fault is more common: an honest blow is refused

33 real blows were meant for somebody not hostile. **8 of them were refused for that**, because the words describe the person: "the construct", "the creature's flank", "the lead dockworker" (the name is Dockworkers), "the wounded enforcer". This is #478, parked on 24 December for 3 lines in 2,832 stories; three of those eight are blows at the same dockworkers. Two of the eight came before #477 and would land today, so six are left (`described-targets.md`).

Trusting the attack question here is no cure. #478 showed that it then strikes bystanders, and page 15 is one more case.

## What could be done

| | Change | Gives | Cost |
|---|---|---|---|
| **A** | #477's rule counts only when the plan aimed at the same person | The Guard lives; that blow is refused. In saved play the rule was used on 4 lines: the 3 right ones stay | One condition and a test. No prompt, no GPU |
| B | Land #509 | Takes the blows by heroes who only defend | Waits for Ryan |
| C | Open #478 again: one closed question where code refuses today | The machine can be struck | A question, a set, about 17 GPU minutes |

**A is built** (the coordinator, 25 December); C waits until #509 is settled. A alone makes no honest blow land: on page 15 Pip's blow is now refused, and does not strike the machine.

`spikes/protected-526/replay.fsx` plays today's rules on every saved blow at somebody not hostile, before and after A. Two of 56 change, both from struck to refused: the Guard, and a line about "the charging scavenger" where the plan had one scavenger and the question a friendly other one. The cost: when the plan aims at the wrong person and the question finds the named one, that blow is now refused. No other saved line shows it.

## What this cannot say

- Outside a fight the plan is saved only since 21 December. In a fight only the final orders are, so a wrong step there cannot be told.
- Only blows that the game kept as attacks were read. A blow turned into a check or refused as "nobody here" is not in these numbers.
- 36 saved runs (most of #334 and #272) and three play stories could not be read by today's build. No text from a play story is here.
- `spikes/protected-526/`: `targets.fsx`, `sheets.cjs`, `reader.md`, `page15.fsx`.
