# When something breaks (#594 part 3, 30 December)

What was tried, against the real server code with a stand-in for LM Studio (`spikes/breakdowns-594/`: `stub.mjs` breaks as told, `model.mjs`, `killed.mjs`, `opening.mjs`, `torn.mjs`) and against the fake engine (`reader.mjs`, a restless reader). No GPU. **No page was lost in any case, and the next turn worked each time the thing was back.**

| Broken | What happens now |
|---|---|
| Model down, cut off in the middle of a page, or answers 500 | Told at once (500: after 6 s): it did not answer or answered with an error, see LM Studio. The words are back in the quill. |
| Model not loaded when something is asked | Since 31 December refused at once, with the reason and the words kept (`cold-start.md`). Unloaded inside a page: as the next row. |
| Model silent, or unloaded inside a page | After 90 s without news (3 minutes while the last page may still be finished) the page says so and that a reload keeps the words. The server gives a long answer up after 100 s, a model that is loaded again 5 minutes, and a side question 120 s (it was 10 minutes each). |
| An answer that does not read, twice | "The storyteller's answer could not be read", the words kept. Anything else can be typed. |
| Pictures or voice down | The page comes first and the story goes on; the quill line says what the page goes without. Once the program is back, "Draw this picture" under the empty plate and "Read aloud" in the masthead make what the page missed, on any page. A turn sent meanwhile waits for it. |
| Reload in a page or a fight round, at seven moments | Written before the reload: it is there. Not yet: the words are back, and sent again they make one page. |
| Back button in the middle of a page, two quick sends, two tabs at once | One page. The second tab keeps its words and is told. |
| Server killed: in the text, page stored, picture, before and in the plot step, after | The next turn finishes the last page first (#324). |
| Half a last line, a line of NULs, an empty file, in each of the eight `.jsonl` files | Opens and plays on. Only a `pages.jsonl` with no whole page left cannot open. |
| A damaged line among the pages, or a missing one | That page is lost and shown as lost; the pages after it stay and the story goes on (next section). |
| A damaged `story.json` | Told in plain words. The library lists a story it cannot open, also one whose pages are gone (NULs after a crash); it used to vanish. |
| Stories of older builds | All open and take a turn (since 31 December; `state-survives.md`). |

## Left, worst first

1. A side question that hangs costs 120 s, and a page has about 35. With a model that answers all else and hangs on these a page would still take an hour. The reader is told after 90 s.
2. Voices, the real pictures and LM Studio itself were not stopped in the middle: only stand-ins and closed ports.

## A damaged file (#599)

A page line holds the page's own events, and is written in one write and flushed. So a crash leaves a page with its events or no page, never one without the other. The plot step, picture, reading and Journal entry come after it in files of their own, and the next turn makes what the last page misses (#324).

- **Pages stand by their own number.** Where one is missing, a lost page stands in its place, and the pages after it stay. The other way was to open the story only up to the damage: of a long story that loses far more. In 200 saved stories each page was lost in turn (`spikes/damaged-599/lost.fsx`, no model): all 2,731 cases opened. Of 2,531 later pages, the party ended elsewhere in 186 (7%), somebody met was missing in 313 (12%), and a hero in none. A reader who does not want the gap tells the story another way from before it.
- **What nothing made has a stand-in** (`LostPages.fs`): each place, trader and fighter that a page speaks of and no line made, named from its id, on the first page that speaks of it. It asks for no sign of damage, since a line can be gone without a trace, and a line of the notebook makes places and people too (the arc's land). No whole story has any: 0 of 5,694 saved ones. Without them the story opened and no turn could begin, since the party stood in a place that was gone: 15 of 1,080 lost pages, and 430 of 2,944 lost notebook lines whose arc made a place or a person (`random.fsx`). With them none of either. Real turns with the stand-in model (`turns.mjs`, 35 stories; 31 lost pages, 12 of them in a fight, and 43 lost notebook lines): 74 of 74 gave a page, as the whole story did. A stand-in is plain: a way that was hidden or locked comes back open, and a person stands where the party was before. What only the arc speaks of stays its secret: the stand-in is the arc's, and the made-up ways to it are hidden, so neither the map nor the Narrator has it.
- **A fight that ended on a lost page is over.** Every page that begins in a fight is a round of it (3,793 of 3,793 saved ones). So where the page after the lost one is no round, the foes broke off on the lost page: how it ended is not known. Of 766 such pages lost in turn, 495 left the fight on before this, and none does now.
- **The opening page is the exception:** the heroes and their world are on it. Such a story can be read. It takes no turn, and no page is torn out of it.
- **Damage is a line that is not JSON.** A line that is JSON and does not read is of another build. What this one knows of it is read, the rest is stepped over and stays in the file (`state-survives.md`). Until 31 December no page was written after it (#240).
- **One turned bit** (`TurnedBit.fs`) in the name of a field or a case leaves a line that is JSON and does not read, as a line of another build does. Good lines round it tell nothing: an older build's one new event has them too. The proof is the bit: when one letter with one bit turned back makes the line read, that was the fault. Then nothing is lost, nobody need be told, and the file stays as it is. It is tried only when all other lines of the file read. Of 449 such lines 448 came back to the letter, one stayed closed and none came back otherwise (`bits.fsx`). Of lines with a name changed as another build may change it, 1,466 stayed closed; 63 more were one bit off by chance, and came back to the letter (`foreign.fsx`). It takes 0.05 seconds, 4 at the worst, at each opening of such a story; a line of another build among good ones took up to 10 (0.3 since 31 December: only names that a line may have are tried).
- **A damaged line of a side file** costs what it held and no more. The story goes on without it.
- **The reader is told** at the quill when the story is opened, and on the lost page. A cut end is told of until the story has gone on. A damaged picture or voice line is told of only while a page is without its picture or reading. Words given back at a reload stand before the notice, not in its place.
- **Nothing is written over without a copy.** A cut end is taken off by the next write, after the file is copied to `<name>.damaged-<time>` beside it. If the copy fails, nothing is written. A damaged line in the middle is left where it is. The records of a damaged page (its picture, its deals) are copied in the same way before another page takes its number, and the picture and the reading themselves get a name of that kind. Once a story has a damaged line, or a copy that tells of one before, a tear-out deletes no picture, portrait or voice: whose they are is not known.
- `story.json` is now flushed to the disk when a story begins. It was not, and it is never written again.

**Random damage** (`random.fsx`, 150 saved stories, one line of one file at a time, then the next turn begun): cut short, NULs or gone, 2,466 cases in six files, none stopped. One bit turned: none of 823, with the next page written too. Before `TurnedBit.fs` 21 of 150 in the pages closed the story, and 8 of 95 in the notebook let no page be written. No long saved story has a deal or table talk, so `counter.jsonl` and `asides.jsonl` are only in `DamageTests.fs`.

Tests: `DamageTests.fs` (seven side files and the pages, ten kinds of damage), `damaged.spec.ts`.

**Left:** one turned bit can also land where the line still reads: a letter or a number is another then, a field that may be missing is gone, or (3 of 3,000) a condition or the like is empty. Nothing tells of it. A `pages.jsonl` with no whole page, and a damaged `story.json`, still close a story. A second copy of each page, written as the page is, would mend all of these and every lost page. A missing side file is not told of: a story without pictures has none either.

## Why a button

Making the missed things by itself, between turns, needs a worker that gives way to turns, stops in the middle of a picture, and knows which pages were told with pictures switched off. A button needs none of that: the reader chooses the page, and the server does what it does after any page (`Pictures.makeMissed`, `POST /api/stories/<id>/missed`), without the chronicle and the plot step.
