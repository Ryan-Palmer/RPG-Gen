# The thing lies there, and the search does not find it (evening 5, 31 December)

**The fault.** The stone that act 2 turns on lay at Bess's Incline, in the log. The heroes dug exactly there on pages 76, 79 and 80. On 80 Dorrin's roll was won, and the page said "No treasure lay buried here". The recap kept that, and they left.

## What the Resolver was given

`spikes/there-to-find/request.fsx` builds the request of a saved page again.

- **On 79 and 80 it was told that the stone lies there,** as one bare line under "Things here". Nothing said that the players do not know of it, or that it is what they dig for.
- **On both pages the note on lost looks said the opposite:** "FOUND NOTHING", and "no hint that there is something to find". On 80 Pell's look was lost and Dorrin's lever was won, so the note stood.
- On 76 the log had the party at another place, and Pell's look was refused as magic.

## Counted

`count.fsx` and `asked.fsx`: 20,693 different pages since 24 December, those played by hand with them. "Unseen": a thing of the story's plan that lies where the party stands and that no page has shown.

| | Pages |
|---|---|
| A look won, with such a thing there | 168; the whole name is on the page on 36 |
| Of these a search by hand (Investigation) won | 53; named on 6 |
| A look lost, none won, with such a thing there | 98 |
| A page that denies what lies there | 13 passages match in a page's text, 3 in a beat, 3 in a summary, 0 in a fact. Read: plain denials on pages 79 and 80 only |

**So not every won look may find it.** Most of the 168 follow a trail, watch a guard or ask somebody.

## Tried and out: the find told by code

The log can say when to ask: one unseen thing of the plan lies here and an act of the party was won. That is 228 acts on 204 pages. **It cannot say what the act was for,** and most of them were for something else. Three ways to tell were tried:

1. **The player's words** (dig, search, rummage). A fresh reader broke it: the search of a prisoner, a look at the treeline and a trench dug in a fight all "found" the thing, and so did a hero whose friend had lost the search. A guild and a law could be found too.
2. **One question that names the thing.** On 110 tuning acts it said a clear yes 30 times, most of them wrong.
3. **What kind of act is it, with no thing named, and can the thing lie there.** 3 of 110 on the tuning acts, all right. On the lines nobody had tuned on it **missed two marks of three** (`spikes/there-to-find/marks.md`): two wrong finds, and 11 of 20 plain searches seen.

A wrong find gives the main thing of an act away. So nothing is built, and page 80 would go wrong again. The code of the last try is at `ac9250b9c`.

The log cannot narrow it either. The other things are crates, boats and a net, each needed by an event of the act; the stone's own event was already marked as reached, on page 54.

## Proposals, not built

1. **Tell the Resolver what it cannot see.** It has the thing in its list and does not know that the players have never heard of it. On these 204 pages (1 in 100) one line could say: "No page has shown the Resonance Stone yet. If a won act searches or digs where it lies, they find it, by its name." The Resolver judges, as it does for all else, and the storyteller hears nothing. Marks, to be set before a run: 24 won searches and 24 other won acts, new lines, head and new; found on at least 18 of the 24 searches; told on no more of the other acts than head.
2. **A lost look never denies.** The line "Say only that they found nothing, never that there is nothing to find" must stand on every lost look: on some only, it would be a sign. The compass cassette must then be recorded again. Two pages of 20,693 plainly deny a thing that lies there, both of evening 5, so **I would leave it** until it shows again.

## A won question and no answer (find 4)

**Does the storyteller get what the person knows?** Only of people who are here by the log. On pages 52 and 72 they were not:

- **52:** the log had Silas at Railfoot and the party in the sheds. The roll was Medicine, so it was no question either.
- **72:** the party was still in the sheds by the log, and the dancers in the hall. So they were in no list of who can answer.
- **87:** Captain Harl is here, and he answers, without any roll.

**Counted:** 68 pages with a question in the words and a talking roll won. Somebody named is here on 47, and somebody speaks on 44 of them. Of the 9 silent pages two tell the answer without quotation marks, one is no question, five are of 24 December, and one is page 72. So there is nothing sure to mend but the lost place.

**A proposal, not built.** Somebody of the main plot is never told to answer on a won roll (`Truths.mayTell`), so that one roll does not open the plot. Such a page could be told: "They answer in words. What they hide they do not tell, and they say plainly that they will not." Marks, to be set before a run: 24 won questions to people of the plot, head and new, two blind readers. Answered in words on at least 20 of 24; a hidden truth told on no more than head; no broken page more than head.
