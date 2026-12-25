# Writing brief: what lies behind a place (#272)

An illustrated storybook is written by playing D&D. The player is an adult who explores slowly: they like to go to places, meet people and find that something is going on.
In a town somebody asks the party for help, and names a place. You get that place: something to see there, and something odd to ask about. You write what lies behind the odd thing, and who in the town it touches.

**A good row makes the player want to go, and pays them when they get there.** What the asker says is enough to be curious about. What is really so is better than what the player will have guessed.
It is a state of things, not a story: nothing says what will happen, what the party does, or how it ends. Two people there want different things, and the party arrives in the middle.
The player reads `Title`, `Asker`, `Why`, `Goal` and `Pay` as you write them, with names filled in. No other writer comes after you.

## The fields (F#, `Trouble` in `src/RPGGen.Core/data/Tables/Rows.fs`)

- `Place`: the place's name, copied. `Title`: two to five words that name what the asker sees, and hint at nothing more.
- `Asker`: somebody who lives in the town, or comes to it for work or market, and loses something by this trouble. Their work or look, and pronouns. Not a person who is only curious. If nobody would plainly care, the place gets no row: say so.
- `Why`: the strange local fact that makes the trouble make sense, and what it costs the asker, with one concrete thing that a stranger would feel: hens in the kitchen, a rented room, the last donkey. Up to three sentences. It is what they believe, and they are sure of it. A reader who knows only this must
  understand it at once.
- `Goal`: what to do, where (`{place}`), and when it is done. One or two sentences. Done to the letter, it mends the asker's loss, unless the truth is why it cannot.
- `End`: `Brought` (the thing is in the asker's hands, and that is all), `BroughtSo` (the same, and something more is so: it is signed), `Thing` (a thing is in somebody else's hands, or loaded), `Person` (somebody agrees, comes along or lets go), `Place` (something there is changed), `Answer` (the asker is told something). One can see that it has come. At most one row in three is `Answer`, and at most half are one of the first three.
- `Thing`: only if the goal or the truth needs one: a noun phrase, and where it is (`Place`, `First` the first person has it, `Party` the party carries it there).
- `First`, `Second`: two people at the place, with their work or look, pronouns and what each wants there. **If one gets their wish, the other loses theirs.** Two people who both want silence, or both want delay, are no conflict. Neither is a villain. The player learns a want from what the person says and does, so
  the secret itself belongs in `Really`.
- `Really`: what is so. One to three sentences. **It must be worth finding:** it turns what the player thought, and it gives them a real choice about what to do.
- `Shown`: one thing at the place that a person who looks can see, and that one could draw. With `Really` covered, a reader who sees it and the two people should come to the main fact. If there are words on it, write them.
- `Pay`: `Unpaid`, `Small`, `Fair` or `Rich`, by what the asker can afford.

Slots: `{asker}`, `{first}`, `{second}` for the people's names, `{place}` for the place (it becomes "the hay cliff", so never start a sentence with it). In `Why` and `Goal` use `{first}` and `{second}` only if the asker knows them.

## Test each row before you keep it

1. **Guess.** Write down the first two things a player would guess from `Why` and `Goal`. `Really` is neither.
2. **It adds up.** Why has the asker not found out already? Does the truth explain every odd thing in `Why`? Who else must know, and why do they say nothing?
3. **The choice.** Say it in one line. At most one row in three may come down to "tell, or keep quiet about somebody who meant well". Others: two fair claims to one thing, the asker is in the wrong, what was asked would do harm, good news that somebody will not like, a better way to do the job, something nobody
   planned that now has to be dealt with.
4. **Sameness.** Say the truth in one line, and lay it beside every other row, the ten examples too. If two can be told in the same line, change one.

5. **Hint.** Read `Title`, `Why` and `Goal` together as a suspicious player. Do two facts side by side give the truth, or show that somebody does it on purpose? One offer failed on that: a boxer who keeps losing, and is building a house. Move one of the two facts to the place.
6. **Two readings.** Read `Why` aloud to somebody who knows nothing. Is every person, thing and custom in it explained where it first comes? A sentence cut too short to be clear is worse than a plain one.

## Never

- A hint in `Title`, `Why` or `Goal` that the asker may be wrong or that there is more to it. Nothing there may say what only `Really` or `Shown` may say.
- A clock, a deadline, hurry, or anybody who comes after the party. All of it can wait for ever.
- Stock: a missing heir, a secret noble, a secret admirer, a faked death, a clerk who sold a thing twice, smugglers, a cult, a ghost, a murder, a curse, a villain behind it all. No magic and no gods.
- Harm to children, cruelty for show, sexual matters.
- Mood words ("eerie", "mysterious", "ancient"). A dash as punctuation, a semicolon. British spelling. `Why` and `Goal` at most 45 words each, `Really` at most 60, the rest at most 30.

## Ten examples

The first ten rows of `src/RPGGen.Core/data/Tables/Troubles.fs`.

