/// When a page gives the players a name the arc kept secret, and when a shared word does not (#432,
/// docs/design/secret-names.md). The names and the words are from saved eval stories.
module RPGGen.Core.Tests.SecretNamesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private someone name =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = "a secret"
          Visual = PlayersView.publicLook
          Description = PlayersView.publicLook
          StatBlock = None
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

/// The fixture world with these people made in it.
let private withPeople (names: string list) = apply world (names |> List.map someone)

let private idOf (world: World) (name: string) =
    (world.Characters.Values |> Seq.find (fun character -> character.Name = name)).Id

let private givesPerson (others: string list) name text =
    let world, _ = withPeople (name :: others)
    PlayersView.gives world (EntityRef.Character(idOf world name), name) text

let private givesPlace name text = PlayersView.gives world (EntityRef.Location(LocationId "x"), name) text

let private page number narration arced : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = arced
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = if number = 0 then setupEvents else []
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

[<Tests>]
let tests =
    testList
        "secret names"
        [ for name, text in
              [ "Saltmarsh Smugglers", "a smear of red wax, the property of the Saltmarsh guild"
                "Saltmarsh Smugglers", "the smoky taverns back in Saltmarsh, where voices are low"
                "Saltmarsh Smugglers", "a messenger from the Saltmarsh thieves' guild"
                "The Blackwood Crew", "a wary Blackwood lookout in the treeline"
                "Customs Guard", "A weary Customs Watchman stepped into the light."
                "Customs Guard", "the official seal of the Customs House"
                "The Echoing Sentry", "the silence of the Echoing Descent"
                "Orla's Echo", "the worn marble of Saint Orla's Steps"
                "The Silt-Eater Scout", "a group of Silt-Eaters watched"
                "The Grey Silt", "a single Silt-Skulker scrambled through the spray"
                "The Low Tide", "at low tide the boats lie on the mud"
                "The Smugglers", "Elara the Smuggler laughs"
                "Wenna Saltgrave", "The Saltgraves are an old family."
                "the-iron-sentinel", "someone carrying all that heavy iron" ] do
              test $"a shared word does not give away {name}: {text}" {
                  Expect.isFalse (givesPerson [] name text) "still secret"
              }

          for name, text in
              [ "Saltmarsh Smugglers", "Two Saltmarsh Smugglers row in."
                "Saltmarsh Smugglers", "A Saltmarsh Smuggler rows in."
                "Silas the Mute", "she knelt by Silas. With nimble fingers"
                "Wenna Saltgrave", "\"Wenna!\" he calls."
                "Wenna Saltgrave", "Old Saltgrave shakes her head."
                "Old Man Elric", "A man named Elric was hauling a skiff."
                "The Silent Sentinel", "the Sentinel's shadow looms"
                "The Ferryman", "The Ferryman appeared near the tide pools."
                "The Silent Ferryman", "The Ferryman appeared near the tide pools."
                "Joss the ferryman", "They wave to the ferryman."
                "Joss the ferryman", "Joss waves back."
                "The Silt-Walkers", "They had cornered a lone Silt-Walker."
                "The Mudlarks", "A group of Mudlarks emerged."
                "Silas Vane's Men", "the plain clothes of Silas Vane’s men"
                "the-iron-sentinel", "The Iron Sentinel turns its head." ] do
              test $"an honest name still gives {name}: {text}" { Expect.isTrue (givesPerson [] name text) "known" }

          test "a word two people share names neither of them; the whole name does" {
              Expect.isFalse (givesPerson [ "Captain Vane" ] "Silas Vane" "Vane smiles.") "which Vane?"
              Expect.isTrue (givesPerson [ "Captain Vane" ] "Silas Vane" "Silas smiles.") "only one Silas"
              Expect.isTrue (givesPerson [ "Captain Vane" ] "Silas Vane" "Silas Vane smiles.") "the whole name"
              Expect.isTrue (givesPerson [ "Silas Vane's Men" ] "Silas Vane" "Vane smiles.") "his men are no other Vane"
          }

          test "a place is given by its whole name, not by a common word" {
              Expect.isFalse (givesPlace "The Low Tide Wharf" "Low angle looking up at three thugs") "Low"
              Expect.isFalse (givesPlace "the-deep-stairs" "tracing the deep grooves in the stone") "deep"
              Expect.isFalse (givesPlace "The Gilded Scale" "the crest of the Silver Scale guild") "Scale"
              Expect.isFalse (givesPlace "The Shingle" "the wet shingle") "shingle"
              Expect.isTrue (givesPlace "the-deep-stairs" "The deep stairs beckoned them.") "the id's words"
              Expect.isTrue (givesPlace "Slop-Bucket Alley" "the mouth of Slop-Bucket Alley") "whole"
              Expect.isTrue (givesPlace "The Watcher's Landing" "the gloom of the Watcher’s Landing") "curly"
              Expect.isTrue (givesPlace "The Old Ferry Landing" "the shelter of the Ferry Landing") "without Old"
              Expect.isTrue (givesPlace "The Wreckage of the Gull" "near the wreckage of the *Gull*") "any case"
          }

          test "the last word of a place names it after 'the', as the name writes it, when no other has it" {
              Expect.isTrue (givesPlace "Saltgrave Foundry" "Smoke rises from the Foundry.") "the Foundry"
              Expect.isFalse (givesPlace "Saltgrave Foundry" "Smoke rises from the old foundry.") "a common noun"
              Expect.isFalse (givesPlace "Saltgrave Foundry" "Smoke rises from the Foundry Road.") "another name"

              let here = world.Locations[world.PartyLocation]

              let other =
                  { world with
                      Locations =
                          world.Locations
                          |> Map.add
                              (LocationId "y")
                              { here with
                                  Id = LocationId "y"
                                  Name = "Old Foundry" } }

              Expect.isFalse
                  (PlayersView.gives
                      other
                      (EntityRef.Location(LocationId "x"), "Saltgrave Foundry")
                      "Smoke rises from the Foundry.")
                  "which foundry?"
          }

          test "no name is empty words" {
              Expect.isFalse (givesPlace "" "They wait.") "empty"
              Expect.isFalse (givesPlace "The" "They wait.") "an article"
          }

          test "a gang named by one word stays out of every players' view, and out of the notes they read" {
              let _, arced = withPeople [ "Saltmarsh Smugglers" ]

              let pages =
                  [ page 0 "The tide is out." None
                    page 1 "They walk on." (Some arced)
                    page 2 "Red wax: the mark of the Saltmarsh guild." None ]

              let after = Evolve.ofPages pages
              let gang = idOf after "Saltmarsh Smugglers"
              let seen = PlayersView.seen pages "" after
              Expect.isTrue (after.Characters.ContainsKey gang) "the gang is in the world"

              Expect.isFalse
                  (PlayersView.present seen.World |> List.exists (fun person -> person.Id = gang))
                  "not present"

              Expect.isFalse (PlayersView.showsCharacter seen gang) "not shown"
              Expect.isEmpty (PlayersView.plain pages after) "no look is asked for"

              Expect.isTrue
                  (PlayersView.namesHidden seen "The Saltmarsh Smugglers hide in the cave.")
                  "their note is out"

              Expect.isFalse (PlayersView.namesHidden seen "The Saltmarsh guild seals its crates.") "the guild's stays"

              let met = pages @ [ page 3 "The Saltmarsh Smugglers step out." None ]
              let known = PlayersView.seen met "" after
              Expect.isTrue (PlayersView.showsCharacter known gang) "named: known"
          } ]
