/// Whom the model named as somebody of the tale already is gets another name; only a typed one is refused (#582).
module RPGGen.Core.Tests.NewNamesTests

open Expecto
open RPGGen.Core

let private person name nature : BriefPerson =
    { Name = name
      Pronouns = None
      Nature = nature }

let private place name about : BriefPlace =
    { Name = name
      About = about
      Safe = false }

let private brief: QuestBrief =
    { Premise = "Mira Vane rules the coast, and Mira's word is law."
      MainQuest = "Ask Mira for the bell."
      People = [ person "Mira Vane" "A stern harbour master."; person "Tolly" "A ferryman who fears Mira." ]
      Places = [ place "Gull Rock" "Where Mira Vane keeps the bell." ]
      Scale = StoryScale.Full }

let private named typed heroes others places brief =
    Expect.wantOk (NewNames.brief typed heroes others places brief) "no reason to stop"

let private texts (brief: QuestBrief) =
    [ brief.Premise; brief.MainQuest ]
    @ (brief.People |> List.collect (fun one -> [ one.Name; one.Nature ]))
    @ (brief.Places |> List.collect (fun one -> [ one.Name; one.About ]))

let private pc name =
    { Name = name
      Pronouns = Some Pronouns.She
      Concept = $"{name}, a thief"
      Looks = "tall"
      Class = "rogue"
      Array =
        { Str = 8
          Dex = 15
          Con = 13
          Int = 14
          Wis = 12
          Cha = 10 }
      Plus2 = Dexterity
      Plus1 = Intelligence
      Skills = []
      Expertise = [] }
    : Creation.PcChoice

let private world names : Creation.WorldChoice =
    { Title = "A tale"
      Place = "Gull Rock"
      PlaceDescription = "a rock"
      ArtStyle = "ink"
      Genre = "sea tale"
      Tone = "grim"
      Magic = "rare"
      Limits = ""
      PlaceLooks = "bare"
      Weather = "rain"
      StartHour = 9
      Party = names |> List.map pc }

