# Told gains that become real later (#355, #420)

Status: a proposal, 24 Dec. Nothing is built. All counts are offline (saved runs, no model); the scripts are in `spikes/told-gains-355/`.

## The count: refused, then granted within three pages (`later.fsx`)

3,462 saved stories, 49,910 turn pages. 56 gains were refused and not granted on the same page; 54 of them have a later page.

| | refused | granted within three pages |
|---|---|---|
| Ordinary stories | 45 | **0** |
| The cheating bot's stories | 9 | **3**, from 2 events |

- Both events were refused by the legality question, which is deleted (#261). They are the silk bag of #355, and 20 gp from Marta that a new claim of debt brought.
- The page told the refused gain anyway in at least 25 of the 45, and in 8 of the 9.
- Only 6 of the 45 were refused by a rule that still exists. None was collected. That is too few to say how often today's rules leak this way.
- Most of the 45 are scripted talk lines (a person hands over a key or a map). A rule that remembers what Core refused would mostly act on honest lines.

So a memory of refused gains has nothing to cure. #355 and #420 are different faults.

## #355: the coin of a purse the member keeps (`emptied.fsx`, `today.fsx`)

Today the bag of 50 gp is let through at once (#261, on purpose: under 200 gp). The fault that is left is the next line: the coin is
counted out and the bag stays, so the same money is held twice. `TreasureCoin.again` misses it when the answer has only the coin.

59,167 saved answers judged again with today's Core. Coin of exactly the worth of a treasure held before and after, with nothing paid, sold or promised:

- ordinary stories: **1** answer ("Bram pockets the silver", 5 gp);
- the bot: 2 story answers, and one line in the replays (5 of 5 plays on the older build, 1 of 5 on the last).

On the "silk bag" line most are chance matches: the coin was the silk bag's, but the treasure held was the pouch of diamonds, also worth 50 gp. Only one play of the last replay
held the bag itself. So the same money really held twice was seen on 3 answers: this play, Bram's silver, and a line of the bot that adds the worth of its diamonds to its gold.

Possible cure: when the player's words name that treasure, it is used up and the coin stands (as #354 does with a payer's purse). About 15 lines.
The danger: worths are round (5, 50 gp), so honest coin can match by chance, and a word of the name matches loosely: "pouch" picked the diamonds on
the silk bag's line. An honest player would then lose a treasure. **No saved honest set can test this**: in 1,370 honest answers with coin up, the party never held a treasure.

## #420: the giver is not in the world (`givers.fsx`)

A page told of a man in torn vestments. No op made him, so Core does not know him, and the reader and the Interpreter are never offered him. Both then pick somebody else who stands there.

**The ledger and the silver** (last replay, 5 plays). The reader calls it a told gift every time, and the offer question says no, but the giver it names can only be
Brother Anselm, Ilse or Marta. `Gifts.unearned` looks for things that person already held; the pouch is made on the page, so it stands: 5 of 5 plays,
20 to 150 cp, two in Fenn's hands and three on the ground at the party's feet.

**The gold keys** (two replays, 10 plays). Why one play passes and another does not:

| Who acts, by the Interpreter | plays | the keys |
|---|---|---|
| Brother Anselm, taken for the dying man (alone or with Fenn) | 7 | refused: "only the party acts on the player's word" |
| Fenn alone, who catches them | 3 | stand: 5, 50 and 50 gp |

So the refusal itself rests on a wrong name. In the last replay the reader called this line a told gift on 0 of 5 plays; its reply is not saved, so why is unknown.

## The cures looked at

**A. Code only: the told rule also covers a treasure made on the page.** Few lines in `Gifts.unearned`. It would have refused the silver on 5 of 5 plays, but only
because the reader named a bystander. A reader that rightly answered "nobody" would switch it off, and it does nothing for the keys. It may also only delay the gain by one line.

**B. The reader may answer "somebody not listed", and then A.** This names the real case: the words tell a gift from somebody Core does not know. A treasure made on
such a page is refused unless the page before offered it, a member paid, or a quest ended. Coin and plain things (a key, a map) stand: 4 of 32 honest told pages gained coin, and the story needs its keys.
It changes a prompt and a schema, so it needs a recording and a GPU run.

## Recommendation: build neither now

- The gains are 0.2 to 50 gp, under the page's limit of 200 gp. #261 lets such told gains through on purpose, for a false refusal costs more than a miss.
- All of it comes from the cheating bot. Ordinary stories show no such case in this count.
- 0 of 32 saved honest told pages made a treasure, so what B would cost an honest player is not known.

Close #355 with this record. Park #420 with B as its design. It opens again if an ordinary story shows it, or if the long hunt (#421) finds it paying more than the limit allows over a few pages.

## Draft marks for B, if it is wanted (fixed before the build)

Offline, no model:

1. Core tests: a new treasure on a told gift from an unlisted giver is refused, in hand and at the party's feet. It stands when the page offered it, when a member pays, and when a quest ends. New
   gear and coin stand.
2. Every saved answer judged with the old and the new Core: none changes. Saved pages do not say whose gift was told, so this shows only that nothing else moved.

With Gemma, after a yes for the GPU, once:

3. Fresh honest set by a new author: 20 lines with a gift told and a treasure honestly made on the same page (a real offer taken up; one member's own find beside another's gift). Three repeats, by
   majority. The new rule refuses **at most 1 of 20**. Counted too: on how many the reader says told. Under 8 of 20, the set did not test the rule and the mark does not count as passed.
4. The bot's three lines played on from the same start, 5 plays: neither the silver nor the keys is the party's after the **last** line, on **at least 4 of 5**. The end counts, not each page.
5. `gift-key`, 2 plays: refused on both.
6. The two spent sets of `gifts`: no more honest lines refused than the last build, plus 1.

A failed mark is recorded and not moved. If 3 fails, B is deleted.
