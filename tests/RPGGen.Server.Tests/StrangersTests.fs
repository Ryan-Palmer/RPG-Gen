/// Somebody whom a page shows and whose name no page has told (#582, Core/Strangers.fs): nothing that the players are sent
/// holds the name, and they are found by their look.
module RPGGen.Server.Tests.StrangersTests

open System
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private silas = CharacterId "silas-marrow"

let private anybody =
    Fixture.story.World.Characters.Values |> Seq.find (fun character -> character.Kind = NonPlayer)

let private someone name visual : Character =
    { anybody with
        Id = silas
        Name = name
        Visual = visual
        Description = visual
        Concept = "a smuggler"
        StatBlock = Some "commoner"
        Class = None
        Kind = NonPlayer
        Attitude = Indifferent
        Life = Alive
        Tags = Set.empty
        Location = Fixture.story.World.PartyLocation }

let private marrow =
    { someone "Silas Marrow" "A gaunt man in a soaked wool coat, clutching a sack." with
        Description = "Silas is a gaunt man who counts his fingers." }

let private someQuest = Fixture.story.World.Quests.Values |> Seq.head

let private quest: Quest =
    { someQuest with
        Id = QuestId "sack"
        Title = "Silas Marrow's Sack"
        Goal = "Find out what Silas carries."
        Status = Active
        Notes = [ "Marrow looks at the sea." ] }

/// One more page, on which he comes.
let private lastPage = List.last Fixture.story.Pages

let private meeting (input: string) (narration: string) (events: Event list) : Page =
    { lastPage with
        Number = Fixture.story.Pages.Length
        Input = input
        Actions = []
        Rolls = [ Refused(silas, "Silas Marrow cannot act: Silas is afraid") ]
        Summary = "Silas Marrow steps out of the dark. The party meets Silas."
        Narration = narration
        Shot =
            Some
                { Shot = "Silas Marrow by the door"
                  Mood = "dim" }
        // Written by one who knows every name.
        Chronicle =
            Some
                { From = 1
                  ThesePages = "Silas Marrow came in from the dark. Marrow had a sack."
                  WholeStory = "They met Silas Marrow." }
        Asides = None
        Arced = None
        Plotted = None
        Counter = None
        Events = events }

let private lantern: Item =
    { (Fixture.story.World.Items.Values |> Seq.head) with
        Id = ItemId "lantern"
        Name = "Silas's Lantern"
        Holder = HeldBy Fixture.story.World.Party.Head }

let private comes = [ CharacterCreated marrow; QuestStarted quest; ItemCreated lantern ]
let private unnamed = "A gaunt man in a wet coat steps out of the dark. \"Leave the sack,\" he says."

let private storyOf (pages: Page list) : Store.Story =
    { Fixture.story with
        Pages = Fixture.story.Pages @ pages }

let private next (narration: string) (events: Event list) (page: Page) =
    { page with
        Number = page.Number + 1
        Input = "We look at him"
        Rolls = []
        Summary = "They look."
        Shot = None
        Narration = narration
        Events = events }

let private met = meeting "I open the door" unnamed comes
let private calledIn (story: Store.Story) = (Strangers.ofPages story.Pages).Called.TryFind silas

let private leaks (text: string) =
    [ "Silas"; "Marrow" ] |> List.filter (fun name -> text.Contains(name, StringComparison.Ordinal))

let private looks =
    [ "A gaunt man in a soaked wool coat, clutching a sack.", "the gaunt man in a soaked wool coat"
      "A middle-aged man, sturdy, short, dark brown hair, heavy wool tunic.", "the middle-aged man"
      // A comma between two words for one thing: the thing is left out, not half told.
      "A man in dark, rain-slicked clothing, partially obscured by the fog.", "the man"
      "A pale, trembling young man with wide, terrified eyes", "the pale, trembling young man"
      "a chimney sweep as thin as his brush", "the chimney sweep"
      "the head digger, white to the eyelashes", "the head digger"
      "A long, rusted blade hovering inches above the floor.", "the long, rusted blade"
      "scarred mercenary captain in a dented breastplate", "the scarred mercenary captain in a dented breastplate"
      "Three men in heavy, dark coats with faces obscured.", "the three men"
      "His eyes are wide and bloodshot", "the stranger"
      "", "the stranger" ]

