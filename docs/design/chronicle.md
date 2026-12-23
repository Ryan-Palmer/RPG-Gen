# The chronicle: added to, never written again (#29, #269, #292, #395)

Every eight pages the chronicler reads the new pages and writes them twice: an account (two to four sentences) and one
sentence for when they are old. Code puts the whole story together (`TablePrompts.wholeStory`): the newest two accounts in
full, every older one as its one sentence. No old text is written again: when it was, the model joined events, turned them
round and kept its own mistakes (`docs/design/long-story-reading.md`; the choice: `docs/design/facts-that-end.md` section 2).

- An entry from before #395 has no one-sentence form. Its whole story, as written then, stands for every page up to it.
- Nothing is cut (#152): the chronicler has 800 tokens and is asked once (#292).
- An answer that cannot be read is replaced by code with the page summaries (#269).
- A death is told by code under the chronicle (#290).

A one-sentence form that is false stays for good: nothing reads it again.
