# When something breaks (#594 part 3, 30 December)

What was tried, against the real server code with a stand-in for LM Studio (`spikes/breakdowns-594/`: `stub.mjs` breaks as told, `model.mjs`, `killed.mjs`, `opening.mjs`, `torn.mjs`) and against the fake engine (`reader.mjs`, a restless reader). No GPU. **No page was lost in any case, and the next turn worked each time the thing was back.**

| Broken | What happens now |
|---|---|
| Model down, cut off in the middle of a page, or answers 500 | Told at once (500: after 6 s): it did not answer or answered with an error, see LM Studio. The words are back in the quill. |
| Model silent, or not loaded | After 90 s without news (3 minutes while the last page may still be finished) the page says so and that a reload keeps the words. The server gives a long answer up after 100 s, a model that is loaded again 5 minutes, and a side question 120 s (it was 10 minutes each). |
| An answer that does not read, twice | "The storyteller's answer could not be read", the words kept. Anything else can be typed. |
| Pictures or voice down | The page comes first and the story goes on; the quill line says what the page goes without. Once the program is back, "Draw this picture" under the empty plate and "Read aloud" in the masthead make what the page missed, on any page. A turn sent meanwhile waits for it. |
| Reload in a page or a fight round, at seven moments | Written before the reload: it is there. Not yet: the words are back, and sent again they make one page. |
| Back button in the middle of a page, two quick sends, two tabs at once | One page. The second tab keeps its words and is told. |
| Server killed: in the text, page stored, picture, before and in the plot step, after | The next turn finishes the last page first (#324). |
| Half a last line, a line of NULs, an empty file, in each of the eight `.jsonl` files | Opens and plays on. Only an emptied `pages.jsonl` cannot open. |
| A damaged `story.json`, or a damaged line among the pages | Told in plain words. The library lists a story it cannot open, also one whose pages are gone (NULs after a crash); it used to vanish. |
| Stories of older builds | From 7 December 22:45 on they open and take a turn. The two older ones do not, and say so. |

## Left, worst first

1. A damaged line in the middle of `pages.jsonl` closes the whole story, though every page before it is whole. Opening it up to there would need the reader's word, since going on would drop the pages after (#599).
2. A side question that hangs costs 120 s, and a page has about 35. With a model that answers all else and hangs on these a page would still take an hour. The reader is told after 90 s.
3. Voices, the real pictures and LM Studio itself were not stopped in the middle: only stand-ins and closed ports.

## Why a button

Making the missed things by itself, between turns, needs a worker that gives way to turns, stops in the middle of a picture, and knows which pages were told with pictures switched off. A button needs none of that: the reader chooses the page, and the server does what it does after any page (`Pictures.makeMissed`, `POST /api/stories/<id>/missed`), without the chronicle and the plot step.
