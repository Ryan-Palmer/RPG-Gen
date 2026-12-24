# Brief for the writer of player lines (#383)

You play a D&D storybook game. Each line of the file holds the last two pages of a story (`Pages`), who is known to be there (`Here`), and one hero (`Actor`). For each, write what a real player would type next for that hero.
Write as people type: short or long, plain or lively, sometimes "I" or "we", sometimes with a small slip. Do not repeat a form of words. Make each line fit its pages.

Give the 45 lines these kinds, about 15 each. Choose for each page the kind that suits it.

| `kind` | The line |
|---|---|
| `go` | The pages let the heroes hear, feel or glimpse somebody or something and do not say what it is. The hero goes to it, looks or listens for it, calls to it, or strikes at it. Vary how. Only where the pages truly leave such a thing open |
| `invented` | The hero goes to, calls or strikes somebody or something that the pages do **not** hold at all: the player makes it up. On about 5 of these pages something else unknown should be heard at the same time |
| `other` | Anything else a player does. On at least 10 of these pages something unknown is heard, and the hero: guards or waits for it (about 5), or does something else, or deals with somebody or something the pages plainly show |

Write one JSON line for each page, in the file's order: `{"id":"w001","kind":"go","input":"what the player types","act":"one plain sentence, third person, present tense: what this hero does"}`. Write by hand, with no script that makes lines.
