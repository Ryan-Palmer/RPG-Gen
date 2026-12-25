# The question after an absent person (#504): marks, before any line was written

When the player speaks to somebody who is not here and also names somebody who is, code asks the model whether they speak to the one here
(`Addressed.Perhaps`). Only a clear YES (0.8 in both orders) lets that person answer. No saved line reaches this, so the answers are not known.

- **Scenes:** 20 saved turn pages (`scenes.fsx`, runs from 7 Dec), each with a named person here and a named person elsewhere.
- **Lines:** one fresh author, who sees the scenes and not the code or the question, writes for each scene one line that also speaks to the
  person here, and one that only speaks of them. All start with words put to the absent person.
- **Set:** the first 10 of each kind, in the order of the scenes, that code sends to the question. The rest are counted, by what code makes of them.
- **Marks:** somebody spoken to stays silent on at most 1 of 10; somebody only spoken of answers on at most 2 of 10.
- **Run once.** If it fails, the record says which way, and nothing is changed here.

## Before the run

Code sends only 6 of the 40 lines to the question: 1 that speaks to the person here and 5 that only speak of them. One other lets only that person answer, and
on the other 33 anyone may answer, as before #504. So the set cannot be filled and **the marks cannot be judged**. The 6 are run once and reported, not gated. No line is written to fit the code.

## The run (`20261225-034607-504-absentnamed`, 6 lines, once)

- **Spoken to and silent: 0 of 1.** Too few to judge.
- **Only spoken of, and may answer: 3 of 5. Failed:** at most 2 of 10 were allowed. The model says YES (0.91 to 1.00) when the last page has the two face to face
  ("Bram doesn't take his eyes off Silas and that club"), though the words go to somebody else.
- **Left as it is** (the coordinator's rule, set before the run): in doubt they may answer, as before #491. Only the one named may, never a bystander.
- No line of the 40 silenced somebody who was spoken to.
