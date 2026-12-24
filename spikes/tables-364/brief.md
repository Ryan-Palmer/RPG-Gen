# Writing brief for the roll tables (#364)

An illustrated storybook is written by playing D&D. Code rolls a few rows from these tables, and a small language model writes the pages
from them. The player, an adult, explores slowly: they like to go places, meet people and find that something is going on.

**A good row gives somebody something to want and the player something to do, in one plain sentence.** It is a seed, not a story: it has no ending,
and it does not say what the party does, feels or decides.

## Tone

- Plain words, concrete things. A thing you could draw, a sum somebody owes, a name on a door. No mood words ("eerie", "ominous", "mysterious", "ancient", "strange").
- People with ordinary reasons. Funny is welcome, when it comes from people. Sad is welcome. Cruel for show is not.
- Surprise comes from one fact out of place, not from magic, size or age.
- It must be clear at once. If it needs a second sentence of explaining, it is the wrong row.
- British spelling. No dashes as punctuation. No semicolons. At most 30 words a text.

## Never

- **Stock fantasy:** hooded strangers, cloaked figures, prophecies, chosen ones, cults, dark lords, necromancers, amulets, glowing runes, ravens, whispering woods,
  ghostly children, haunted dolls, ancient evils, locked music boxes, lockets with a portrait, blood moons, a tavern brawl, a missing heir, a merchant who is really a noble,
  smugglers in a cave, a village that hides one dark secret, "nobody remembers", "it was never found", bells that ring by themselves, someone counting something for no reason,
  a stopped clock, footprints that end, a door that was not there before.
- **Anything copied or close to** a published adventure, game, film, book, folk tale or song. No known character's name.
- **Clocks:** no hurry, deadline, "before dawn", "too late", "by tomorrow". Everything can wait for a slow player.
- The same shape twice in your own set. If two rows can be told as "X is secretly Y" or "X has lost Y", keep one. Vary the verb, the kind of person, the size of the matter.
- Naming anybody. Use a trade or a look ("a cooper", "the older sister"). Names are rolled elsewhere.
- Magic, gods at work, undead or monsters, unless you set `needs`. At most one row in ten may need them.
- Sexual matters, harm to children, real peoples or faiths.

`needs`: [] for nearly all rows; "Magic" if it only works in a world with magic; "Gods" if it needs gods that people worship (a shrine, a festival or a priest is fine without it); "Harsh", threats only, if it holds people in chains, poisoned or forced from their homes, or the dead laid in the street.
`settings`: where it can be. [] means it truly fits anywhere, a city and a mine included. Else from: City, Coast, Water (rivers, lakes, marsh), Farm, Mountain, Under (under the ground), Wild.
Slots, only where a table allows them: {other} another person, {thing} an object, {place} a place. Each is filled with words like "Tamfred", "the ledger with a page cut out", "the tide mill", so the sentence must read well with those.

## The tables

Write each file as JSON lines: one object a line, UTF-8, no blank lines, no comments, exactly these fields.

**threats** `{"what","driver","settings","needs"}` The trouble at the heart of a whole story, and what drives the person behind it.
`what`: what is happening, big enough to need several places and people, seen from outside. `driver`: starts with "to" or "because", a human reason that would suit a baker as much as a judge.
Do not name the trade or sex of the one behind it. "What" must be able to grow: somebody is doing it, on purpose, and it can still be stopped, bargained over or joined. No plain "wants power", "revenge" or "greed".
Good: {"what":"Somebody is buying every well in the district and locking the lids.","driver":"because the water made their brother ill and nobody would listen","settings":["Farm"],"needs":[]}

**wants** `{"kind","text","needs"}` What one ordinary person privately wants. Small. Never a scheme, a threat or a danger to others. `text` starts with "to ", no he/she/they/his/her/their for the wanter
(word round it), slots {other} {thing} {place} allowed, at most two. `kind`: Fetch (get a thing back or from somewhere), Deliver, Bring (somebody somewhere), FindOut, WinOver (somebody agrees),
MakePeace, Guard, PutRight (mend, finish), Private (nobody could do it for them). At least half with a slot.

**secrets** `{"kind","text","needs"}` What one ordinary person hides. `text` starts with a verb in the present or past, as if after the name: "hid {thing} at {place} and has to walk past it every day". No he/she/they etc. for the person.
`kind`: Hid (a thing or person is at a place), Took, NotWho (is not who people think), Paid (is paid by or for), Caused, Kin, Saw, Owes, Promised, Knows. At least a third Hid or Saw or Knows with {place}. It must be something the player could find out by going somewhere or asking somebody.
Not a crime each time: half should be shame, kindness, fear or a foolish mistake.

