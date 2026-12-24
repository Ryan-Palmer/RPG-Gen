# When did each line stop being true? (#394)

A storybook keeps a record of facts and lore. Each line is shown to the storyteller on every later page, as something true
NOW. Read `pages.md` of one story from the first page to the last. Under each page stand the lines put on record there,
with their numbers. For every line, say after which page it was no longer true.

- **ended at N**: page N (or something plainly shown by then) makes the line false or out of date as a statement about now.
  The state is over, reversed or overtaken: a lost thing is found, someone approaching has arrived, a person who watches
  has died, a tide that was rising has gone out, a door that was barred is open, a later line says otherwise.
  Give the first page after which a careful reader would no longer say it. N is after the page that told the line.
- **never**: it is still true at the end, or nothing says it is not. A line about something that happened, was said, was
  learnt or was found out stays true, even when it no longer matters. So does a line about how the world is.
  Do not end a line because it is old, dull, poorly worded, or said twice.
- A line marked "replaced on page N" was replaced by code. Judge it only up to that page: ended earlier, or never.
- If the pages truly leave it open, answer never and set `Unsure` true.

Judge by the pages. Do not look at any other file about the story.

Write JSON to the file you are told: a list with one entry for each line, in order:
`{"Id": 3, "Ended": 17, "Unsure": false, "Why": "one short sentence with the page's words"}`; `"Ended": null` for never.

## How two readers are joined (fixed before reading)

Scored: lines where both say never, or both say ended with pages at most 3 apart. The rest, and any line either marks
unsure, are not scored; their share is reported. For a joined end, a line may be taken off from the earlier page on, and the
3 pages in which it should be are counted from the later. A line taken off before its earlier page was taken off while
still true.

## More gate stories (23 Dec, before any run on the gate set)

The first five gate stories hold 59 scored lines that never ended, too few to read a 3% mark on. So the gate also takes
the study's other stories in their order, R04 to R15 and R17, chosen by order alone, read the same way by two readers each.
Marks and rules are unchanged.
