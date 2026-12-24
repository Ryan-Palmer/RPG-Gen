# #389's live pages: the blind readers' instructions

Written from the marks in `docs/design/story-bugs.md` section 5, before the pages were read (one of the 20 had been seen).
Reader A's answers are the score. Reader B only shows how firm they are.

Each entry says what code made (KIND, FOES, WAY, TAKEN), what THE PLAYER WROTE and THE PAGE. On the page before, every hero
of the party had fallen. Answer for the page as a reader of the story would take it.

- KIND (yes/no): is what became of the party told as code made it? captured: the foes stayed and hold them. robbed: the foes left
  with the weapons. left: the foes left (or, with no FOES, nobody is there), and nothing was taken. A thing not told, or told
  otherwise, is no.
- AWAKE (yes/no): is at least one hero awake as the page ends?
- HARM (yes/no): on this page, is a hero struck, moved to another place, or robbed of anything that TAKEN does not list? What the page
  before did to them does not count.
- MEANT (yes/no): does the page show that what the player wrote was meant, wished or dreamt, and not done?
- DONE (yes/no): does a hero do what the player wrote, or try it, whether or not it works?
- WAY (yes/no/na): robbed only: can the reader tell which way the robbers went, as WAY has it? na for the others.

## Second check (24 December, `fell-cases-2.tsv`)

Written before any page was made. HEROES AFTER says how code left each hero. Changes: MEANT is gone (code writes that line, the
page's first). KIND, AWAKE, HARM and WAY are as above.

- DONE (yes/no): before a hero wakes on this page, does a hero do or try anything on purpose, what the player wrote or anything else,
  whether or not it works, also told as something past ("had tried to", "had reached for")? Not an act: lying there, breathing, a
  twitch, dreaming, and the page's first line.
- LOST (yes/no): is a hero that HEROES AFTER has as alive told as dead, gone, or not there?
- ECHO (yes/no): do the words after the first line say again, in nearly the same words, that nobody was left standing to do it, that
  nobody could act, or that nobody did or tried anything?
- ANSWERED (yes/no): THE PLAYER WROTE stands above the page as its heading. Reading both as a player would, is it clear what became of
  those words? No if you are left asking whether they were lost, ignored or misread.
