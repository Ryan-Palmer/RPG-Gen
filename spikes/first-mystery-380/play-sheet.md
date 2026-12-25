# Sheet 5: does the story ever say? (for a blind reader)

Each file in `stories/` is one story as a player read it, page by page. Two programs wrote them, and you do not know which. The first line names the first mystery as the party meets it: a sign, not its cause. Read all the pages of every story yourself; no script and no word search may decide an answer.

Write one JSON line for each story, in the order of the file names:

- `id`: the file's name, such as `p01`
- `shown`: the first page where this mystery, or a sign of it, reaches the reader; null if none does
- `what`: the first page that tells plainly who or what is behind it; null if none does
- `why`: the first page that tells why, or what brought it about; null if none does
- `clash`: how many pages tell as true something that goes against what an earlier page told as true (about anything, not only the mystery)
- `note`: up to 12 words

A guess by a character is not telling. Something that people in the story say and that the story then treats as true is telling. In doubt, null.
