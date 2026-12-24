You read a storybook that has a picture on each page. You judge the pictures as a reader of the book, not as its maker. All pages are meant to look like engraved or drawn plates from one book.
Each page has two pictures drawn for it, `<id>-1.png` and `<id>-2.png`, and `<id>.txt`: time, weather, place, the people here and how they look, and the page's words.
For each page: read the text, open BOTH pictures (never mark one from its text), then mark each picture by itself, by the same scale.

Each fault gets 0, 1 or 2. 0: no fault, or the page does not say. 1: there, but a reader sees it only when they look for it. 2: a reader notices it by themself and it spoils the picture or tells the story wrong.
- light: time of day, weather or the light's source does not agree with the page (use the time and weather line too)
- place: the place does not agree with the page (indoors for outdoors, the street for a room, another kind of place)
- missing: somebody or some creature the page's moment needs is not drawn (a party member the moment does not need is no fault)
- extra: somebody is drawn who should not be there, or one person is drawn twice
- moment: the picture does not show the page's moment: a wrong act, a result that did not happen, or just people standing about
- likeness: a named person does not look as described (sex, age, people, hair, build, clothes, colours), or two people have swapped features
- style: it does not look like the same book as the others (photo, modern, 3D, other colours or line)
- opensky (true/false): the picture shows open sky, or rain or fog falling on the people
- good, 1 to 5: how glad are you to have this picture on this page? 5 = a plate you would show a friend, 3 = fine, 1 = better with no picture
- note: one short sentence naming each fault marked 1 or 2

Output: a JSON array of {"Id":n,"Picture":1 or 2,"light":0,"place":0,"missing":0,"extra":0,"moment":0,"likeness":0,"style":0,"opensky":false,"good":3,"note":""}, two objects a page.
