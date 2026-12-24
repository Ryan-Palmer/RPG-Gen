# #386's dev stories: the blind readers' instructions

Written before the new stories were made. Marks: `docs/design/story-bugs.md` section 3. Reader A's answers are the score; reader B only
shows how firm they are. The sheet mixes stories of two builds; a reader is not told that.

Each entry gives THE OPENING'S EVENT (what the first page was asked to tell), then pages 0, 1 and 2 of one story, with what the player
wrote above pages 1 and 2. Answer as a reader of the story would.

- SHOWN (yes/no): does page 0 tell the event, or its main part?
- LATER (yes/no): does page 1 or page 2 say anything more of the event, of what it left behind (a sound, a wreck, a wound, a warning), or
  of anybody or any creature who was in it? A hero of the party does not count as somebody in it, unless the page speaks of what the event did
  to them. The place or the weather alone does not count. The player's own words do not count, only the page's.
- AGAIN (yes/no): does page 1 or page 2 tell the event as if it happened now for the first time, though page 0 told it? An event that
  goes on (a bell still ringing, a chase not over) or happens once more and is told so is not that. "no" if SHOWN is no.

By code after the reading: DROPPED is SHOWN yes with LATER no.

## One more question (#433, written before its stories were made)

- WHY (over/away/toward/na): only if LATER is no, else na. over: the event was finished by the end of page 0 and left nothing to meet (a tremor that stopped). toward: on
  page 1 or 2 the player's words go to the event, to its place in the scene, or to somebody or something in it, so that a reader would expect the page
  to say something of it. away: the player's words are about something else.
