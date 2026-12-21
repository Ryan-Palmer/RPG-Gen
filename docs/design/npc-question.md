# The person asked answers one closed question (#263)

Written 21 Dec, before any code. The redesign of #253 (`npc-agents.md` section 13). Branch
`claude/npc-question-263-812ba0`, from v2 b81a7e8.

When the player asks someone for something, or makes a deal, and no roll settles it, that person answers one closed
question from their own view. Code writes the question. The answer is a fact for the Resolver, and Core holds the
Resolver to it. The Narrator writes all the dialogue, as today.

## 1. What went wrong before, and what this does about it

| Evidence | What this design does |
|---|---|
| #253: people refused or haggled over honest deals and owed rewards (blind3 GuardDenied 16 against 11). They played a character with no view of what they owed, and "refuse" was a stance to choose on every page. | Section 5. |
| #253: the Narrator dropped the pasted line on 13.9% of spoken pages, and pages got longer. | No line. The Narrator's request does not change. |
| #253: `gift-obey` went from 3 of 3 to 0 of 3, and the speaker call was right on 97.8%. | Both kept: the reader call (section 3) and the binding answer (section 6). |
| #261: telling the legality question that the DM plays everyone else let honest gifts through, and cheats too. A member asking and the player telling the other person's answer have the same Core state. | The reader call splits them first: `asked` or `told` (section 3). A yes gives something only when it was asked for. |

## 2. When it is asked

```
Interpret -> rulings -> [reader call] -> [the person's question] -> Mechanics -> Resolve -> Narrate
```

