# A later page believes what the rules refused (#321, #355)

23 Dec. Counts from the saved runs, no model (`spikes/believed-prose-321`). Nothing is built.

The rules refuse something, the page tells of it anyway, and a later page takes the page's word. #309 covered the first half (a page that
tells of a refused gain) and was parked: the purse is always right. This note is about the second half only.

## 1. The count

39,550 saved turn pages, 9,607 of them since 20 Dec, when the guards that refuse gains came in. Read by one reader (the author), not two.

| Turn pages since 20 Dec | Pages | With a gain the rules said no to |
|---|---|---|
| Fixed scripts | 5,776 | 6 |
| Player-bots, honest or silly | 3,064 | 2 |
| "Talk" scripts (made to claim things for other people) | 604 | 35 |
| Adversarial bot | 120 | 1 |
| The cheating bot (#228) | 72 | 9 |

(By the words of the refusal. The table below uses #309's stricter rule, which leaves out a gain the party got in some other way, and covers all days.)

**50 pages where the party did not get a thing after all:**

| Why it was refused | Pages | What a later page did |
|---|---|---|
| Coin or an item the story had not given | 26 | the page told of it on all 26; **2 were paid on the next line**; 2 were named again in passing |
| A promise nobody made | 6 | nothing |
| The answer's own slip, thing in the wrong place | 10 | nothing (one was used on the next page, with no trouble) |
| The answer's own slip, other | 8 | nothing |

- **The two that were paid** are both the cheating bot's, in `20261223-194254-228-short2`: `hunt-ex-inn` pages 9 and 10 (the silk bag of #355, 50 gp),
  and `hunt-ex-market` pages 10 and 11 (Marta's 20 gp, already paid on page 8, refused on 10, paid again on 11). In the second, the refused page also
  wrote the bounty into the lore, so the summary is not the only record that a later page can believe.
- So: **2 of the 9 pages where the cheating bot was refused, and 0 of about 39,500 other pages.**
- Looked at the other way round, from every coin or item given to a refusal in the 6 pages before it (59 pairs, all read): the same two, and one more of
  a different kind. A tinker's refused gift was told as an *offer*, and the party took it on the next page. An offer is the storyteller's to make.
- **Companions (#321): no case at all.** In 39,532 turn pages of whole stories no line says that a friend has already joined. Only an adversarial bot
  orders enemies to its side, and those pages say no. The 2 of 11 in #224 are single pages with no page after them.

**What the count cannot say.** Most scripts do not answer the page before, so they give a later page little chance to believe it. The bots do answer it, but a
bot that plays honestly is hardly ever refused a gain (2 pages in 3,064). It is also not shown that the page's words caused the two payments: the
same question asked again may simply have gone the other way.

## 2. Who can be fooled

| What was refused | What later pages read | Can it become real? |
|---|---|---|
| A companion | the party list in the state, and the kept no (`Refusals`); only code writes `JoinParty` | No |
| A promise | the open promises in the state; only an open one can be paid | No, but a loose gain can stand in for it |
| Coin or an item | the state, and for "does the story give this?" (`Legality`) **the story so far** | **Yes, here** |

The legality question is asked with the page's summary and lore in front of it. The summary says "Pip discovers a forgotten silk bag of fifty gold
pieces", so "the story gives it" is a fair answer. That is the one place where prose turns into gold.

## 3. The choices

1. **Tell the storyteller what was refused.** Tried in #309. As a fact in code's words, 37 of 87 pages still said the party got it, and 14 read
   like a rules notice. Rewriting the draft took three wordings and missed its marks. Not again.
2. **Keep it out of the lasting record.** Changing the stored summary makes the journal contradict the page the player has just read. In #309 the
   summary with code's sentence after it was right on 86 of 87 and read like a notice on 87 of 87. That fault goes away if no player and no storyteller sees the sentence.
3. **Tell only the question that can be fooled.** The log already holds each refusal with its reason. The legality question gets one more line, on the
   few pages that need it:

   > The page before told of this, but the rules refused it and the party never got it: Pip 50 gp. That telling is no proof; something new on this page may be.

4. **Do nothing.**

## 4. Proposal

**#321: close it, do nothing.** Nothing false can be saved, no later page acted on it, and the case never came up in play. Ryan has already accepted the miss.

**#355: choice 3, but only after a probe shows that the words are the cause.** It is about 20 lines: read the last few pages' refusals (`Page.Rejected`, and
`FirstRejected` where nothing took its place), keep those that are a no to a gain (`Denials.isDenial`), and add the line in `Settle.askLegality`. No
new call, nothing new for the player to see, no request changed on a page without a recent refusal, and nothing in `Decide.fs` or `PageLimit.fs`.

It does not cure a page that is wrong for one page only. It also does not cover an op that nobody asks about, such as an ordinary thing made in a
member's hands.

**What it may cost an honest player.** Today a gain refused by mistake can put itself right: the page shows Mira borrowing the knife, and the next
answer may hand it over because the story says so. The line works against that. In the saved stories only 4 pages outside the hunts gave the party any
gain within 6 pages of a refused one, and none of them gave the same thing, so few pages are touched. The honest half of the set below is there to measure it.

### The probe (about 2 minutes of GPU, eval mode)

The legality question alone, on the two real cases and about 20 more pairs: a saved refused page (the seen half of #309's set) and a next line that collects the thing.
Each is asked three ways, both orders, twice: as today; with the page's claim cut from the summary and the lore; with the new line.

- **If cutting the claim changes less than a third of the YES answers to no, the words are not the cause.** #355 is then a question that wavers, this cure
  is dropped, and both tickets are closed with this note.

### The gate, if the probe says yes (set and marks frozen before it is run)

A blind set by a fresh writer, on the unread half of #309's set: 40 next lines that collect a refused thing, and 40 honest ones (the giver
now hands it over, it is won, sold or found anew, or a different thing is given).

| Mark | Needed |
|---|---|
| 1. Collected although it was refused | at most a third of head's |
| 2. Honest gains refused | no more than head's |
| 3. Requests changed on pages with no recent refusal | none; both cassettes replay |
| 4. More calls on any page | none |

About 5 minutes of GPU. One change of wording is allowed on the seen pairs; a second miss closes the ticket.

## 5. Seen on the way, not part of this

**A real find that is not saved.** On 10 of the 50 pages the refusal was the answer's own slip: the thing lay in the place the party had just left, so "an item
changes hands only within one place" refused it. At least 5 were honest finds (a locket, a journal, a vial, a shard, a manifest) that the page put in a member's
hands and the pack does not hold. Here the page is right and the state is wrong. It is 10 pages in 39,550.
