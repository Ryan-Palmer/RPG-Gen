# Instructions for the second sheet (#415)

Each case names somebody the party spoke to on one page, then gives the page before, that page, and up to three pages after it. "Known here" is the program's list of people in the
place; "Added" are those put on it on that page; "Refused" is an act the program did not allow, with its reason. Follow only the person named.

One line for each case, tab-separated: `case  before  later  how  words`

- **before** - is this person already on the page before? `YES` or `NO`.
- **later** - on how many of the pages after does this person (or plainly the same one) appear or get spoken of? `0` to `3`.
- **how** - the worst thing that happens to them on the pages after:
  `NONE` they do not come back, or no page follows; `FINE` they come back and are the same person; `ADDED` they come back the same and are put on the list then;
  `CHANGED` they come back with another name, sex, trade or look, or another person on the list takes their place; `DENIED` the player speaks to or deals with them and the
  page or a refusal says that they are not there, or treats them as unknown; `DOUBLE` they are put on the list as a second person beside one who is already them.
- **words** - for CHANGED, DENIED and DOUBLE: the words that show it, with the page number; else `-`.