**manners** `{"text"}` One short habit you can see or hear, that can be written into any scene and suits any age or trade. At most 14 words, starts with a verb: "answers a question with the price of something". Not a mood, not a tic of eyes, hands or beard alone, no accent, no disability as a quirk. No he/she/they.

**trades** `{"trade","settings"}` A person's work in one to three words, lower case. Real work, that gives a reason to know things or meet people. Fits a man, a woman or anybody. Not adventurers, nobles or thieves.

**places** `{"name","map","land","safe","hub","settings","trades","see","ask","needs"}` A kind of place in a region. `name`: a common noun phrase, no proper name, at most 4 words ("tide mill", "rope walk").
`map`: Building, Settlement, Wood, Underground, Ruin, Water, Road, Camp, Height, OpenGround, Other. `land`: Open or Rough (hard to walk). `safe`: true if people live or work there in peace. `hub`: true if people come and go and might offer work (about one in four).
`trades`: 2 or 3 people found there. `see`: one thing worth seeing there, a full sentence. `ask`: one thing worth asking about, a full sentence that makes the player want to ask, and that somebody there could answer. `see` and `ask` must belong to this kind of place and to no other. No slots.

**road** `{"id","kind","land","ends","text","choice","people","ride","risk","foe","needs"}` What stops a journey on the road. The page ends with it in front of the party.
`id`: 2 or 3 words, lower case, joined by "-", yours alone. `kind`: Traveller, News, Need, Sight, Find, Weather, Threat. `land`: Open, Rough or Either.
`ends`: [] nearly always; else the kinds of place at an end of the road that it needs, from the `map` list. `text`: one or two sentences, at most 40 words, of what is there and who wants what. `choice`: at most 15 words on what is at stake if they stop. It names both sides of a real choice, and never says what the party does.
`people`: one to three who can be talked to: `{"look","pronouns"}`, look without a name ("an old woman with her boots in her lap"), pronouns "she", "he" or "they". Evenly she and he, a few they. [] for Sight, Find, Weather, and for wolves. For a crowd, the one who speaks for it.
`ride`: true only for a traveller with a cart, boat or the like who could take the party along. `risk`: true if it could go badly for the party or somebody else (about half of all rows). `foe`: null, but for a Threat one of "wolf","bandit","cultist","goblin-warrior","guard","skeleton","zombie","giant-rat","commoner","scout","brown-bear" (skeleton, zombie: needs Magic).
Rules by kind. News: the teller has news; use {place} exactly once, and never say or hint that something waits there; one row in four has no slot. Need: no reward is promised. Find: small, no value given. Threat: seen ahead in time, not yet attacking, and they want something that is not only a fight. Weather: what the weather has done or is doing here, and the choice it makes.
People stay about a day; a sight may stay for ever. Nothing changes the road itself (no fallen bridge), because the party comes back this way.

**camp** `{"kind","who","moment","shelter","settings","text","needs"}` A seed for something in the night or on waking, when the party sleeps. `kind`: Comes, Dream, Sign. `who`: "Visitor" or "Companion" for Comes, else null. `moment`: Night, Waking or Either. `shelter`: Indoors, Outdoors or Either; Either must fit a cellar, an inn and a tent. One sentence, at most 35 words.
Comes: {person} exactly once, who wants to talk, ask, warn or tell news, and can go home after. A companion is already of the party. No he or she: use "they" or word round it. They bring no treasure and no job. Nobody hostile, hurt, taken or dead.
Dream: plainly a dream. It shows one clear picture, and tells nothing as a fact. Say "the dreamer". Sign: seen or heard from the bed or the camp; it can be ignored and nothing is lost; no theft from the party, no attack.
Never the hour, the weather, the moon, the season, or what the hero does, feels or decides, or that anybody is on watch.

**rumours** `{"truth","text","really","settings","needs"}` What people say. `truth`: "True", "Half", "False", a third of each. `text`: as somebody says it aloud, in their own voice, without quotation marks, slots {other} {thing} {place} allowed, at most two. `really`: one plain sentence of what is so. For True, add the thing the teller does not know.
A false one must be false for an interesting reason: who started it, or what was misheard. Following any of them must lead to somebody or something.

**things** `{"kind","key","nature","past","settings","needs"}` A small thing with a past. `kind`: Plain (a tool, a paper, a keepsake), Treasure (worth money, small), Gear. `key`: null, but for Gear one of "club","dagger","handaxe","javelin","light-hammer","mace","quarterstaff","sickle","spear","dart","shortbow","sling","shortsword","scimitar","rapier","whip","trident","war-pick","longbow","longsword","leather-armor","padded-armor","studded-leather-armor","hide-armor","chain-shirt","shield".
`nature`: a noun phrase that can fill {thing}, starting with "a" or "an" or "a pair of", at most 10 words, that tells it from any other. `past`: one sentence on who had it and why it matters to somebody still living. No magic, no power, no famous deed, no price.
