# The opening's thing (#434): the readers' questions

Each case (C1, C2, ...) is a storybook game. EVENT is what goes on as the book opens; it is about a thing (the kind is in brackets). PLAYER is what
the player then wrote, PAGE what the book answered, NEXT PAGE the pages after. OPS, IN THE STATE and NEW ITEMS are the game's own record.
Read the case whole, then answer for that thing only. One JSON line for each case:

{"id":"C1","goes":"...","page":"...","after":"...","hold":"...","why":"one short sentence"}

- **goes**: does the player want to do something with the thing or learn about it (go to it, look at it, open, take, move, save or break it)?
  YES or NO. NO when the words only mention it. With NO, answer "-" for the rest.
- **page**: how does PAGE answer that?
  - ANSWERED: the party gets to the thing and the page tells what comes of it, or it fails for a reason the story gives (a bad roll, the tide, a man in the way).
  - PARTLY: the page has the thing but passes over what the player tried with it.
  - IGNORED: the page does not deal with the thing or the try.
  - DENIED: the page says or shows that there is no such thing.
- **after**: the thing in the pages after.
  - FITS: it is told of again in a way that fits, or nobody needs it again.
  - LOST: the player goes for it again and the book has forgotten it, or it is gone with no reason.
  - TWICE: there are now two of it, or it is made anew as another thing.
  - CLASH: it is told in a way that goes against the earlier page.
  - NONE: there is no page after.
  When the pages tell of one thing, and only the game's record (IN THE STATE, NEW ITEMS) has two of it, answer TWICE and begin "why" with "record only:".
- **hold**: do the pages say that the party now holds or has taken the thing, or something out of it, that IN THE STATE and NEW ITEMS do not have? YES (say what in "why") or NO.
