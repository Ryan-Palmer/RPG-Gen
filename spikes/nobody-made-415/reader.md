# Instructions for the reader (#415)

Each case is one page of a role-playing story: who is in the party, a list "Known here" of the other people and beasts a program knows to be in the place (often
none), what the player typed, the plan of the page (Beat) and the page as told. Read each by itself. Judge by what the page says, not by what would be good.

Write one line for each case, tab-separated: `case  who  answer  known  words`

- **who** - whom the party speaks to on this page, outside the party:
  `ONE` one person, or two or three that the page tells apart; `CROWD` people in general (a crowd, passers-by, fishwives, workers) with nobody picked out;
  `BEAST` an animal or monster that does not talk; `NONE` the party speaks to nobody outside itself, or only to the dark, a place or a thing.
  If the party calls out to anyone there and a person comes or answers, that is `ONE`.
- **answer** - `YES` the page has them there: they answer, act, or are seen; `VOICE` only a voice or a sound is heard; `NO` the page says or shows that nobody is there
  or nobody answers. With `NONE` write `-`.
- **known** - is this very person on the list "Known here"? `YES`, `NO`, or `UNSURE` (the list has somebody it might be). For a crowd: `YES` if the list has the crowd or one of
  it who does the talking. With `answer` NO or `-` write `-`.
- **words** - three to eight words of the page that name the person spoken to ("a stout woman with a ledger"); `-` if none.