[<Tests>]
let tests =
    testList
        "new names"
        [ test "a talk with nobody of the same name is left as it is" {
              Expect.equal (named [] [ "Wren" ] [ "Odo" ] [ "The Mill" ] brief) brief "as written"
          }

          test "a person called as a hero is gets another first name, everywhere in the brief" {
              for hero in [ "Mira Reed"; "mira"; "Mira Vane" ] do
                  let given = named [] [ hero ] [] [] brief
                  let name = given.People.Head.Name
                  Expect.isFalse (Creation.isCalledAs name hero) name

                  for text in texts given do
                      Expect.isFalse (text.Contains "Mira") text

                  Expect.stringContains given.Places.Head.About name "the place tells of the same one"
                  Expect.equal given.People[1].Name "Tolly" "the other keeps theirs"
                  Expect.isEmpty (Brief.problems given) "a sound brief"

              Expect.stringEnds (named [] [ "Mira Reed" ] [] [] brief).People.Head.Name " Vane" "a last name stays"
          }

          test "a person called as one from the library or as a place is gets another name too" {
              for others, places in [ [ "Mira Holt" ], []; [], [ "The Mira Vane" ] ] do
                  let name = (named [] [ "Wren" ] others places brief).People.Head.Name
                  Expect.notEqual name "Mira Vane" name
          }

          test "a place called as a hero is gets another name" {
              let given =
                  named
                      []
                      [ "Gull Rock" ]
                      []
                      []
                      { brief with
                          MainQuest = "Sail to Gull Rock." }

              let name = given.Places.Head.Name
              Expect.notEqual name "Gull Rock" name
              Expect.equal given.MainQuest $"Sail to {name}." "and the quest leads there"
          }

          test "a place called as one from the library gets another name too" {
              let given =
                  named
                      []
                      [ "Wren" ]
                      [ "Rock" ]
                      []
                      { brief with
                          Places = [ place "The Rock" "bare" ] }

              Expect.notEqual given.Places.Head.Name "The Rock" given.Places.Head.Name

              Expect.equal
                  (named
                      [ "The Rock" ]
                      [ "Wren" ]
                      [ "Rock" ]
                      []
                      { brief with
                          Places = [ place "The Rock" "bare" ] })
                      .Places.Head.Name
                  "The Rock"
                  "the player's own word stays"
          }

          test "a place named for a person goes with them" {
              let given =
                  named
                      []
                      [ "Mira" ]
                      []
                      []
                      { brief with
                          Places = [ place "Mira's Rest" "an inn" ] }

              Expect.isFalse (given.Places.Head.Name.Contains "Mira") given.Places.Head.Name
          }

          test "a person called as a place's own name is, with a the, gets another name" {
              let given =
                  named
                      []
                      [ "Wren" ]
                      [ "Raven" ]
                      []
                      { brief with
                          People = [ person "The Raven" "a thief" ] }

              Expect.notEqual given.People.Head.Name "The Raven" given.People.Head.Name
          }

          test "in the text, only the one who is renamed is" {
              let told premise people hero =
                  let given =
                      named
                          []
                          [ hero ]
                          []
                          []
                          { brief with
                              Premise = premise
                              People = people }

                  given.Premise, given.People |> List.map _.Name

              let will, names =
                  told
                      "Will Harker has the crown. Will the party take it from Will?"
                      [ person "Will Harker" "a thief" ]
                      "Will Reed"

              let first = names.Head.Split(' ')[0]
              Expect.equal will $"{first} Harker has the crown. Will the party take it from {first}?" "the word stays"

              let both, names =
                  told
                      "Mira Vane hates Mira Holt."
                      [ person "Mira Vane" "a thief"; person "Mira Holt" "a judge" ]
                      "Mira Reed"

              Expect.equal both $"{names[0]} hates {names[1]}." "each has theirs"

              let titled, names = told "Mira guards the bell." [ person "Mira, the Bell-Warden" "stern" ] "Mira Reed"
              let first = names.Head.Split(',')[0]

              Expect.equal
                  (titled, names.Head)
                  ($"{first} guards the bell.", $"{first}, the Bell-Warden")
                  "a comma is no part of it"
          }

          test "which names the player typed" {
              let ask typed picked hero =
                  NewNames.brief
                      [ typed ]
                      [ hero ]
                      []
                      []
                      { brief with
                          People = [ person picked "a tyrant" ] }

              Expect.isError (ask "the tyrant K'thar rules" "K'thar" "K'thar") "with an apostrophe"
              Expect.isError (ask "jean-luc's ship" "Jean-Luc Moreau" "Jean-Luc") "with a hyphen"
              Expect.isError (ask "we follow Will" "Will Harker" "Will Reed") "Will"
              Expect.isOk (ask "the party will steal a crown" "Will Harker" "Will Reed") "will is no Will"
          }

          test "a name that the player typed is refused, with what to change" {
              let reasons =
                  Expect.wantError (NewNames.brief [ "we serve old mira" ] [ "Mira Reed" ] [] [] brief) "refused"

              Expect.equal
                  reasons
                  [ "another name for your hero Mira Reed: you told the storyteller of Mira Vane, and the tale could mean either" ]
                  "the hero"

              Expect.isError
                  (NewNames.brief [ "to Gull Rock" ] [ "Gull Rock" ] [] [] brief)
                  "a typed place is the player's too"

              Expect.isOk
                  (NewNames.brief [ "a stern harbour" ] [ "Mira Reed" ] [] [] brief)
                  "other words are not the name"

              Expect.equal (named [ "Mira" ] [ "Wren" ] [ "Mira Holt" ] [] brief) brief "the typed one stays as typed"
          }

          test "each hero of a rolled world has a name of their own" {
              let long = String.replicate 41 "a"
              let names = [ "Lio"; "Lio"; "You"; "Gull Rock"; "Mira Reed"; "Wren"; "Here"; ""; "李"; long ]
              let rolled = NewNames.world [ "Mira Vane"; "Tolly" ] (world names)
              let made = rolled.Party |> List.map _.Name
              Expect.equal (made[0], made[5]) ("Lio", "Wren") "those that clash with nobody stay"
              Expect.equal (List.distinct made).Length names.Length $"{made}"
              Expect.isFalse (made |> List.exists (Creation.isCalledAs "Mira")) "none of the talk's"
              Expect.isFalse (made |> List.exists Creation.isNoName) "none is You"
              Expect.isTrue (made |> List.forall (fun name -> Slug.ofName name <> "" && name.Length <= 40)) $"{made}"
              Expect.isFalse (List.contains "Here" made) "none is Here"
              Expect.stringStarts rolled.Party[1].Concept made[1] "what is told of them has the new name"
              Expect.equal (NewNames.world [] (world [ "Wren"; "Odo" ])) (world [ "Wren"; "Odo" ]) "a sound one is left"
          } ]
