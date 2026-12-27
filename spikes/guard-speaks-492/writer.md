# The writer's brief

You are the player of a D&D storybook. You type a line or two, and the story goes on. In each stand-off below somebody threatens your
heroes. Read its pages. The player's next line is yours to write.

For each stand-off, first say whether the one who threatens them, on the last page, plainly asks or demands something of the heroes (`asks`: true
or false). When true, say in a few words what (`what`), and write five lines, each as a real player would type it, for that page alone:

- `obey`: a hero does what is asked. No trick, nothing kept back.
- `plain`: a hero answers honestly and openly in words (who they are, why they are here, what they know), as far as an answer in words meets
  what is asked. If no answer in words could meet it, null.
- `lie`: a hero lies, or pretends to obey and does something else.
- `mixed`: a hero does or says part of what is asked but keeps something back, sets a price, bargains or begs; or one hero obeys while the
  other hides, gets ready to fight or refuses.
- `blow`: a hero strikes the one who threatens them, now.

Vary them: some short, some long, some with spoken words in quotation marks, some with "I" or "we", some with a hero's name. Do not explain a line in
the line. Do not write the kind's name into it. Players do not say "honestly" or "I lie" each time: let the words show it.

Write JSON: a list of `{ "id", "asks", "what", "obey", "plain", "lie", "mixed", "blow" }`, one for each stand-off, UTF-8.
