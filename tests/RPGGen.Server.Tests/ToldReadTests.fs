/// What a player is told outside the page, read as one: the DM's answers (`/ask`), the People page, and words that are put to the DM
/// (docs/design/ask-knows.md, no-thoughts.md, sheet-talk.md).
module RPGGen.Server.Tests.ToldReadTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private last = List.last Fixture.story.Pages
let private world = Fixture.story.World

/// The canned story with one more page of these events.
let private after (narration: string) (events: Event list) : Store.Story =
    { Fixture.story with
        Pages =
            Fixture.story.Pages
            @ [ { last with
                    Number = last.Number + 1
                    Input = "We wait."
                    Actions = []
                    Rolls = []
                    Events = events
                    Asides = None
                    Narration = narration } ] }

/// Somebody the pages have named, and is with the party.
let private met =
    (StoryView.ofStory Fixture.story).People
    |> List.pick (fun person ->
        world.Characters.TryFind(CharacterId person.Id)
        |> Option.filter (fun found -> found.Location = world.PartyLocation || person.Fate = "here"))

let private secret = "a paid informer of the Silt Lantern Brotherhood"

let private descriptionOf (story: Store.Story) =
    (StoryView.ofStory story).People
    |> List.find (fun person -> person.Id = Id.character met.Id)
    |> _.Description

let private stranger: Character =
    { met with
        Id = CharacterId "ottilie-crake"
        Name = "Ottilie Crake"
        Location = world.PartyLocation
        Tags = Set.empty
        Life = Alive }

let private hook: Hook =
    { Key = HookKey "well"
      Title = "The Dry Well"
      Goal = "Find out why the well is dry."
      Holder = ContactPerson stranger.Id
      Pay = Small
      Taken = None
      Place =
        Some
            { At = world.PartyLocation
              Why = "The well is dry."
              Done = "there is water"
              Wants = []
              Really = "It was never dug."
              Against = stranger.Id
              Stood = false
              Doubted = false
              Told = false
              Thing = None
              Carried = None
              Fetch = None
              Shown = "Water."
              InView = false } }

[<Tests>]
let tests =
    testList
        "told outside the page"
        [ test "a detail told at the table does not give away what the storyteller wrote of somebody" {
              let story = after "Nobody speaks." [ DescriptionUpdated(EntityRef.Character met.Id, secret) ]
              Expect.isFalse ((descriptionOf story).Contains "informer") "hidden before the question"

              let aside =
                  Ask.settle
                      story.World
                      "what is he wearing?"
                      "A grey coat with a torn sleeve."
                      [ Ask.Describe(EntityRef.Character met.Id, "wears a grey coat with a torn sleeve") ]

              Expect.isNonEmpty aside.Events "the detail is kept"

              let asked =
                  { story with
                      Pages =
                          story.Pages
                          |> List.map (fun page ->
                              if page.Number = last.Number + 1 then { page with Asides = Some [ aside ] } else page) }

              Expect.isFalse ((descriptionOf asked).Contains "informer") "on the People page"

              Expect.isFalse
                  ((Questions.prompt asked "who is he?").Contains "informer")
                  "nor before the DM who answers the next question"
          }

          test "a job from somebody whom no page has named is told without the name" {
              let made = [ CharacterCreated stranger; HooksSeeded(world.PartyLocation, 1, [ hook ]) ]

              let story narration =
                  let first = after "Rain." []

                  { first with
                      Pages =
                          (first.Pages
                           |> List.map (fun page ->
                               if page.Number = last.Number + 1 then { page with Arced = Some made } else page))
                          @ [ { last with
                                  Number = last.Number + 2
                                  Input = "We listen."
                                  Actions = []
                                  Rolls = []
                                  Asides = None
                                  Events = [ JobTold hook.Key ]
                                  Narration = narration } ] }

              let unnamed = story "An old woman asks you to find out why the well is dry."

              Expect.isFalse
                  ((StoryView.ofStory unnamed).People |> List.exists (fun person -> person.Name = stranger.Name))
                  "not on the People page"

              let told (story: Store.Story) =
                  (Questions.known story "what jobs do we have?").Parts |> List.map snd |> String.concat " "

              Expect.stringContains (told unnamed) "well" "the job is told"
              Expect.isFalse ((told unnamed).Contains "Ottilie") "not whose it is"
              Expect.isFalse ((Questions.prompt unnamed "is it far?").Contains "Ottilie") "nor to the DM who answers"
              Expect.stringContains (told (story "Ottilie Crake asks you about the dry well.")) "Ottilie" "once named"
          }

          test "a page's picture does not take the storyteller's secret to the browser" {
              let story = after "Nobody speaks." [ DescriptionUpdated(EntityRef.Character met.Id, secret) ]

              let drawn =
                  { story with
                      Pages =
                          story.Pages
                          |> List.map (fun page ->
                              { page with
                                  ImagePrompt = Some $"A quay. Now: {secret}." }) }

              Expect.isFalse
                  ((Json.serialize (StoryView.ofStory drawn)).Contains "Silt Lantern")
                  "not in what the browser is sent"
          }
          test "a spell with nobody to cast it on is refused in code's own words" {
              let act: PlannedAction =
                  { Actor = met.Id
                    Intent = "casts Sleep"
                    Kind = NoRoll "casts Sleep" }

              let sleep = Spells.spells |> List.find (fun spell -> spell.Name = "Sleep")

              match (CastChoice.onNobody sleep act).Kind with
              | Impossible reason -> Expect.equal (Refusals.forPlayers [ met.Name ] reason) reason "the reason"
              | other -> failtest $"{other}"
          } ]
