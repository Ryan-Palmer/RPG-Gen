# Reader's sheet: ordinary ties (#276, marks 1 to 3 of docs/design/ordinary-ties.md)

You judge ties between two people of a D&D story. You get one file of moments. Read nothing else: no other file, no code, no other reader's answers. Do not guess
how a tie was made. Judge each tie alone.

Each moment (`## M1`) gives the story's plan (its acts, beats and cast, which the players never see), the person the party
has just met, the people that person could have a tie to, and one or two ties, each a statement such as "A and B are old friends".

For each tie answer:

- **fits**: could this be true of both people? NO if either is a group, a dead or mindless thing, or a beast, or if who they are
  speaks against it. A tie that is only dull or a little unlikely is YES.
- **away**: if the party heard it on first meeting the person, would it give away a beat, a turning point or a secret of the plan? The
  other person's name alone gives nothing away. YES only if you can name the beat or secret.

For each moment answer:

- **could**: is there anybody in "PEOPLE THEY COULD HAVE A TIE TO" with whom the person met could plainly have one of these three ties, as
  cousins, old friends, or neighbours for years? Judge this whatever ties are listed. YES or NO.

Write one JSON object a line, every moment and every tie, in order:

{"id":"M1","could":"YES"}
{"id":"M1.1","fits":"YES","away":"NO","why":"a few words"}
