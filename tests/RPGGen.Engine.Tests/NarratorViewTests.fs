/// The Narrator sees the page as the players will (#239): a person, thing or way the world hides, a place found only
/// through a hidden way, and what is there, never reach its slice or its facts; the Resolver's slice keeps them all. The
/// arc's part (roles, unnamed arc-made things, the opening) is in ArcStepTests.
module RPGGen.Engine.Tests.NarratorViewTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private here = world.PartyLocation
let private oldTam = world.Characters[tam]

let private lurker =
    { oldTam with
        Id = CharacterId "grey-lurker"
        Name = "Grey Lurker"
        Concept = "lurker-concept"
        Tags = Set [ "hidden" ] }

let private cellar =
    { world.Locations[here] with
        Id = LocationId "smugglers-cellar"
        Name = "Smugglers Cellar"
        Exits = [] }

let private guard =
    { oldTam with
        Id = CharacterId "cellar-guard"
        Name = "Cellar Guard"
        Location = cellar.Id }

let private crack =
    { To = cellar.Id
      Label = "a crack behind the nets"
      Tags = Set [ "hidden" ] }

let private events =
    [ CharacterCreated lurker; LocationCreated cellar; ExitAdded(here, crack); CharacterCreated guard ]

let private hidden = Evolve.fold world events
let private pages = [ { blank 0 with Events = setupEvents } ]

let private secret =
    [ "Grey Lurker"; "lurker-concept"; "a crack behind the nets"; "Smugglers Cellar"; "Cellar Guard" ]

[<Tests>]
let tests =
    testList
        "narrator's view (#239)"
        [ test "what the world hides, and a place found only by a hidden way, never reach the Narrator's slice" {
              let full = Slice.stateSlice hidden pages

              for words in secret do
                  Expect.stringContains full words $"the Resolver's slice keeps '{words}'"

              let narrator = Slice.playersSlice (PlayersView.seen pages "" hidden) pages

              for words in secret do
                  Expect.isFalse (narrator.Contains words) $"the Narrator's slice holds no '{words}'"

              Expect.stringContains narrator "Old Tam" "a person in plain sight is shown"
              Expect.stringContains narrator "Old Mill" "a known place is shown"
          }

          test "the Narrator is told no fact about what it may not see" {
              let told =
                  Slice.playersFacts (PlayersView.seen pages "" hidden) world hidden events |> String.concat "\n"

              let all = Slice.facts world hidden events |> String.concat "\n"
              Expect.stringContains all "Grey Lurker appears" "the full facts hold the lurker"

              for words in secret do
                  Expect.isFalse (told.Contains words) $"no fact names '{words}'"

              let mender =
                  { oldTam with
                      Id = CharacterId "net-mender"
                      Name = "Net Mender" }

              let seenAfter = Evolve.fold hidden [ CharacterCreated mender ]

              Expect.contains
                  (Slice.playersFacts (PlayersView.seen pages "" seenAfter) hidden seenAfter [ CharacterCreated mender ]
                   |> List.map (fun fact -> fact.StartsWith "Net Mender appears"))
                  true
                  "a person in plain sight appears"
          }

          test "anyone in the fight is shown, and whatever the party holds" {
              let fight =
                  { hidden with
                      Combat =
                          Some
                              { Round = 1
                                Order =
                                  [ { Id = lurker.Id
                                      Side = FoeSide
                                      Initiative = 10
                                      Zone = None } ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None } }

              Expect.stringContains
                  (Slice.playersSlice (PlayersView.seen pages "" fight) pages)
                  "Grey Lurker"
                  "a combatant"

              let kept = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira)

              let tucked =
                  { world with
                      Items =
                          world.Items.Add(
                              kept.Id,
                              { kept with
                                  Tags = kept.Tags.Add "hidden" }
                          ) }

              Expect.stringContains
                  (Slice.playersSlice (PlayersView.seen pages "" tucked) pages)
                  kept.Name
                  "the party's own things"
          } ]
