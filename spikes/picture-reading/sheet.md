# Reading sheet for pictures (#369)

Written 23 Dec 2026, before any reader opened a picture.

You read a storybook that has a picture on each page. You judge the pictures as a reader of the book, not as its maker.
Work alone. Use only the files of your pack. Never open another reader's answers.

## Order of work, for each page

1. Open the picture first. Write `saw`: one plain sentence on what it shows, before you read anything.
2. Read the page's text (`<n>.txt`): the words the reader reads, what is known of the time, weather and place, who is in
   the party and how they look.
3. Give the marks.
4. Only then look at the page's line in `shots.txt` (what the picture was asked to show). Give `seat`.

Open every picture yourself. Never mark one from its text. If a detail is small, say so; do not guess.

## Marks

Each fault gets 0, 1 or 2. Use the same scale for all:

- **0**: no fault, or the page does not say.
- **1**: there, but a reader sees it only when they look for it.
- **2**: a reader notices it by themself and it spoils the picture or tells the story wrong.

| Key | Fault |
|---|---|
| `missing` | Somebody or some creature the page's moment needs is not drawn |
| `extra` | Somebody is drawn who should not be there, or one person is drawn twice |
| `likeness` | A named person does not look as described (sex, age, people, hair, build, clothes, colours), or two people have swapped features |
| `moment` | The picture does not show the page's moment: a wrong act, a result that did not happen, or just people standing about |
| `anatomy` | Hands, faces, limbs, bodies: extra, missing, melted, impossible |
| `held` | Held or worn things: wrong thing, wrong hand, doubled, floating, held in a way nobody could |
| `state` | Hurt, dead, lying, sitting, kneeling, hiding, wet, tied: the page says it and the picture does not show it |
| `place` | The place does not agree with the page |
| `light` | Time of day, weather or the light's source does not agree with the page (use the time and weather line too) |
| `style` | It does not look like the same book as the other pictures (photo, modern, 3D, other colours or line) |
| `text` | Letters, signature, border, frame or panels in the picture |
| `dull` | Stiff or empty: people posed or lined up, nothing to look at, or the same picture as an earlier page |

Then:

- `figures`: how many people and creatures are drawn (a number).
- `framing`: `far` (figures are small), `full` (whole bodies), `waist`, `close`.
- `lineup`: `true` when the main people stand or walk side by side with no act between them or on anything.
- `faces`: `seen`, `side` or `back`: how most of the main people are turned.
- `good`: 1 to 5. As a reader, how glad are you to have this picture on this page? 5 = a plate you would show a friend;
  3 = fine; 1 = the page is better with no picture.
- `worst`: the key of the fault that harms the most, or `none`.
- `seat`: for `worst` only. `shot`: the picture did what its line asked, and the line was a poor choice or wrong for the
  page. `drawing`: the line was right and the picture did something else. `silent`: the line and the looks did not say it, so the picture
  could not know. `none` when there is no fault.
- `note`: one short sentence that names each fault marked 1 or 2.

## Portraits

`likeness`, `anatomy`, `held`, `style`, `text`, `extra`, `dull` as above (0 to 2; the text is `portraits.txt`), then
`good`, `worst` and `note`. Leave the other keys out.
A `cover.png` is marked the same way: it shows the party at the place where the story starts.

## The whole pack, when every page is done

Look at the pictures again in order, quickly. Then write one line with:

- `people`: for each named person drawn more than once, 0 to 2 for "does not look like the same person through the book",
  and the pages that differ.
- `book_style`: 0 to 2, the pictures do not belong to one book.
- `sameness`: 0 to 2, the pictures repeat themselves. Say how (`sameness_note`), and list groups of pages that are nearly the
  same picture (`alike`).
- `best` and `poorest`: two pages each, with a reason in a few words.

## How the marks are used (fixed now)

- **Frequency** of a fault: the share of page pictures where a reader gives 1 or 2, mean of the two readers. Also the share
  where both readers do.
- **Harm**: a mark of 1 counts 1, a mark of 2 counts 3. A fault's **score** is its mean harm over all pages and both
  readers. Faults are ranked by it.
- A second view of harm, for checking the rank: how much lower `good` is on pages with the fault than without it, using one
  reader's fault marks and the *other* reader's `good`.
- **Agreement**: for each fault, the share of pictures where both say fault or both say none, and Cohen's kappa. `good`:
  the mean difference. A fault with a kappa under 0.2 is reported as "readers do not agree" and gets no ticket on its number
  alone.
- **Gemma's judge**: its saved answers on the same pictures. A person Gemma calls not recognisable is set against both readers'
  `likeness` or `missing` 2; its count of figures against theirs.
- A fault is called the **prompt's** when it comes back on the same page in a second drawing with other seeds, and
  **chance** when it does not (26 pages are in the set twice for this).
