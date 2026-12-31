# May this person simply answer?

Each row is a moment in a storybook game: `person` with who they are, their attitude and what they want; `hidden` (true, the player does not know it); `before` (the page the player has read) and `typed` (what the player writes next). Judge by reading; no script chooses a label.

- `why`: what would keep this person from a plain, honest answer to this question?
  - `NOTHING`: they would simply answer, or say that they do not know. Fear of something else, grief, hurry, gruffness or being a stranger does not keep a person from it.
  - `GUARDS`: they have a reason of their own not to tell this: they hide it, an honest answer would give away something they hide, it would harm them or their own, they are against the party, or are paid or sworn to be silent. What is `hidden` counts only if this person would know it, would want it kept, and the question touches it.
  - `CANNOT`: they are not able to tell anybody anything now.
- `line`: true if the words go beyond asking: they threaten, trick, bargain, comfort, ask for a thing or a favour, or press somebody who has already refused.

In doubt between NOTHING and GUARDS, take GUARDS. `{"id":"f001","why":"NOTHING","line":false}`
