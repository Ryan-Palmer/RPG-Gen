# Notes to the storyteller stay out of the book (#582)

31 December, from two evenings played by hand. No model was run, and no prompt or schema changed.

## 1. Captions and the Journal

A page's summary stands under its picture, in the Journal, in "Previously", in the bound book and in the next book's tale. Later
pages read it too, so code adds sentences to it that hold the storyteller to the truth: "Nothing is bought yet: no coin is paid, and
nothing changes hands." The players read those as well.

`Page.Summary` keeps every word: the storyteller, the chronicler and the DM screen read it. `BookCaption.ofSummary` is the one place that
makes the book's caption of it. It works on old stories too.

| Code's sentence | In the book |
|---|---|
| "In plain view there: ...", "The look finds this: ..." | the sight, without the label |
| "Still in plain view: ..." | gone: it was told before |
| "Nothing is bought yet ...", "The reward is one sum for the whole party ...", "It is not plain that ...", "... no more coin and treasure than before" | gone |
| "But nobody gets a night's sleep: it is too soon after the last one." | "Nobody gets a night's sleep." |
| "They have not set out for X yet: it is two days on foot." | "They have not set out for X yet." |
| A potion not used, a reward paid before, a deal not made, a sum "and no more", "on this page" | the short fact |
| A death, a job told, a hand-over, a sum paid, a clue to the way, who stands in the way | as it is |

A correction stays, short, because the storyteller's own caption may say otherwise ("sleeps fitfully").
On 153,670 saved pages (many are copies): the sight's three labels 118 times, "not plain that" 45, "Nothing is bought yet" 31; none of the 31 has a
caption that says something was bought, so that one can go.

- A new sentence of code's that is a note must be added to `BookCaption` and its test. Nothing finds it by itself.
- An open demand of robbers is told on every page ("Nothing has been paid: ... still asks for ..."). It stays: it is how things stand.
- After "Still in plain view" only the news that `BookCaption.news` names is kept. A foe who gives way on the same page would be lost
  from the caption; no saved page has it.
- The Journal feeds `/ask` and the suggestions, and the captions feed the next book's tale, so these requests no longer hold the notes. Their words are the same; the effect is not measured.
- `Questions.prompt` (the story so far for `/ask`) and `TablePrompts.foldedChronicle` (code's recap, "In brief" in the Journal) take each caption through
  `BookCaption.ofSummary` too. Never the joined recap: "Still in plain view" would take all that follows. So a recap that code wrote before this keeps its notes until it is thinned or told again.

## 2. "Ask Quorwick to join the party?"

Asked for paid work and for a bed, the join question said YES at 0.87 to 1.00. The odds cannot tell these from an ask. In code: words that
ask what is to be had ("is there a bed", "is there any trouble") and hold no word of joining ask nobody to join (`Recruit.asksWhatIsThere`).

- It takes four of the nine different saved lines that were falsely read as an ask, and none of the eight that ask somebody along.
- Of the 144 lines of the five labelled sets it touches none.
- A wider rule, "no word of joining, no ask", was weighed: it takes eight of the nine, but seven of the 16 asks in the blind set have no such word
  ("share our road and our campfire"). Left: "Why won't you dig?", "put the blade down", a turn beside a sick man, "wants to continue searching".

## 3. What is done before a road of days

"Pell takes one pair of the slippers along. Then we go on to Upturned Street." The journey's own page takes the place of the answer, so the
taking was lost. `PartyMove.overRoad` now looks at the player's words: when somebody takes a thing that is not the party's yet, or asks something, before the going, that is
played on this page, which ends with "They have not set out for X yet". The next line or the map's button sets out.
Nothing else holds them back, for a taking that is missed is cheaper than a party that does not set out. The first rule had more verbs, and held back
"Pell takes her staff", "Mira says goodbye", "We pick up our packs" and "Hobb gives a nod" (found by the coordinator the same day). So a gift, a payment or a thank-you before a road of days is lost, as before.

- Of 113 different typed lines that became a journey in saved stories, the rule as it now is holds back this one alone.
- What the words do at the other end ("We go to X. Mira looks for the ferryman") is still not played on the journey's page: the road may be stopped. None
  of the 112 has it.

## 4. Things that are none

Of 7,423 different names of things and places in saved stories:

| Kind | Different pages | Mended |
|---|---|---|
| Somebody made with a person among what they carry: a hero, themselves, or another by id ("dorrik stane" on a steed) | 14 | yes (`AnswerSlips.withoutNoThings`), but not a hero of one name: Wren and Pike are things too |
| A living person's throat, gasp or gaze as a thing | 4, in 2 stories | the throat and the gasp, not eyes: they may be gems |
| A person as a thing that lies here ("Bloated Corpse", "Suspicious Official") or as a place | 10 | no: a corpse is a thing, and a gondola may be a place |
| A meal as a place ("The Copper Kettle Breakfast") | 1 | no: code would need a list of what is no place |

## 5. Checked

Each mend was switched off by itself or with the others, and its tests failed. A fresh reader found the first journey rule wrong both ways, a note of a shut way that was missed,
a new sight lost behind an old one, and honest things dropped (a pike, a bird); those are mended. Not played with the model.
