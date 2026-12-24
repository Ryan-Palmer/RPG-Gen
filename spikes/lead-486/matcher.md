# The matcher's brief (#486)

You get two files. `key.tsv`: story number, build, id, LEAD PLACE, LEAD HOLDER, ACT PLACE, REASON, and a last field that you may ignore. `reader.tsv`: what one reader wrote
for the same stories: number, Where, Named, Why, How, Quote, Goal. Compare them story by story. Do not judge the stories.

For each story write one line, fields parted by a tab:

1. the story's number
2. **Place**: `LEAD` if Where is the LEAD PLACE, or the place where the LEAD HOLDER is; `ACT` if Where is the ACT PLACE; else `NO`. Other words
   for the same place count ("the netmender's" for "Netmender's Loft"). A wider or a different place does not.
3. **Reason**: `YES` if Why gives the REASON, in any words; `NO` if it does not, or REASON is `-`

No header, no other text in the file.
