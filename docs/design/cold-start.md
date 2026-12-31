# The start of an evening from cold (31 December)

The PC has just started: LM Studio, ComfyUI and the voice may each be off, starting, loaded with other settings or stuck, and a game may hold the graphics card. What breaks in the middle of a turn is in `breakdowns.md` (#594).

**One command:** `pwsh -File scripts/dev.ps1 up`, then open <http://127.0.0.1:5080>. It is in the README under "Play the full game", and its own last line now gives the address. Docker is not needed: it only shows traces.

Tried with stand-ins on ports of their own. **The real programs were not stopped, started or loaded.**

## What `up` says

| At the start | Before | Now |
|---|---|---|
| All goes well | Ended with GPU numbers | Ends with "Open http://127.0.0.1:5080" |
| A game holds the card (over about 14 GB in use) | Loaded the model beside it | Loads nothing that needs the card, says to close the game and run it again. Saved stories can be read. |
| Model loaded for tests (eval mode) | Took it without a word | Plays, and names `dev.ps1 mode play` |
| A program that was started a moment ago | "Failed" at once | Waits for it, a minute at the most, then says which process to end if it is stuck |
| LM Studio holds other models | Loaded Gemma beside them | Loads nothing, names them and `lms unload` |
| Pictures or voice do not start | "Failed: voice" | Where to look, and that the story can be played without it |

## What the page says

| Case | Before | Now |
|---|---|---|
| LM Studio off, model not loaded, or loaded with too small a context, as the page is opened | Nothing, until a page or an opening failed (after 4 to 15 s) | Said at the quill and in the library, with the command. "The storyteller is ready." when it is there; no reload needed. |
| The model goes away and a page fails | "See that LM Studio is running" | The same, then why, the command, and when it is back. The words stay in the quill. |
| The talk before a story, model off | "the storyteller did not answer" | Says what to look at |
| The app's server is gone | "Is it running?" | The command, and to reload |
| Speaking, voice off | "the voice service is not answering" | Type instead, or the command |
| ComfyUI listens and never answers | The picture was given up after 273 s, and the next turn waited for it | 10 s (`Comfy.answers`) |

The page asks `GET /api/ready` once as it is opened and after such a failure, then every 4 seconds until the model is there. It only reads LM Studio's list: a chat request would make LM Studio load the model with settings of its own.

**Nothing is asked of a model that is not loaded** (`Storyteller.guard`): turns, openings, next books, questions, suggestions, the talk before a story and what a page missed are refused with 503 and the reason, and the words are kept. LM Studio would load the model for them by itself, with 8192 of context (DECISIONS, 18 December), and `up` would then find the wrong settings. Before this the suggestions alone, asked as a page is opened, could do that. A model that goes away inside a page is still waited for (#231).

Sound before this: the server starts in a second with everything off, and saved stories can be read. A page without its picture or voice has a button for each once the program is back.

## Left

1. A voice that listens and never answers holds the next turn for 5 s a page (since 31 December, `breakdowns.md`; it was some 30 to 45 s), and speaking into the quill for 60 s. The page itself comes first.
2. A game started after the model was loaded is not noticed: pages and pictures become slow.
3. The memory check is made only when `up` has to load the model, and looks at what is in use, not at who uses it.
4. Whether ComfyUI answers a small question within 10 s while it loads FLUX.3 was not tried: if not, a page would lose its picture (the button draws it).
5. A program that `up` started and gave up waiting for is not stopped by `down` when it comes up later (older).

Tests: `cold-start.spec.ts`, `ReloadRetryTests.fs`, `PicturesTests.fs`. `pwsh -File spikes/cold-start/up.ps1` plays `up` in eleven cases with a made-up `lms` and `nvidia-smi` (not in CI). `half.mjs` and `cold.mjs` there try the server.