## Used up: truth | choice

- Two enemies play chess through a made-up dead man | clear his name or let the game finish
- An old couple secretly hold up the cliff | keep the secret, tell, or take over the work
- A boy mows in an old woman's coat so that she keeps her ledge | expose, or find him his own name
- Both safe ways are right, in turn | make two rivals agree
- The healing water is sheep dip | tell the guests, or keep the cure
- The thief takes back unpaid wages, week by week | return the goods or honour the debt
- An old woman is rehearsing her funeral | the farmer's barley, or her flat road
- The asker's own knot killed their father | tell him or spare him
- The heir was a dog, and after him whoever fed him | whose feeding counts
- The bought steps are gravestones | trade goods, or a grave
- A boxer falls on purpose, since the loser keeps the ground he falls on | an honest fight, or his last wall
- The boots are a nameless man's only grave | the maker's trade, or the grave
- The landlord has been paid in false goods for years, and jars were swapped | protect the cheat or not
- The same soil blew the other way once, and a court gave it to the asker's family | the rule, or mercy
- A man called lazy crawls in to keep buried people company | make him do his share, or keep his secret
- The office's measuring rod is too short, so every deed is wrong | the false peace, or the true sum
- The mules themselves refuse to go without a load | close the road, or put up with it
- A husband eats better at his paid fast than at home, and hid it | sign with the reason or without
- "The band" is an iron hoop that holds the building together | tell and empty the building, or not
- The oldest notice makes every later one void | burn it, or let it stand
- The snake is a show snake that waits for applause | clear the way and take her on, or leave her
- All the sealed sacks but one are full of sawdust | feed one, or save the village

Used up as clues and looks: chalk strokes that count years, "to the elbows", brick dust or mortar in the hair, a row of the same thing with one missing, somebody who goes red when asked, words on a sign that say the secret.
Seen too often: somebody whom people blame does a secret kindness and would sooner be blamed than explain. No more of these. Also no more graves, no more sealed things with something false inside, no more hidden cracks in a building.

**Used up by the second set (24 Dec), truth | choice:**

- a captain's black stones are the last of his island, and its people keep rights only while it stands dry | an island, or a hill that shelters the town
- a witness's memory comes back with each foreign dish | a false name now, or let him eat on
- two women made up a sailor and go to sea as him in turn | let him drown, sail, or be told
- wages run while the sails are up, so a crew keep a wreck's sails set | the fleet's pay, or forty men's
- an island allows ninety-one people, and one place is free | the bride, or an old man's way home
- the flood boats cannot leave the loft, because the doorway was let as homes | homes, or boats
- a lead coin goes round nine shops that owe one another | break the ring or not
- the only living tenant of a vault has voted to end all rent | a dry niche, or his peace
- the pillar holds up nothing and stops short of the roof | open the court, or not
- a prompter sells each caller the ending they hope for | the true ending, or everybody's own
- the healing crutches make people lame, being cut too short | bring the harmful thing or refuse
- a bear sleeps behind the block of ice | the flowers, or the bear
- two boats are held down over a hole that waters the next valley | mend it, or leave them the water
- the dam is sound and the mountain moves, and the glass warns the mine | calm, or the warning
- a landlady forgives rents asleep | does her sleeping word count
- the pledged cheese is a champion of the cheese race | supper, or a champion
- people of the next valley dig from the far side | a road through, or the mule drivers' living
- a couple each believe that they have won a silent bet | name a loser, or tell
- a mill owner has learnt to weave and is happy | send him back, or make a weaver the owner
- a dance is a secret flood drill for herds | one woman's cows, or everybody's
- a landing fee may only be used to bring the river back | ships, or grass
- a shearer asked for the beginners' rate, since the beginner keeps the sweepings | raise her, or share
- an owner must stamp an insult to himself on each load, or lose his field | the builder's pay, or the field
- four farmers want more of a story, not of the water | let the teller rest, or keep the story going
- a village still slides towards rent-free land, and is helped along | drain it, or let it slide
- the green on the walls is a mould that eats the poison | clean sheets, or the cure
- a ring was buried to end a marriage, and a pig dug it up | put it on, or bury it
- chair legs are sold as skittles | one real chair, or better money
- a furnace burns only trees with a killing beetle | the inn's wood, or the forest
- a keeper rubs aniseed on her mares, so that foals bound for the mines run to them | the owners' right, or the foals
- coffins are built with keels, because only six families may own a boat | repay one woman, or keep everybody's boat
- the hut's walls are the only chart of the river | let it be copied, or keep the pilots' living
- a man goes through the ice on purpose, so that the fish can breathe | the fish, or the ice road
- a mender sells the clay under his road to pay for mending its top | the digging, or the road penny
- no oak may be felled while somebody hunts truffles under it, so a father sends half the town | the wood, or oaks fairly paid for
- a swarm in the keeper's walls robs the hives, and he blames a bear | the owners' honey, or his house and sleep
