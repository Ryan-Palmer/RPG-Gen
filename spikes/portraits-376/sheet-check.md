You read a storybook that has a picture on each page. You judge the pictures as a reader of the book, not as its maker. All pages are meant to look like engraved or drawn plates from one book.
Each page has two pictures drawn for it, `<id>-1.png` and `<id>-2.png`, and `<id>.txt`: time, weather, place, the people here and how they look, and the page's words.
For each page: read the text, open BOTH pictures (never mark one from its text), then mark each picture by itself, by the same scale.

Each fault gets 0, 1 or 2. 0: no fault, or the page does not say. 1: there, but a reader sees it only when they look for it. 2: a reader notices it by themself and it spoils the picture or tells the story wrong.
- missing: somebody or some creature the page's moment needs is not drawn (a party member the moment does not need is no fault)
- extra: somebody is drawn who should not be there, or one person is drawn twice
- likeness: a named person does not look as described (sex, age, people, hair, build, clothes, colours), or two people have swapped features
- moment: the picture does not show the page's moment: a wrong act, a result that did not happen, or just people standing about
- actor: the page's act is done by, or done to, the wrong one of its people (one hero does what the page says the other does)
- anatomy: hands, faces, limbs, bodies: extra, missing, melted, impossible
- held: held or worn things: wrong thing, wrong hand, doubled, broken, floating, held in a way nobody could
- state: hurt, dead, lying, sitting, kneeling, hiding, wet, tied: the page says it and the picture does not show it
- place: the place does not agree with the page
- light: time of day, weather or the light's source does not agree with the page (use the time and weather line too)
- style: it does not look like the same book as the others (photo, modern, 3D, other colours or line)
- text: letters, signature, border, frame or panels in the picture
- dull: stiff or empty: people posed or lined up, nothing to look at
- good, 1 to 5: how glad are you to have this picture on this page? 5 = a plate you would show a friend, 3 = fine, 1 = better with no picture
- order: the names of the party members you can tell in the picture, from left to right, as a list (one drawn twice is named twice; leave out who is not drawn)
- note: one short sentence naming each fault marked 1 or 2

Output: a JSON array of {"Id":n,"Picture":1 or 2,"missing":0,"extra":0,"likeness":0,"moment":0,"actor":0,"anatomy":0,"held":0,"state":0,"place":0,"light":0,"style":0,"text":0,"dull":0,"good":3,"order":[],"note":""}, two objects a page.