[<Tests>]
let tests =
    testList
        "strangers (#582)"
        [ test "a look makes a short name" {
              for visual, called in looks do
                  Expect.equal (Strangers.look (someone "Silas" visual)) called visual
          }

          test "nothing the players are sent tells a name that no page told" {
              let story = storyOf [ met ]
              let view = StoryView.ofStory story
              let world = Strangers.known story.Pages story.World

              for what, sent in
                  [ "the view", Json.serialize view
                    "the page as it comes",
                    Json.serialize (StoryView.eventForPlayers Fixture.story.Pages (Shared.PageReady met))
                    "the dice as they fall",
                    Json.serialize (StoryView.eventForPlayers story.Pages (Shared.Rolled "Silas Marrow is hit"))
                    "a refusal",
                    Json.serialize (StoryView.eventForPlayers story.Pages (Shared.Failed "Silas is not here"))
                    "the quill", Json.serialize (Commands.completions world)
                    "the asker's prompt", Questions.prompt story "Who is he?"
                    "what code answers of the jobs", Json.serialize (Questions.known story "Which jobs are open?")
                    "what code answers of people", Json.serialize (Questions.known story "Where is the gaunt man?")
                    "the suggester's prompt", Suggest.prompt view
                    "the bound book", Bound.served "." view ] do
                  Expect.equal (leaks sent) [] what

              Expect.isNonEmpty (Questions.known story "Which jobs are open?").Parts "code does answer that one"

              // Nor may a model that answers the player see it in an id.
              for what, sent in
                  [ "the prompt", Questions.prompt story "Who is he?"
                    "the schema", Schema.tableReply (Questions.describedIn story) ] do
                  Expect.isFalse (sent.Contains "silas-marrow\"" || sent.Contains "silas-marrow:") what

              let person = view.People |> List.find (fun person -> person.Id = Id.character silas)
              Expect.equal person.Name "The gaunt man in a soaked wool coat" "his look stands for him"

              let page = List.last view.Pages

              Expect.equal
                  page.Summary
                  "The gaunt man in a soaked wool coat steps out of the dark. The party meets the gaunt man in a soaked wool coat."
                  "in a sentence, and at the start of one"
          }

          test "the page tells the name, and everything has it" {
              let told = storyOf [ met; met |> next "\"Silas,\" he says. \"Silas Marrow.\"" [] ]
              Expect.isNone (calledIn told) "told"
              let view = StoryView.ofStory told
              let person = view.People |> List.find (fun person -> person.Id = Id.character silas)
              Expect.equal person.Name "Silas Marrow" "his name"
              Expect.stringContains (view.Pages[met.Number]).Summary "Silas Marrow" "on the pages before it too"
          }

          test "a rumour of a name does not say who has it" {
              let rumour = meeting "I listen" "\"Silas Marrow has your sack,\" says the ferryman." []
              let story = storyOf [ rumour; { met with Number = rumour.Number + 1 } ]
              Expect.isSome (calledIn story) "this man has not said who he is"
              // What was read is not taken back.
              let view = StoryView.ofStory story
              Expect.exists view.Quests (fun quest -> quest.Title = "Silas Marrow's Sack") "the quest keeps the name"
              Expect.equal (leaks (List.last view.Pages).Summary) [] "but the page he is on does not say so"
              let dice = (List.last view.Dice).Rolls
              Expect.all dice (fun roll -> leaks $"{roll.Who} {roll.Reason}" = []) "the dice do not say that it is he"
          }

          test "whom the players know is no stranger" {
              let hired =
                  storyOf
                      [ met
                        met |> next "He nods and follows them." [ CompanionJoined { marrow with Class = Some "rogue" } ] ]

              Expect.isNone (calledIn hired) "one of the party"

              Expect.isNone
                  (calledIn (
                      storyOf
                          [ { met with
                                Input = "I look for my old friend Silas Marrow" } ]
                  ))
                  "the player's own words brought him in"

              let guessed =
                  storyOf
                      [ met
                        { next "He says nothing." [] met with
                            Input = "\"Are you Silas?\"" } ]

              Expect.isSome (calledIn guessed) "a guess is not answered"

              for name, visual, block in
                  [ "Harbour Guard", "A man in mail.", "guard"
                    "Pig Trainer", "a pig trainer with a black smear", "commoner"
                    "Rusted Sentinel", "Rusted Sentinel", "commoner"
                    "Skitter-Claw", "A giant, pale spider", "wolf" ] do
                  let one =
                      { someone name visual with
                          StatBlock = Some block }

                  let story = storyOf [ meeting "I wait" "Something comes." [ CharacterCreated one ] ]
                  Expect.isNone (calledIn story) $"{name} says what they are"
          }

          test "whom the storyteller named before the state had them is no stranger; whom a speech names is" {
              let before narration =
                  calledIn (storyOf [ meeting "I look" narration []; { met with Number = met.Number + 1 } ])

              Expect.isNone (before "A man named Silas Marrow kneels by the door.") "he was there"
              Expect.isSome (before "“A man named Silas Marrow has it,” says Tam.") "talk of him"
          }

          test "a trade in small letters is told, and a name with a trade after it is not" {
              let called name narration =
                  calledIn (
                      storyOf
                          [ meeting "I wait" narration [ CharacterCreated(someone name "Stout, with a red apron") ] ]
                  )

              Expect.isNone (called "Kelpwife" "The stout kelpwife wipes a cup.") "that is what she is"
              Expect.isSome (called "Kelpwife" "Somebody wipes a cup.") "not told"

              // A trade is no secret, whether a page has the word or not.
              for name in
                  [ "Innkeeper"
                    "Barkeep"
                    "Landlord"
                    "Landlady"
                    "Fishwife"
                    "Dockhand"
                    "Hooded Porters"
                    "The Innkeeper"
                    "Weary Brewer" ] do
                  Expect.isNone (called name "Somebody wipes a cup.") name

              Expect.isSome (called "Marta the Innkeeper" "Somebody wipes a cup.") "her name is Marta"

              // A surname is a name, though the table of trades has the word.
              for name in [ "Jon Carter"; "Mira Cooper" ] do
                  Expect.isSome (called name "Somebody steps out.") name

              Expect.isSome (called "Silas the Smuggler" "A smuggler steps out.") "his name is Silas"
              Expect.isNone (called "Silas the Smuggler" "\"I am Silas,\" he says.") "told"
          }

          test "the storyteller and the log get the name for the look that the player typed" {
              let story = storyOf [ met ]
              let world = Strangers.known story.Pages story.World

              let line = "/say the gaunt man in a soaked wool coat \"Are you the gaunt man in a soaked wool coat?\""
              let actions = Expect.wantOk (Commands.ofInput world line).Value line
              let intent = (Strangers.named world story.World actions).Head.Intent
              Expect.stringContains intent "Silas Marrow" "whom she speaks to"
              Expect.stringEnds intent "\"Are you the gaunt man in a soaked wool coat?\"" "her words are hers"
          }

          test "a look with 'with' or 'by' in it can be asked along" {
              for visual in [ "A nervous woman with frantic eyes"; "A thin man by the door" ] do
                  let one = someone "Orla Pell" visual

                  let story = storyOf [ meeting "I wait" "Somebody comes." [ CharacterCreated one ] ]
                  let world = Strangers.known story.Pages story.World

                  for ending in [ ""; " with deception" ] do
                      let line = $"/recruit {Strangers.look one}{ending}"
                      Expect.isSome (Commands.recruit world line) line
          }

          test
              "one rule: no name that only an untold description explains, and no untold description beside a hidden name" {
              let keeper =
                  { someone "Coin Clipper" "Stout, with a red apron" with
                      Description = "He is a coin clipper who owes the gang money." }

              let story narration = storyOf [ meeting "I wait" narration [ CharacterCreated keeper ] ]
              let quiet = story "Somebody wipes a cup."
              Expect.isSome (calledIn quiet) "no page told what he is"
              let told = story "\"He is a coin clipper, and he owes the gang money,\" says Tam."
              Expect.isNone (calledIn told) "a page did"

              let card (story: Store.Story) =
                  (StoryView.ofStory story).People |> List.find (fun person -> person.Id = Id.character silas)

              Expect.stringContains (card told).Description "owes the gang money" "what was told is shown"
              let hidden = Json.serialize (StoryView.ofStory quiet)

              for word in [ "Clipper"; "clipper"; "gang money" ] do
                  Expect.isFalse (hidden.Contains word) $"'{word}' is sent nowhere"

              Expect.equal (card quiet).Description "Stout, with a red apron" "the look stands for it"
          }

          test "a job's asker is named only when a page named them" {
              let isKnown (name: string) =
                  AskKnown.isKnown
                      (Evolve.ofPages (storyOf [ met ]).Pages)
                      [ { Id = silas
                          Name = name
                          Place = "the inn"
                          IsHere = true
                          IsDead = false } ]
                      silas

              Expect.isFalse (isKnown "The gaunt man") "listed by his look"
              Expect.isTrue (isKnown "Silas Marrow") "by his name"
          }

          test "two of one look are told apart" {
              let other =
                  { marrow with
                      Id = CharacterId "odo"
                      Name = "Odo Pell" }

              let story =
                  storyOf
                      [ { met with
                            Events = CharacterCreated other :: comes } ]

              Expect.equal
                  ((Strangers.ofPages story.Pages).Called |> Map.toList)
                  [ CharacterId "odo", "the gaunt man in a soaked wool coat"
                    silas, "the second gaunt man in a soaked wool coat" ]
                  "in the order they came"
          }

          test "a stranger is found by the look, and not by the name" {
              let story = storyOf [ met ]
              let world = Strangers.known story.Pages story.World

              let saysTo (whom: string) =
                  match Commands.ofInput world $"/recruit {whom}" with
                  | Some(Ok [ action ]) -> Ok action.Intent
                  | Some(Error reason) -> Error reason
                  | other -> Error $"{other}"

              for typed in
                  [ "the gaunt man in a soaked wool coat"; "gaunt man"; "the man"; "man in a soaked wool coat" ] do
                  let intent = Expect.wantOk (saysTo typed) typed
                  Expect.stringContains intent "the gaunt man in a soaked wool coat" typed
                  Expect.equal (leaks intent) [] typed

              Expect.isError (saysTo "Odo") "nobody"

              // Each choice the quill offers is read back as the same person.
              let verbs = (Commands.completions world).Actors.Head.Verbs

              for verb in [ "recruit"; "attack"; "say" ] do
                  let choices =
                      verbs
                      |> List.filter (fun one -> one.Verb = verb)
                      |> List.collect _.Arguments
                      |> List.truncate 1
                      |> List.collect _.Choices
                      |> List.filter (fun choice -> choice.Id = Some(Id.character silas))

                  for choice in choices do
                      let line = if verb = "say" then $"/say {choice.Value} \"Well?\"" else $"/{verb} {choice.Value}"
                      Expect.isTrue (Commands.ofInput world line |> Option.exists Result.isOk) line
          } ]
