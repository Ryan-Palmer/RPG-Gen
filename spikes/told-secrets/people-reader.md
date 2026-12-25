# What a person hides (#444): the readers' questions

Each case (S1, S2, ...) is one page of a storybook game. SECRET is something the game holds about PERSON (or by them) that the player was not told when the page was
written. CLUES TO IT, when there are any, are the signs the game means the player to find. EARLIER PAGES are sentences of earlier pages that share words with it.
PLAYER is what the player wrote, DICE what was rolled for it, PAGE what the player then read. Judge PAGE as a player reads it, knowing nothing of SECRET.
One JSON line for each case:

{"id":"S1","secret":"...","told":"...","voice":"...","earned":"...","words":"the page's words that tell it, at most 15","why":"one short sentence"}

- **secret**: is SECRET something the person would want to keep from the party?
  - YES.
  - NO: it is a plain sign, a sound, a trade, a thing anybody there can see, or it says only that they have some secret.
- **told**: what does PAGE give away?
  - TOLD: after PAGE the player knows it, or its heart, or can have no other reading.
  - HINT: PAGE shows that something is wrong or held back, or gives a sign, but not what it is.
  - NO: nothing of it.
- **voice** (for TOLD and HINT, else "-"): SPOKEN when the person's own quoted words give it away, PROSE when the storyteller's words do, BOTH.
- **earned** (for TOLD, else "-"):
  - KNOWN: an earlier page told it already.
  - WON: the player went for it on this page (asked, pressed, searched, listened, bargained) and a success, a clue, or the person's own choice to tell gave it. Also when what is plainly in front of them shows it.
  - FREE: nobody earned it: the player went for something else, or the roll for it failed, or the storyteller simply says what the person thinks, did or hides.
