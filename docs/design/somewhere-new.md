# Take me somewhere new: our lands as places to begin

25 December 2026. On paper: nothing built, no model asked. **Ryan decides before the button goes in.** Ryan's answer, 27 December: build it, and put it in if its test passes.

Today a new story of ours begins from one of three tales, or from a world that the player types. The 16 lands of `spikes/region-469/lands.txt` could be tales too, a new one each time. Ryan: "it's an adventure to be discovered", "we might start at home when an attack happens, or on the road at an inn, whatever!"

**What it promises:** another place to begin. **What it does not:** a plot that needs its land. That was tried three ways and stopped (`land-first.md`). Its last reading gave the reason for this page: what ties a story to its ground comes from the world's line and its start.

## 1. What a land lacks to be a tale

A tale is a `Setup.OpeningSpec`, and the server's list of tales is a key and one of these.

| Part | The land has it | To write by hand, for each land |
|---|---|---|
| Title, genre, tone, magic, limits | yes | |
| Art style | the three tales share one line; use the same | |
| **The party** | **no: the largest gap** | two heroes: name, pronouns, who they are and why they are here, looks, class, skills. `Creation` gives the scores, the gear and the gold for a class |
| The start | name and looks | two or three sentences that also tell of the places near it. #484 works because the start's own words tell of them |
| Nearby places | name, what one sees, looks, the way there | which three; the way back |
| Weather and hour | no | one of each |

- **Only three places are sent,** as in the tales, all told of in the start's words. The players may see them on the map at once. The land's other places, its dangers and its secrets are not used yet; they wait for the map that reads a land.
- **Where a land begins is chosen by hand, and it varies:** in about a third the heroes live there, in a third they have just come by road or boat, in a third they sit in an inn or a market. The 16 as written all start in a safe place where people meet, so some starts are written again.
- **What happens there stays the planner's.** It is asked already for something under way in front of the party: "a threat arriving, a quarrel, a theft". So an attack at home can come, and nobody promises one.

## 2. The button

