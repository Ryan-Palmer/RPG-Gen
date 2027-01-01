# The library's pages (#633)

Ryan, 1 January: the library was one long scroll; Back stood beside the main button; Close was a round button of its own; and the page opened the last story by itself.

- **The front** has three cards: Begin a new tale, Saved stories, Your characters. Nothing else is on it.
- **A New Tale**: "A tale of your own" first and alone. Under it the ready ones: By adventure (our tales and campaigns), By place (the player's own lands, #516; no card without files) and the surprise. New story in the masthead opens this page.
- **Back** stands at the top left of a page that has one before it, and names it (`pageBefore` in `main.ts`). **Close** is at the top right of every panel. Both are in a strip over the body, so that nothing scrolls under them.
- **Start**: only the story that the address names is opened, so a reload keeps its place. With none named, or one that is gone, the library is open and no story is.
- **Back is one step** (#639): from a character's form to the list, at the same place, and it asks before changes are lost. A form that nobody changed does not wait for the next visit. Close keeps one that was changed.
- **The two lists of characters fold**; a search opens them while it lasts.
- **No story, no quill**: while the book is closed the writing bar is hidden, and only a message shows there.
