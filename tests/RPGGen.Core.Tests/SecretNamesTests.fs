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

let private person name = EntityRef.Character(CharacterId name), name
let private place name = EntityRef.Location(LocationId name), name

let private givesPerson (others: string list) name text =
    PlayersView.opens (others |> List.map person) (person name) text

let private givesPlace name text = PlayersView.opens [] (place name) text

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
                "Saltmarsh Smugglers", "They sail for Saltmarsh."
                "Saltmarsh Smugglers", "Saltmarsh sleeps."
                "Saltmarsh Smugglers", "Boats crowd Saltmarsh's quay."
                "Saltmarsh Thieves", "They sail for Saltmarsh."
                "Shadowy Figure", "Shadowy shapes move in the fog."
                "Cloaked Man", "Cloaked in mist, the pier is still."
                "Wenna Saltgrave", "the Saltgrave Foundry smokes"
                "Silas Vane", "Silas Reed says no."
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
                "Tobias Reeves", "The Reeve collects his tax."
                "Captain Vane", "\"Captain!\" a sailor shouts."
                "Sister Agnes", "\"Sister, help me,\" Mira says."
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
                "Silas Vane", "\"This is Silas,\" she says."
                "Silas Vane", "You step in front of Silas."
                "Silas Vane", "You look at Silas."
                "Silas Vane", "His brother Silas waits."
                "Silas Vane", "The dying Silas gasps."
                "Silas Vane", "Tell her Silas sent you."
                "Captain Mirelle Voss", "Mirelle nods."
                "Tobias Reeves", "Tobias nods."
                "Silas the Smuggler", "Silas nods."
                "Dockhand Kael", "Kael nods."
                "Saltmarsh Messenger", "the Saltmarsh messenger stumbled toward them"
                "Old Tam Reed", "Tam nods."
                "Elric, the Smuggler", "Elric nods."
                "Wenna O'Malley", "Old O’Malley nods."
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

          test "a role that is in no list opens early; a surname that is a role opens late" {
              Expect.isTrue
                  (givesPerson [] "Saltmarsh Reavers" "They sail for Saltmarsh.")
                  "too early: add the word to the list"

              Expect.isFalse (givesPerson [] "Corin Hand" "Corin nods.") "not yet"
              Expect.isTrue (givesPerson [] "Corin Hand" "Corin Hand nods.") "by the whole name"
              Expect.isTrue (PlayersView.mayTell (person "Corin Hand") "Corin stole it.") "but kept out of the prompts"
          }

          test "a word of a place on the map is nobody's first name" {
              let opens others = PlayersView.opens others (person "Rook Harrow") "They sail for Rook."
              Expect.isTrue (opens []) "a name"
              Expect.isFalse (opens [ place "Rook Landing" ]) "a place"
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

              Expect.isFalse
                  (PlayersView.opens [ place "Old Foundry" ] (place "Saltgrave Foundry") "Smoke rises from the Foundry.")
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
          }

          test "someone the players know stays known when another of the same name turns up later" {
              let _, first = withPeople [ "Silas Vane" ]

              let known =
                  [ page 0 "The tide is out." None; page 1 "They walk on." (Some first); page 2 "Silas nods." None ]

              let _, second = apply (Evolve.ofPages known) [ someone "Silas Reed" ]
              let pages = known @ [ page 3 "The rain goes on." (Some second); page 4 "Silas nods again." None ]
              let after = Evolve.ofPages pages

              Expect.equal
                  (PlayersView.unrevealed pages "" after |> Set.filter _.IsCharacter)
                  (set [ EntityRef.Character(idOf after "Silas Reed") ])
                  "Vane stays open; Reed is not opened by his name"
          }

          test "a name that is only a role opens in small letters, where its owner stands alone in it (#542)" {
              let isSecret (names: string list) (moved: Event list) (words: string) =
                  let _, arced = withPeople names

                  let pages =
                      [ page 0 "The tide is out." None
                        page 1 "They walk on." (Some(arced @ moved))
                        page 2 words None ]

                  let after = Evolve.ofPages pages

                  PlayersView.unrevealed pages "" after |> Set.contains (EntityRef.Character(idOf after names.Head))

              let smugglers = isSecret [ "The Smugglers" ] []
              Expect.isFalse (smugglers "Behind them the smugglers shifted.") "the smugglers"
              Expect.isFalse (smugglers "He did not see the two hooded smugglers.") "with describing words"
              Expect.isTrue (smugglers "The smuggler shifted.") "one is not the many"
              Expect.isTrue (smugglers "Elara the Smuggler laughs.") "somebody's own name"
              Expect.isTrue (smugglers "Many smugglers use this bay.") "smugglers at large"

              for role in [ "Cloak"; "Company"; "Customs"; "Debt"; "Hand"; "Shadow"; "Voice"; "Watch" ] do
                  Expect.isTrue
                      (isSecret [ $"The {role}" ] [] $"They saw the old {role.ToLowerInvariant()} there.")
                      $"{role} is a thing as well"

              Expect.isTrue (isSecret [ "Saltmarsh Smugglers" ] [] "The smugglers shifted.") "no page told Saltmarsh"

              Expect.isTrue
                  (isSecret [ "The Smugglers"; "Saltmarsh Smugglers" ] [] "The smugglers shifted.")
                  "which smugglers?"

              let world', _ = withPeople [ "The Smugglers" ]

              let elsewhere = world'.Locations.Keys |> Seq.find (fun place -> place <> world'.PartyLocation)

              Expect.isTrue
                  (isSecret
                      [ "The Smugglers" ]
                      [ CharacterMoved(idOf world' "The Smugglers", elsewhere) ]
                      "The smugglers have a cave, he says.")
                  "they are not here"
          }

          test "a note is kept back when it may name a secret, though the words would not open it" {
              for name, text in
                  [ "Silas Vane", "Vane murdered the harbourmaster."
                    "Silas Vane", "The bell was stolen on the orders of Silas."
                    "Silas Vane", "It belongs to their uncle Silas."
                    "Silas Vane", "The goods lie in Silas's cellar." ] do
                  Expect.isTrue (PlayersView.mayTell (person name) text) text

              Expect.isFalse
                  (givesPerson [ "Captain Vane" ] "Silas Vane" "Vane murdered the harbourmaster.")
                  "opens neither"

              Expect.isFalse
                  (PlayersView.mayTell (person "the-iron-sentinel") "An iron gate.")
                  "a common word is no name"
          } ]