- **One card in the library, "Take me somewhere new".** One press begins a story. No list of 16, no name of the land before the book opens, no question about a kind of story.
- **The draw is code's:** a land whose title is in no saved story. The stories folder is the player's memory; the server reads titles from it already (#482). A deleted story is forgotten, and its land may come again.
- **When all 16 are told,** the one told longest ago comes back, and #482 picks another kind of trouble for it.
- **The three tales and "Write your own" stay.**
- **Not in the first version:** the player's own characters in a land. The heroes come with it, as in the tales. It would be the first thing to ask for next. *(Since 29 December, #577: every card asks who the heroes are, with those of the land chosen already.)*

## 3. What it costs

| | |
|---|---|
| By hand | 32 heroes, 16 starts, 48 ways back, weather and hour. One session, no GPU. Then the check for known names |
| Code | the lands as openings, the draw, one more way to ask for a story, one card, tests. No prompt changes, no new call |
| At the start | nothing more than a tale |
| GPU | about 13 minutes, once, for the smoke run |

## 4. The smoke run, and its marks

**Six lands,** the first of the draw by hash with two of each kind of start, against **six stories of the three tales,** two of each. The lands become openings that `run` can play, so no button is needed for it. Each story: the start, then three fixed lines: *go to a place that the start told of; ask somebody there what is going on; go to a second such place.* Two blind readers, who do not know which are tales.

| | Mark | Pass |
|---|---|---|
| N1 | **The opening works:** something is happening, in this place, to these heroes, and one can see what to do next | 5 of 6, each reader |
| N2 | The opening keeps to the world: nothing that its limits refuse, no other land's names | 6 of 6, each reader |
| N3 | **Places are right,** 12 moves: the page and the state are both at the place asked for | 6 of 12, and at most 2 fewer than the tales (#484 had 10 of 15) |
| N4 | The state goes to some other place | at most 1 of 12 |
| N5 | **Hangs together:** the plan, with its acts | 4 of 6, and at most 1 fewer than the tales, each reader |
| N6 | Failed starts or turns, broken invariants | 0 |

- **What six can show:** only a large fault. The tales' plans hang together in about 78 of 100; a land as good as that has 4 of 6 or more in 88% of runs, and one as poor as 50 of 100 still does in 34%.
- **Reported:** the time of the start; how many of the six open with the same kind of trouble; "which of these would you go on playing?"
- **N1, N2 or N6 fails:** no button. **N3 or N4 fails:** the lands' starts are written again, and only those moves are played once more. **N5 fails:** 12 more plans of each kind, plans only (about 5 minutes); worse again, no button.
- **After a pass** the other ten are read by one reader for N1 and N2 before they go in, on their openings alone (about 5 minutes).

## 5. How it would look, in words

The library opens as today. Under "Begin a new tale" there are now five cards. The new one stands first:

```
+--------------------------------------------+
|  Somewhere new                             |
|  A place you have not been, and two people |
|  who are in the middle of it.              |
|                                            |
|  ( Take me somewhere new )                 |
+--------------------------------------------+
|  The Silver Compass  |  The Drowned Bell   |
|  Under Greyhollow    |  A tale of your own |
```

They press it. The library closes and the book lies open at an empty page, as it does for a tale. The title is written at the top, and this is the first that they hear of it: *Eight Streets on the Water*. Then the page comes. A great raft square rocks under eight huge knots; the first street creaks on its rope; the kelp barns stand over two gangplanks, and far out the market is coming home on its line. Two people whom they have not met before stand there with wet boots, and something is already going on in front of them. The map shows where they are and three places that they could go to.

Next week they press it again and it is a valley of cider cellars.

**For Ryan to decide:**

1. Does the button go in, if the smoke run passes?
2. Are heroes who come with the land right for the first version, or must one bring one's own from the start? *Our advice: let them come with the land. It keeps the button to one press.*

## 6. Frozen before any land was written (27 December)

Ryan said yes to both questions. Section 4 stands. This fixes what it left open; the commit has no land and no run.

- **One change to N3.** Under Greyhollow tells of one place only, so the tales could not make 12 moves. Its second move goes back to the start, The Broken Gate, which the page also tells of. All other stories go to the first and then the second place of their list.
- **Which start a land gets, and which six play,** by one rule: the 16 Ids in the order of SHA-256 of `somewhere-new` and the Id. The kinds go round that list: they live there, they have just come, they sit in an inn or a market. The first six play, so there are two of each kind.

| | They live there | They have just come | An inn or a market |
|---|---|---|---|
| **These play** | berry-bogs-of-the-one-sluice, ladder-town-in-the-quarry | city-on-the-bridge, cheese-caves-and-herd-lift | charcoal-forest, valley-of-the-long-bones |
| The other ten | ship-breakers-port, raft-town-on-the-kelp, tide-farms-and-drowned-lane, cider-valley-cellars | college-warm-tunnels, slate-mountain-cartway, hanging-houses-cave | caravan-that-never-left, mushroom-terraces-rented-light, city-of-painted-streets |

- **The three lines** come from one template (`read.fsx lines`): "We go to {first}.", "We ask somebody here what is going on.", "We leave here and go to {second}." Lands: seed 1. Tales: seeds 1 and 2.
- **N3 counts a page** as #484 did: the party is there or on the way, for both readers. The state must be at the place. A second move goes through the start, as no nearby place leads to another; it is the same for the tales.
- **N6** also counts broken invariants of every page.
- **The readers' brief and the scorer** are `spikes/somewhere-new/brief.md` and `read.fsx`. The readers finish the openings before they open the plans, which are in another order.
- **After a failed mark** section 4 says what follows, and no land's words change between the run and the score.

## 7. The smoke run, 27 December: every mark passes

Runs `20261227-163452-somewhere-lands` and `20261227-163555-somewhere-tales`, eval mode, 12 stories, 0 failed; build of the commit before the run. Two blind readers.

| | Lands | Tales | |
|---|---|---|---|
| N1 the opening works (5) | 6 and 6 of 6 | 4 and 4 | pass |
| N2 it keeps to the world (6) | 6 and 6 | 6 and 6 | pass |
| N3 page and state both right (6, and at most 2 fewer) | **12 of 12** | 9 of 12 | pass |
| N4 the state goes elsewhere (1) | 0 | 1 | pass |
| N5 hangs together (4, and at most 1 fewer) | 6 and 6 | 5 and 5 | pass |
| N6 failed, broken invariants (0) | 0 | 0 | pass |
| R would go on playing | 6 and 5 | 5 and 6 | |

- **What it does not show:** that lands are better than tales. Six stories show only a large fault, and there was none.
- **"On the way" counts as right in N3,** as in #484. On 7 of the 12 land moves the page ends before the party arrives, while the state has them there already (tales: 5 of the 9 that count). That is how play is today, and not a matter of the lands.
- **The openings are alike in kind.** Two of the six open on an unnatural silence, one on unnatural soot, one on water gone wrong, one on knocking from below. The planner picks them, and nothing here changes that; the tales have the same leaning (noise below, a stolen relic).
- **The start** took 50 to 81 s in the lands and 57 to 93 s in the tales, two at a time.
- **The writing was read once by a fresh editor before the run.** What it found was mended first: a hero whose magic broke his land's own rule, a hero too close to a famous one, a title that a book series has, and jokes and numbers used again and again.

**After the run, a fresh reviewer of the code found one fault in the words,** and it is mended: the question "is there any magic here?" says "In this world, magic is ..." before a land's line, and in 12 of 16 the line did not go on from it ("magic is belongs to fires"). Only those lines changed, in their grammar and not in what they say. Five of the six lands that played are among them, so their stories were told with the older line. The other ten are read with the mended ones.

**The other ten,** run `20261227-165436-somewhere-rest`, their openings alone, in the mended words: 10 of 10 work and 10 of 10 keep to the world, one reader; 0 failed, 0 broken invariants. The closest call is Vellamy, where stage directions made by an illusion trip a man, and an illusion there cannot hurt.

**Left as it is:** two tabs that press at the same moment may get the same land; then #482 gives the second story another trouble.

**The card is in** (`Lands.draw`, `Surprise` in the new-story request, `tests/e2e/surprise.spec.ts`). Its name is Ryan's to pick; what stands there now is the first of three:

| Title | Line | Button |
|---|---|---|
| **A tale you do not know yet** | The book picks the land and the two heroes. | Surprise me |
| Let the book choose | A land and two heroes that you have not met. | Surprise me |
| Surprise me | The book picks the land and the two heroes. | Open the book |
