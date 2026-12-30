# The chronicle: length (#269, #292)

The chronicler re-tells the story every eight pages (#29). It tends to add to the last entry instead of condensing it,
so the answer goes over the 1,600-character limit. Since #269 code then writes the entry: the last whole story and
every page summary since. Since #292 the chronicler may use 800 tokens and is asked once.

Open: a code-written entry does not limit the length. If the model keeps appending, the story so far grows to about one
line per page. After one code entry the model condensed 8 of 18 times, and 9 of 12 times after a second.

## Ideas, not built

- **Append the answer's new-pages account** instead of eight summaries. No new call or prompt change. Grows about a third
  as fast, with less detail; needs the continuity quiz.
- **Shorten only the last entry** in a second call when the answer is too long, then append the summaries. Holds the
  story so far near 2,500 characters. One more call at about half of the due points; needs a new prompt and a gate.
- **Separate calls** for the old story and the new pages. The answer already has a new-pages account, so this is the two
  ideas above together.

## 30 December: saved whole, and told how long it is (#608)

The account that code writes is saved whole again; what a request holds of it is cut to its newest 10,000 letters, or less (`Slice.withShortAccount`, `Slice.within`).

**The next thing to try, before any of the ideas above, not run:** only when the last account is over the limit, one line in the request tells its length and asks for at most 200 words. `spikes/account-size/condense.fsx`; the marks are in the ticket.
