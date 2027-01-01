/// The ask route (#120): a question to the DM between pages. Rules questions are answered by code with no model call;
/// others by the asker, never while a turn is being written; a check is offered as a `/check` command; a model's
/// answer is stored as an aside on the latest page with the facts it told, checked by Core; no time passes. The
/// players-only prompt is checked for leaks in PlayersViewTests.
module RPGGen.Server.Tests.QuestionsTests

open System
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend whose Ask answers as the fake engine does and counts its calls.
let private asking (calls: int ref) : Backend.Backend =
    { Fixture.unused with
        Ask =
            fun _ prompt _ ->
                Interlocked.Increment &calls.contents |> ignore
                Task.FromResult(Ok(FakeEngine.answer prompt)) }

/// POST the route with a question: the status and the reply's text.
let private post stories backend id (question: string) =
    Http.send (Questions.ask stories backend (Pictures.none ()) id) "POST" (Json.serialize {| Question = question |})

let private replyOf (text: string) =
    match Json.deserialize<Questions.Reply> text with
    | Ok reply -> reply
    | Error error -> failtest error

/// The story as stored: no page written, no time passed. Its asides, if any.
/// The story's asides, with no page or time gone by. The fixture is from before the map (#340), so its first aside also
/// keeps where the places stand; that event is left out here.
let private unchanged (stories: Store.StoriesRoot) (id: string) =
    match Store.load stories id with
    | Ok story ->
        Expect.equal
            (story.Pages |> List.map (fun page -> { page with Asides = None }))
            Fixture.story.Pages
            "no page written"

        Expect.equal story.World.Clock Fixture.story.World.Clock "no time passed"

        story.Pages
        |> List.collect (fun page -> page.Asides |> Option.defaultValue [])
        |> List.map (fun aside ->
            { aside with
                Events = aside.Events |> List.filter (_.IsMapDrawn >> not) })
    | Error error -> failtest error