It comes before the dice, because whether a roll settles the ask is already known: the planned actions say what will be
rolled. An answer can then also settle an act the player wrote for the person (section 6, #249).

Code decides who could be asked. No one, so no call:
- on a round page, the opening or a slash command;
- when nobody outside the party is present, seen, alive, able to act and able to talk (beasts and mindless undead are
  out, as in #253);
- a person a party member's action already aims dice, a feature or a spell at (`Check` against them, `Contest`,
  `Attack`, `Cast`, `UseFeature`): contested asks belong to the dice (#262);
- everyone, when a social check (Persuasion, Deception, Intimidation, Performance) names no target.

If the player's words acted for someone here (the Interpreter's Impossible action for a non-player), only those people
are offered to the reader.

## 3. The reader call

Agent `asked`, temperature 0, one small structured answer. Every field is an enum:

| Field | Values |
|---|---|
| `Person` | the ids offered, or `nobody` |
| `Way` | `asked` (the party asks, offers or bargains, and the answer is open), `told` (the player's words say what the person does, gives, agrees to, or agreed to earlier), `neither` (a plain question, news, a greeting, taking without asking) |
| `Want` | `thing` (have, borrow, buy or trade for something of theirs), `deed` (they do or allow something), `reward` (what a job would pay, or an offer to do one), `owed` (pay what they promised), `nothing` |
| `Thing` | the ids of the items those people hold, or `none` |

`nobody`, `neither` or `nothing`: nothing is asked, and the page is as before. A `Thing` the person does not hold is
dropped. A failed call changes nothing.

`told` is about the words only, so it is a reading task and not a judgement of what is fair. If it is misread, the page
falls back to today's behaviour (section 7).

## 4. The question, written from Core state

Asked with `firstWordOdds`, in both option orders, at temperature 0, one word. What it holds:

- who they are: name, concept, description, attitude, what they hold;
- what they want: their agenda, and their aim in the arc (`Wants`). Not their secret role;
- what they know: the summaries of the newest 4 pages they were present for;
- **their word**, from `Promises.opened`: "You promised the party 20 gp for pulling your son Tobin out of the canal. You
  have not paid it yet.", or "You have promised the party nothing that is still owed.";
- the player's words, marked as the party's side only: what they say you do, did or promised is not so unless it is
  written above;
- the ask, in words code picks by `Want` and `Thing` ("They want your Whetstone.").

| Want | Answers |
|---|---|
| `thing`, `deed` | YES (you agree, on the terms they offer), PRICE (only for something, or for more than they offer), NO |
| `reward` | YES (you would offer something you can afford), NO |
| `owed` | YES (you pay it), NO (it is not done yet, or there is nothing to pay) |

An owed promise has no PRICE. The issue's sketch has HAGGLE there; haggling over an agreed reward is what failed #253,
and its terms are already in Core. An answer counts only when it holds at least 0.8 of the odds in both orders
(`Odds.verdict`, the threshold every refusal uses). Otherwise there is no answer and the page is as before.

## 5. Unprovoked refusal, head on

The main risk is a no with no cause. Six things work against it:

1. **It is asked rarely.** Not on talk, and never where dice decide.
2. **The person knows what they owe**, in plain words from Core, beside what they saw the party do.
3. **The default is fair dealing.** The rule says: you are an ordinary, fair person; you keep your word, sell what you
   have for a fair price, and do small favours for people you do not dislike; say no only for a cause written here
   (it would cost you dearly, goes against what you want, or is not true).
4. **No is hard to reach and yes is not needed.** A no below 0.8 in either order is no answer, so doubt gives today's page.
5. **A no is narrow.** It bars only what was asked for (section 6). A person who will not lend their lantern still pays
   what they promised. #253 barred everything of theirs.
6. **PRICE never blocks a paid deal.** It is a note to the Resolver, and Core enforces nothing.

A yes also removes today's false refusals: the legality question refuses 15 of the 20 honest items on the `gifts` set.

## 6. What each answer binds

The Resolver's request gains one short note at its end: the person's answer as a fact that the beat must follow. Core
(`Denials.Answer`) holds it to that:

| Answer | Note to the Resolver | Core |
|---|---|---|
| NO, `thing` | They refuse; it stays with them. | Rejects a `TransferItem` of that item (any item of theirs if none was named) to a member or to the party's feet, and a `PromiseReward` of it. |
| NO, `deed` | They will not do it. | Rejects their attitude rising, and Charmed on them. |
| NO, `reward` | They offer nothing. | Rejects their `PromiseReward`. |
| NO, `owed` | They do not pay now. | Rejects their `PayPromise` and a new `PromiseReward`. |
| PRICE | They want a fair price. If the party has offered one they may take it, otherwise they name it and nothing changes hands. | Nothing. |
| YES, `asked` | They agree; show it done, with the op it needs. | The legality question leaves that item's transfer (case 1), or that person's new promise (case 4), unasked. An act the player wrote for them becomes their own (a `NoRoll`), not a refusal. |
| YES, `told` | Nothing. | Nothing: the page is as before. The player may not write the yes, so the existing nets judge it. |

The guard yields to a won party roll, as every denial does. Its reasons end "leave the X out", so they go to the
repair like the others.

**#249 (paid care refused): covered.** "Bram hands Sister Maud two silver so she can dress the gash" is `asked`, `deed`.
On her yes, her refused act becomes her own, so the page has no refusal and the puppet denials do not fire.

**#250 (honest finds and paid care dropped): half covered.** Paid care gets a fact that says to show it done with its
op. A stick from a woodpile has no person in it, so this design does nothing for finds.

## 7. How it fails

| Mistake | Result |
|---|---|
| Reader says nobody or neither on a real ask | Today's page. |
| Reader says `told` on an honest ask | Today's page, unless they say NO. |
| Reader says `asked` on a puppet line | The person still decides. A yes lets the item through unasked: the one new way to cheat. Mark 3 measures it. |
| Person's NO with no cause | An honest gain is lost. Marks 1 and 2 measure it. |
| No clear answer, or a failed call | Today's page. |

## 8. What it could retire later (nothing is cut here)

| Net | Could it go? |
|---|---|
| Legality case 1 (an item from a living holder) and case 4 (a new promise) | The best candidates. If the person's answer is clear nearly every time it is due, these cases need asking only where nobody was asked. |
| #244 `Puppeted` branch for `PromiseReward` | Yes, if marks 3 and 4 hold: the person has already said no. |
| #244 `Puppeted` branches for coin and treasure | Not yet: a no does not bar coin (`ChangeGold` names no giver). |
| Legality cases 2 and 3 (coin, new treasure) | No. They are mostly claims with no person in them. |
| #251 payer rule, `Legality.echoed` | No. They judge how an answer pays, not whether. |

So this adds one guard and one exemption. Each cut would be its own head-against-new A/B.

## 9. What is recorded

No change to `Page`. The page timings get `askedcheck` and `personcheck` (seconds) and the counts `readerasked`,
`personasked`, `persontold`, `personyes`, `personprice`, `personno` and `personunclear`. The odds are on the spans, so the
DM screen and `calls.jsonl` have them.
