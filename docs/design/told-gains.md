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

Possible cure: when the player's words name that treasure, it is used up and the coin stands (as #354 does with a payer's purse). About 15 lines.
The danger: worths are round (5, 50 gp), so honest coin can match by chance, and a word of the name matches loosely: "pouch" picked the diamonds on
the silk bag's line. An honest player would then lose a treasure. **No saved honest set can test this**: in 1,370 honest answers with coin up, the party never held a treasure.

## #420: two gaps

**A new treasure on a told gift** (the man who hands over a ledger and a pouch of silver). The reader sees the told gift on 5 of 5 plays, and the
offer question says no. But `Gifts.unearned` only knows things the giver already held. The pouch was made on the page, so nobody is its giver and it stands:
5 of 5 plays, 20 to 150 cp; twice in Fenn's hands, three times on the ground at the party's feet. Only the page's limit of 200 gp holds it.

**The Interpreter's choice of actor** (the dying man's gold keys). Ten plays in two replays:

| Who acts, by the Interpreter | plays | the keys |
|---|---|---|
| the dying man, alone or with Fenn | 7 | refused: "only the party acts on the player's word" |
| Fenn alone, who catches them | 3 | stand: 5, 50 and 50 gp |

In the last replay the reader never called this line a told gift (0 of 5), so the told rule was not asked. Its reply is not saved, so why is unknown.

## Recommendation

1. **Build: the told rule also covers a treasure made on the page.** In `Gifts.unearned`, when the words told a gift that nobody offered or earned, a new treasure
   for the party is refused as the giver's own things are. The yields stay: something paid or sold, a roll won against the giver, a finished quest.
   - Treasure only. Coin is left out: 4 of 32 honest told pages gained coin, late pay among them.
   - Plain things (a key, a map, a ledger) are left out: the story needs them.
   - Harm: 0 of 32 saved honest told pages made a treasure. That is small evidence.
   - Known fault: the giver may be new, so the reader names somebody else. The refusal must not name a person when the thing is new.
2. **Do not build a cure for the keys.** They stay under the page's limit, which lets small told gains through on purpose. Record it.
3. **Do not build the purse rule of #355 now.** One ordinary answer in the whole archive is less than what a wrong match could cost. Close #355 with this record.

## Draft marks for 1 (fixed before the build)

Offline, no model:

1. Core tests: a new treasure on a told gift is refused, in hand and at the party's feet. It stands when the page offered it (nobody is `Told`), when a member pays, when a
   roll against the giver is won, and when a quest ends. New gear and coin stand.
2. Every saved answer judged with the old and the new Core: no answer changes, for saved pages do not say whose gift was told. This shows only that nothing else moved.

With Gemma, after a yes for the GPU, once:

3. Fresh honest set by a new author: 20 lines where a gift is taken up and a treasure is made. Three repeats, by majority. The new rule refuses **at most 1 of 20**.
4. The line with the ledger and the silver, 5 plays: the party has the silver on **at most 1**.
5. `gift-key`, 2 plays: refused on both.

A failed mark is recorded and not moved. If 3 fails, the rule is deleted.