[<Tests>]
let tests =
    testList
        "ask route (#120)"
        [ testTask "a question for the DM: one model call, the answer and its new fact stored as an aside" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0

              let! status, text = post stories (asking calls) id "/ask how far is the tower?"
              Expect.equal status 200 "answered"
              Expect.equal calls.Value 1 "one model call"
              let reply = replyOf text
              Expect.equal reply.Question "how far is the tower?" "the question without /ask"
              Expect.equal reply.Source "dm" "the DM's"
              Expect.isNone reply.Check "no check"
              Expect.equal reply.Page (Fixture.story.Pages.Length - 1) "the latest page"

              match unchanged stories id with
              | [ aside ] ->
                  Expect.equal aside.Question "how far is the tower?" "the question"
                  Expect.equal aside.Answer reply.Answer "the answer"

                  Expect.equal
                      aside.Events
                      [ FactSet(FakeEngine.towerFact, "half a day's walk north, past the old ford") ]
                      "the fact"
              | other -> failtestf "one aside expected: %A" other

              // The fact is in the world, so later pages' state slice holds it.
              let story = Expect.wantOk (Store.load stories id) "loads"

              Expect.exists
                  (story.Pages |> List.collect Evolve.pageEvents)
                  _.IsMapDrawn
                  "the aside keeps where the places stand (#340)"

              Expect.equal
                  (story.World.Facts.TryFind FakeEngine.towerFact)
                  (Some "half a day's walk north, past the old ford")
                  "in the world"

              // Asked again: answered from what was told, and nothing new.
              let! _, again = post stories (asking calls) id "how far is the tower?"
              Expect.stringStarts (replyOf again).Answer "As you were told" "from the table's record"

              match unchanged stories id with
              | [ _; second ] -> Expect.isEmpty second.Events "no new fact"
              | other -> failtestf "two asides expected: %A" other
          }

          testTask
              "we are already there: code sets the place, stores it as an aside, and a tear-out takes it back (#589)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let foot, landing = LocationId "cliff-foot", LocationId "old-ferry-landing"
              let placeOf id = (Expect.wantOk (Store.load stories id) "loads").World.PartyLocation

              let press id (at: LocationId) =
                  Http.send
                      (Questions.ask stories (asking (ref 0)) (Pictures.none ()) id)
                      "POST"
                      (Json.serialize
                          {| Question = "We are already at Cliff Foot."
                             At = Id.location at |})

              let id = Fixture.storeCanned stories
              Expect.equal (placeOf id) landing "where the log has them"
              let calls = ref 0
              let! status, text = post stories (asking calls) id "GM, we are already at the Cliff Foot."
              Expect.equal (status, calls.Value) (200, 0) "answered with no model call"
              Expect.stringContains (replyOf text).Answer "Cliff Foot" "told"
              Expect.equal (placeOf id) foot "there"

              match unchanged stories id with
              | [ aside ] ->
                  Expect.equal aside.Question "GM, we are already at the Cliff Foot." "the player's words"
                  Expect.exists aside.Events _.IsPartyMoved "the move, in the log"
              | other -> failtestf "one aside expected: %A" other

              // Said again: true already, and nothing more is stored.
              let! status, _ = post stories (asking calls) id "GM, we are already at the Cliff Foot."
              Expect.equal status 200 "answered"
              Expect.hasLength (unchanged stories id) 1 "one aside still"

              // The page goes, and what was said on it.
              let torn = Store.tearOut stories id
              Expect.isOk torn "torn out"
              Expect.equal (placeOf id) landing "as before"

              // The map's button sends the place itself; one that the map does not show is refused.
              let pressed = Fixture.storeCanned stories
              let! status, _ = press pressed foot
              Expect.equal (status, placeOf pressed) (200, foot) "by the map"
              let! status, _ = press (Fixture.storeCanned stories) (LocationId "nowhere")
              Expect.equal status 409 "no such place"
          }

          testTask "an answer whose fact the world contradicts is refused: you can't tell from here" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories

              let before = Fixture.story.World.Facts[FakeEngine.secretFact]
              let! status, text = post stories (asking (ref 0)) id "what is the secret of the tide?"
              Expect.equal status 200 "answered"
              Expect.equal (replyOf text).Answer Ask.cannotTell "nothing invented"
              Expect.isFalse (text.Contains before) "the hidden value is not told"

              match unchanged stories id with
              | [ aside ] ->
                  Expect.isEmpty aside.Events "no fact set"
                  Expect.isNonEmpty aside.Rejected "the refusal is kept for the DM"
              | other -> failtestf "one aside expected: %A" other

              let story = Expect.wantOk (Store.load stories id) "loads"
              Expect.equal story.World.Facts[FakeEngine.secretFact] before "the world is unchanged"
          }

          testTask "tearing out the page takes its asides; a fork keeps those up to its page" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories

              let last = Fixture.story.Pages.Length - 1
              let! _ = post stories (asking (ref 0)) id "how far is the tower?"

              let forked = Expect.wantOk (Store.fork stories id last 7UL DateTimeOffset.UtcNow) "forked"
              let child = Expect.wantOk (Store.load stories forked.Id) "the fork loads"

              Expect.equal
                  (child.World.Facts.TryFind FakeEngine.towerFact)
                  (Some "half a day's walk north, past the old ford")
                  "carried"

              let earlier =
                  Expect.wantOk (Store.fork stories id (last - 1) 8UL DateTimeOffset.UtcNow) "forked earlier"

              let before = Expect.wantOk (Store.load stories earlier.Id) "loads"
              Expect.isNone (before.World.Facts.TryFind FakeEngine.towerFact) "not before its page"

              Expect.isOk (Store.tearOut stories id) "torn out"
              let torn = Expect.wantOk (Store.load stories id) "loads"
              Expect.isNone (torn.World.Facts.TryFind FakeEngine.towerFact) "gone with its page"
              Expect.isTrue (torn.Pages |> List.forall (fun page -> page.Asides.IsNone)) "no asides left"
          }

          testTask "a question a roll would settle offers a check command" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories

              let! status, text = post stories (asking (ref 0)) id "is he lying?"
              Expect.equal status 200 "answered"
              let reply = replyOf text
              Expect.equal reply.Check (Some "/check insight") "the offer"
              Expect.equal reply.Skill (Some "Insight") "its skill"
              Expect.isEmpty (unchanged stories id |> List.collect _.Events) "no fact"
          }

          testTask "a rules question is answered by code, with no model call, even while a turn is written" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0
              let scribe = Scribe.forStory id

              match! Scribe.claim scribe with
              | Error refusal -> failtestf "could not take the pen: %A" refusal
              | Ok claim ->
                  try
                      let! status, text = post stories (asking calls) id "/ask how many hit points do we have?"
                      Expect.equal status 200 "answered"
                      let reply = replyOf text
                      Expect.equal reply.Source "rules" "code's"
                      Expect.stringContains reply.Answer "hit points" "the answer"
                      Expect.equal calls.Value 0 "no model call"
                  finally
                      Scribe.release scribe claim

              Expect.isEmpty (unchanged stories id) "a rules answer is not stored"
          }

          testTask "a question of two parts: code's is said and not stored, the DM is asked only the rest" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0
              let question = "how many hit points do we have, and how far is the tower?"
              let! status, text = post stories (asking calls) id question
              Expect.equal status 200 "answered"
              let reply = replyOf text
              Expect.equal reply.Question question "the question whole"
              Expect.stringContains reply.Answer "hit points" "code's part"
              Expect.stringContains reply.Answer "north" "the DM's part"
              Expect.equal calls.Value 1 "one model call"

              match unchanged stories id with
              | [ aside ] ->
                  Expect.equal aside.Question "how far is the tower?" "only what the DM was asked"
                  Expect.isFalse (aside.Answer.Contains "hit points") "code's words go stale: not kept"
              | other -> failtestf "one aside expected: %A" other
          }

          test "a long question is cut when it is repeated to the DM, a short one never" {
              let page = List.last Fixture.story.Pages

              let toldOf question =
                  let aside: Aside =
                      { Question = question
                        Answer = "Half a day."
                        Events = []
                        Requested = []
                        Rejected = [] }

                  Questions.told [ { page with Asides = Some [ aside ] } ] |> String.concat "\n"

              let short = String.replicate 60 "far? "
              Expect.stringContains (toldOf short) $"Asked: {short.Trim()} Answered" "whole, to the letter"
              let long = toldOf (String.replicate 400 "far? ")
              Expect.isLessThan long.Length 360 "300 characters of it"
              Expect.stringContains long "Answered: Half a day." "and the answer"
          }

          test "what an answer described comes back to the DM as it was said, not as the whole description" {
              let page = List.last Fixture.story.Pages
              let someone = Fixture.story.World.Characters.Keys |> Seq.head

              let aside: Aside =
                  { Question = "what is he wearing?"
                    Answer = "A grey coat."
                    Events = [ DescriptionUpdated(Character someone, "a paid informer. wears a grey coat") ]
                    Requested = []
                    Rejected = [] }

              let told = Questions.told [ { page with Asides = Some [ aside ] } ] |> String.concat "\n"
              Expect.stringContains told "A grey coat." "the answer"
              Expect.isFalse (told.Contains "informer") "nothing from before it"
          }

          testTask "the people met are the page's own list, answered with no model call" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0
              let! status, text = post stories (asking calls) id "who have we met?"
              Expect.equal status 200 "answered"
              Expect.equal calls.Value 0 "no model call"
              let reply = replyOf text
              let view = StoryView.ofStory Fixture.story
              Expect.isNonEmpty view.People "the fixture has people"

              for person in view.People do
                  Expect.stringContains reply.Answer person.Name "on the page's list"

              for person in Fixture.story.World.Characters.Values do
                  if view.Names |> Map.containsKey (Id.character person.Id) |> not then
                      Expect.isFalse (reply.Answer.Contains person.Name) "nobody the players do not know"
          }

          testTask "no model call while a turn is being written" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0
              let scribe = Scribe.forStory id

              match! Scribe.claim scribe with
              | Error refusal -> failtestf "could not take the pen: %A" refusal
              | Ok claim ->
                  try
                      let! status, _ = post stories (asking calls) id "how far is the tower?"
                      Expect.equal status 409 "refused while the pen is held"
                      Expect.equal calls.Value 0 "no model call"
                  finally
                      Scribe.release scribe claim
          }

          testTask "a scribe that does not answer is a 503, as for a turn, not a 409 (#153)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0
              let scribe = Scribe.forStory id
              let held = new ManualResetEventSlim(false)
              let started = new ManualResetEventSlim(false)

              // A tear-out whose work does not end keeps the scribe from answering anything else.
              let tearOut =
                  Scribe.tearOutWithin (TimeSpan.FromMinutes 1.0) scribe (fun () ->
                      started.Set()
                      held.Wait()
                      Ok())

              Expect.isTrue (started.Wait(TimeSpan.FromSeconds 5.0)) "the scribe is busy with the tear-out"

              try
                  let! status, text = post stories (asking calls) id "how far is the tower?"
                  Expect.equal status 503 "the story is not answering"
                  Expect.stringContains text "not answering" "with the reason"
                  Expect.equal calls.Value 0 "no model call"
              finally
                  held.Set()

              let! _ = tearOut
              ()
          }

          testTask "an empty or long question is a 400 with no model call" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = Fixture.storeCanned stories
              let calls = ref 0

              let! empty, _ = post stories (asking calls) id "/ask   "
              Expect.equal empty 400 "empty"
              let! long, _ = post stories (asking calls) id (String('x', Questions.maxQuestion + 1))
              Expect.equal long 400 "long"
              Expect.equal calls.Value 0 "no model call"
          }

          testTask "an unknown story is a 404" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let! status, _ = post stories (asking (ref 0)) "no-such-story" "how far?"
              Expect.equal status 404 "not found"
          }

          test "the asker's schema offers both kinds of answer, every one an object, and the skills by name" {
              let schema = Schema.tableReply Fixture.story.World
              Expect.stringContains schema "\"Told\"" "told"
              Expect.stringContains schema "\"NeedsCheck\"" "needs a check"
              Expect.stringContains schema "\"Insight\"" "a skill"
              Expect.isFalse (schema.Contains "\"null\"") "no null choice"

              Expect.isLessThan
                  (schema.IndexOf "\"NeedsCheck\"")
                  (schema.IndexOf "\"Told\"")
                  "the roll decision first (#124)"

              Expect.stringContains schema "\"mira\"" "a party member may be described"
              Expect.isFalse (schema.Contains "\"Location\"") "never a place"
          }

          test "someone hidden with the party is neither in the asker's schema nor in what it may describe" {
              let world = Fixture.story.World

              match
                  World.present world
                  |> List.tryFind (fun character -> not (world.Party |> List.contains character.Id))
              with
              | None -> failtest "the fixture should have someone with the party"
              | Some other ->
                  let id = Id.character other.Id
                  Expect.stringContains (Schema.tableReply world) $"\"{id}\"" "visible: in the schema"
                  let hidden = Evolve.fold world [ TagSet(Character other.Id, "hidden") ]
                  Expect.isFalse ((Schema.tableReply hidden).Contains $"\"{id}\"") "hidden: not in the schema"
                  Expect.isFalse (Questions.describable hidden |> List.exists _.Contains(id)) "nor in the prompt's list"
          }

          test "the DM is told how the party's checks on the latest page went, and nobody else's (#646)" {
              let story = Fixture.story
              let hero = story.World.Characters[story.World.Party.Head]

              let roll =
                  { Faces = [ 13 ]
                    Kept = 13
                    Modifier = 5
                    Total = 18
                    Advantage = Normal }

              let rolled who isWon = Checked(who, SkillCheck Medicine, 10, roll, isWon)

              let withRolls rolls =
                  let last = List.last story.Pages

                  { story with
                      Pages = List.updateAt (story.Pages.Length - 1) { last with Rolls = rolls } story.Pages }

              let told =
                  withRolls [ rolled hero.Id true; rolled hero.Id false; rolled (CharacterId "a-stranger") true ]
                  |> Questions.checks

              Expect.equal
                  told
                  [ $"- {hero.Name}: a check of Medicine, succeeded"; $"- {hero.Name}: a check of Medicine, failed" ]
                  "the hero's, in order"

              Expect.isEmpty (Questions.checks (withRolls [])) "no dice, no lines"
          }

          test "the DM is told the rules of a spell that the question names (#646)" {
              let asked = Questions.prompt Fixture.story
              let heading = "THE RULES OF THE SPELLS ASKED ABOUT"
              let told = asked "can Cure Wounds or Healing Word cure poison?"
              Expect.stringContains told heading "two spells are named"
              Expect.stringContains told "- Cure Wounds is a 1st-level abjuration spell" "the one"
              Expect.stringContains told "- Healing Word is a 1st-level abjuration spell" "the other"
              Expect.isFalse ((asked "is there any light in the cave?").Contains heading) "an everyday word"

              Expect.stringContains
                  (asked "what does the Light spell do?")
                  "- Light is"
                  "but a spell when it is called one"
          }

          test "the asker's prompt ends with the question and the ask" {
              let prompt = Questions.prompt Fixture.story "  how far is the tower? "
              Expect.stringContains prompt "THE PLAYER ASKS: how far is the tower?" "the question, trimmed"
              Expect.stringEnds prompt "Your answer as the DM." "the ask last"
              Expect.isFalse (prompt.Contains "JOBS THE PARTY WAS TOLD OF") "no job was told"

              let told =
                  TablePrompts.askUser
                      "sheet"
                      []
                      []
                      "the page"
                      [ "- Mira: a check of Medicine, succeeded" ]
                      []
                      [ "- Tam: Mend the roof. The pay is 5 gold." ]
                      [ "- The letter says: Come at dusk." ]
                      [ { Page = 3
                          Words = "A hare was cut into the lintel." } ]
                      []
                      []
                      "what does it pay?"

              Expect.stringContains
                  told
                  "NOT TAKEN YET:\n- Tam: Mend the roof. The pay is 5 gold."
                  "a job, with its pay"

              Expect.stringContains
                  told
                  "the page\n\nCHECKS ROLLED ON THE LATEST PAGE (what a check that succeeded has shown there is known now: tell it, with no second roll; anything else hidden still needs a check):\n- Mira: a check of Medicine, succeeded"
                  "the checks, under the page"

              Expect.stringContains told "WHAT THE PARTY HAS READ:\n- The letter says: Come at dusk." "a writing"

              Expect.stringContains told "Page 3: A hare was cut into the lintel." "an older page, word for word"

              Expect.stringContains TablePrompts.asker "Never decide secrets" "the asker keeps secrets undecided"
          }

          test "the asker is told the story, and no old answer that set nothing (#582)" {
              let aside question answer events =
                  { Question = question
                    Answer = answer
                    Requested = []
                    Rejected = []
                    Events = events }

              let page number =
                  { Fixture.story.Pages.Head with
                      Number = number
                      Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
                      Summary = $"summary {number}."
                      Asides = None
                      Chronicle = None }

              let pages =
                  [ for number in 0..20 ->
                        match number with
                        | 2 ->
                            { page number with
                                Asides =
                                    Some
                                        [ aside "What is open?" "You have not followed the trail to the mill." []
                                          aside
                                              "How deep is the ford?"
                                              "Knee-deep."
                                              [ FactSet("ford-depth", "knee-deep") ]
                                          aside
                                              "What does the miller look like?"
                                              "He has a red beard."
                                              [ DescriptionUpdated(
                                                    Character Fixture.story.World.Party.Head,
                                                    "A red beard."
                                                ) ] ] }
                        | 15 ->
                            { page number with
                                Chronicle =
                                    Some
                                        { From = 0
                                          ThesePages = "They went to the mill."
                                          WholeStory = "They went to the mill and found it burnt." } }
                        | 20 ->
                            { page number with
                                Asides = Some [ aside "Is it dark?" "It is noon." [] ] }
                        | _ -> page number ]

              let story = { Fixture.story with Pages = pages }

              let prompt = Questions.prompt story "Where are we, and what is still open?"
              Expect.stringContains prompt "found it burnt" "the story so far"
              Expect.stringContains prompt "16. summary 16." "and every page since"
              Expect.isFalse (prompt.Contains "not followed the trail") "an answer of long ago says nothing of now"
              Expect.stringContains prompt "Fact (page 2): ford-depth = knee-deep" "what it set still holds"
              Expect.stringContains prompt "It is noon." "an answer of this page"
              Expect.stringContains prompt "He has a red beard." "how somebody looks was told for good"
          }

          test "the asker's story so far has the captions without code's notes (#582)" {
              let page number summary =
                  { Fixture.story.Pages.Head with
                      Number = number
                      Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
                      Summary = summary
                      Asides = None
                      Chronicle = None }

              let story =
                  { Fixture.story with
                      Pages =
                          [ page 0 "They reach the yard."
                            page
                                1
                                "They look round. Still in plain view: A goat stands on the roof. It eats the thatch."
                            page 2 "They ask the price. Nothing is bought yet."
                            page 3 "They walk on." ] }

              let prompt = Questions.prompt story "What is open?"

              Expect.stringContains
                  prompt
                  "1. They look round.\n2. They ask the price.\n3. They walk on."
                  "every page, no notes"
          }

          test "a long question is short where the next ones are asked" {
              let last = List.last Fixture.story.Pages

              let aside: Aside =
                  { Question = "DM, " + String.replicate 300 "word " + "?"
                    Answer = "Yes."
                    Events = []
                    Requested = []
                    Rejected = [] }

              let told = Questions.told [ { last with Asides = Some [ aside ] } ]
              Expect.isLessThan told.Head.Length 350 "cut"
              Expect.stringEnds told.Head "… Answered: Yes." "marked, its answer whole"
          }

          test "a long answer is cut on a word" {
              let tidy = TablePrompts.tidyAnswer (String.replicate 200 "word ")
              Expect.isLessThanOrEqual tidy.Length (TablePrompts.maxAnswer + 1) "capped"
              Expect.stringEnds tidy "…" "marked"
          } ]
