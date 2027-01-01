/// What a new-story request begins from: a tale by key, the first tale for an empty body, a written world checked by
/// Core.Creation before any folder exists, and never the first tale by accident (review, 9 Dec).
module RPGGen.Server.Tests.BeginningTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Server.Backend

let private tales: Tale list =
    [ { Key = "compass"
        Title = "The Silver Compass"
        Genre = "coast"
        Party = [ "Mira"; "Bram" ]
        World = None }
      { Key = "bell"
        Title = "The Drowned Bell"
        Genre = "canals"
        Party = [ "Ysolde"; "Fenn" ]
        World = None } ]

let private rogue: Creation.PcChoice =
    { Name = "Wren"
      Pronouns = Some Pronouns.They
      Concept = "a quiet thief"
      Looks = "a thin woman in a grey cloak"
      Class = "rogue"
      Array = (Creation.suggested "rogue").Value
      Plus2 = Dexterity
      Plus1 = Intelligence
      Skills = [ Stealth; Perception; Acrobatics; Investigation ]
      Expertise = [ Stealth; Perception ] }

let private world: Creation.WorldChoice =
    { Title = "Mill Ford"
      Genre = "fantasy"
      Tone = "wry"
      Magic = "rare"
      Limits = "no gods"
      ArtStyle = "woodcut engraving"
      Place = "Mill Ford"
      PlaceDescription = "A ford by a ruined mill."
      PlaceLooks = "a river crossing by a ruined watermill"
      Weather = "rain"
      StartHour = 9
      Party = [ rogue ] }

let private newStoryOf =
    Program.newStoryOf (fun _ -> Error "nobody") (fun () -> None) (Backend.withHeroes [] [])

let private body (request: Program.NewStoryRequest) = Json.serialize request

[<Tests>]
let tests =
    testList
        "beginnings"
        [ test "an empty body begins the first tale; a key begins that tale" {
              Expect.equal
                  (Program.beginningOf tales "")
                  (Ok("The Silver Compass", FromTale "compass"))
                  "empty: the first"

              Expect.equal
                  (Program.beginningOf tales "{}")
                  (Ok("The Silver Compass", FromTale "compass"))
                  "{}: the first"

              Expect.equal
                  (Program.beginningOf
                      tales
                      (body
                          { Tale = Some "bell"
                            Surprise = None
                            Party = None
                            World = None
                            Style = None
                            Difficulty = None
                            Brief = None
                            Said = None
                            People = None }))
                  (Ok("The Drowned Bell", FromTale "bell"))
                  "the named tale"
          }

          test "people picked from the library come with a written world, by their ids (#331)" {
              let one: CharacterLibrary.LibraryCharacter =
                  { Hero = { rogue with Name = "Odo Marsh" }
                    Talk = Some "slowly"
                    Voice = None
                    Meet = None
                    Portrait = None
                    From = None }

              let library id =
                  match id with
                  | "odo" -> Ok one
                  | "wren" -> Ok { one with Hero = rogue }
                  | _ -> Error "no such character"

              let ask people =
                  match
                      Program.newStoryOf
                          library
                          (fun () -> None)
                          (Backend.withHeroes [] [])
                          tales
                          (body
                              { Tale = None
                                Surprise = None
                                Party = None
                                World = Some world
                                Style = None
                                Difficulty = None
                                Brief = None
                                Said = None
                                People = people })
                  with
                  | Ok(_, Written(spec, _), _) -> Ok(spec.Given |> List.map (fun person -> person.Name, person.Talk))
                  | Ok other -> failtest $"{other}"
                  | Error reasons -> Error reasons

              Expect.equal (ask None) (Ok []) "none asked for"
              Expect.equal (ask (Some [ "odo" ])) (Ok [ "Odo Marsh", Some "slowly" ]) "given"
              Expect.equal (ask (Some [ "nobody" ])) (Error [ "no such character" ]) "not in the library"

              let nulled =
                  (body
                      { Tale = None
                        Surprise = None
                        Party = None
                        World = Some world
                        Style = None
                        Difficulty = None
                        Brief = None
                        Said = None
                        People = Some [ "odo" ] })
                      .Replace("[\"odo\"]", "[null]")

              Expect.isError
                  (Program.newStoryOf library (fun () -> None) (Backend.withHeroes [] []) tales nulled)
                  "a null is nobody"

              let brief: QuestBrief =
                  { Premise = "a lost bell"
                    MainQuest = "find it"
                    People =
                      [ { Name = "Odo Vane"
                          Pronouns = Some Pronouns.He
                          Nature = "a ferryman" } ]
                    Places =
                      [ { Name = "Gull Rock"
                          About = "a bare rock"
                          Safe = false } ]
                    Scale = StoryScale.Full }

              let talkOf (said: string list option) =
                  match
                      Program.newStoryOf
                          library
                          (fun () -> None)
                          (Backend.withHeroes [] [])
                          tales
                          (body
                              { Tale = None
                                Surprise = None
                                Party = None
                                World = Some world
                                Style = None
                                Difficulty = None
                                Brief = Some brief
                                Said = said
                                People = Some [ "odo" ] })
                  with
                  | Ok(_, Written(spec, _), _) -> Ok((Option.get spec.Brief).People.Head.Name, spec.Given.Length)
                  | Ok other -> failtest $"{other}"
                  | Error reasons -> Error reasons

              let name, met = Expect.wantOk (talkOf None) "a name that the model picked stops nobody (#582)"
              Expect.isFalse (Creation.isCalledAs name "Odo Marsh") name
              Expect.equal met 1 "and Odo is met"

              Expect.equal
                  (talkOf (Some [ "a ferryman, Odo" ]))
                  (Error [ "somebody other than Odo Marsh: one in this tale has the same first name already" ])
                  "the player's own words are kept, and they choose"

              Expect.equal
                  (ask (Some [ "wren" ]))
                  (Error [ "Wren is in this tale already: choose one of them" ])
                  "a hero is not met"
          }

          test "a request's difficulty comes with its beginning; none asked for is Normal (#154, #594)" {
              let ask difficulty =
                  newStoryOf
                      tales
                      (body
                          { Tale = None
                            Surprise = None
                            Party = None
                            World = Some world
                            Style = None
                            Difficulty = difficulty
                            Brief = None
                            Said = None
                            People = None })
                  |> Result.map (fun (_, _, difficulty) -> difficulty)

              Expect.equal (ask (Some StoryDifficulty.Gentle)) (Ok(Some StoryDifficulty.Gentle)) "gentle"
              Expect.equal (ask (Some StoryDifficulty.Normal)) (Ok(Some StoryDifficulty.Normal)) "normal"
              Expect.equal (ask None) (Ok(Some StoryDifficulty.Normal)) "none asked for"

              Expect.equal
                  (newStoryOf tales "" |> Result.map (fun (_, _, difficulty) -> difficulty))
                  (Ok(Some StoryDifficulty.Normal))
                  "a ready-made tale"

              Expect.equal
                  (newStoryOf tales "{\"Tale\":\"bell\",\"Difficulty\":\"Hard\"}")
                  (Ok("The Drowned Bell", FromTale "bell", Some StoryDifficulty.Hard))
                  "a tale too, by name"

              Expect.isError (newStoryOf tales "{\"Difficulty\":\"Brutal\"}") "an unknown difficulty"
          }

          test "an unknown tale or unreadable JSON is an error, never the first tale" {
              Expect.stringContains
                  (Expect.wantError
                      (Program.beginningOf
                          tales
                          (body
                              { Tale = Some "nowhere"
                                Surprise = None
                                Party = None
                                World = None
                                Style = None
                                Difficulty = None
                                Brief = None
                                Said = None
                                People = None }))
                      "unknown key"
                   |> String.concat "; ")
                  "no tale"
                  "says which"
          }

          test "a written world becomes its opening spec, titled by the world" {
              match
                  Program.beginningOf
                      tales
                      (body
                          { Tale = None
                            Surprise = None
                            Party = None
                            World = Some world
                            Style = None
                            Difficulty = None
                            Brief = None
                            Said = None
                            People = None })
              with
              | Ok(title, Written(spec, style)) ->
                  Expect.equal title "Mill Ford" "the world's title"
                  Expect.equal (spec.Party |> List.map _.Name) [ "Wren" ] "the party"
                  Expect.equal spec.Party.Head.Abilities.Dex 17 "15 + 2"
                  Expect.isNonEmpty spec.Party.Head.Gear "the rogue's kit"
                  Expect.isNone style "no preset named: the world's own ArtStyle"
                  Expect.equal spec.Bible.ArtStyle "woodcut engraving" "as written"
              | other -> failtest $"expected a written world, got %A{other}"
          }

          test "a written world with a style preset keeps its key, and the bible holds the preset's prompt (#10)" {
              let watercolour = (Illustrate.tryStyle "watercolour").Value

              match
                  Program.beginningOf
                      tales
                      (body
                          { Tale = None
                            Surprise = None
                            Party = None
                            World = Some world
                            Style = Some "watercolour"
                            Difficulty = None
                            Brief = None
                            Said = None
                            People = None })
              with
              | Ok(_, (Written(spec, style) as beginning)) ->
                  Expect.equal style (Some "watercolour") "the key"
                  Expect.equal (Backend.styleOf beginning) (Some "watercolour") "the header's style"
                  Expect.equal spec.Bible.ArtStyle watercolour.Prompt "the preset's prompt replaces the written text"
              | other -> failtest $"expected a written world, got %A{other}"

              // The preset stands in for an empty ArtStyle, which Core would refuse on its own.
              Expect.isOk
                  (Program.beginningOf
                      tales
                      (body
                          { Tale = None
                            Surprise = None
                            Party = None
                            World = Some { world with ArtStyle = "" }
                            Style = Some "gouache"
                            Difficulty = None
                            Brief = None
                            Said = None
                            People = None }))
                  "an empty written style with a preset"

              Expect.equal (Backend.styleOf (FromTale "compass")) None "a tale draws in its bible's style"
          }

          test "an unknown style preset is refused, with the world's other reasons (#10)" {
              let reasons =
                  Expect.wantError
                      (Program.beginningOf
                          tales
                          (body
                              { Tale = None
                                Surprise = None
                                Party = None
                                World = Some { world with Title = "" }
                                Style = Some "crayon"
                                Difficulty = None
                                Brief = None
                                Said = None
                                People = None }))
                      "refused"

              let error = String.concat "; " reasons
              Expect.stringContains error "the art style 'crayon' is not one of engraving" "names the presets"
              Expect.stringContains error "title is empty" "and the world's own reason"
          }

          test "a written world that breaks the rules is refused with every reason" {
              let bad =
                  { world with
                      Title = ""
                      Party = [ { rogue with Expertise = [] } ] }

              let reasons =
                  Expect.wantError
                      (Program.beginningOf
                          tales
                          (body
                              { Tale = None
                                Surprise = None
                                Party = None
                                World = Some bad
                                Style = None
                                Difficulty = None
                                Brief = None
                                Said = None
                                People = None }))
                      "refused"

              Expect.isGreaterThanOrEqual reasons.Length 2 "one reason per line"
              let error = String.concat "; " reasons
              Expect.stringContains error "title is empty" "the title"
              Expect.stringContains error "Expertise" "the expertise"
          }

          test "a world with a null or missing text field is refused, never a server error" {
              let written =
                  body
                      { Tale = None
                        Surprise = None
                        Party = None
                        World = Some world
                        Style = None
                        Difficulty = None
                        Brief = None
                        Said = None
                        People = None }

              for broken in
                  [ written.Replace("\"Title\":\"Mill Ford\"", "\"Title\":null")
                    written.Replace("\"Genre\":\"fantasy\",", "")
                    written.Replace("\"Name\":\"Wren\"", "\"Name\":null") ] do
                  Expect.notEqual broken written "the test changed the body"

                  match
                      (try
                          Ok(Program.beginningOf tales broken)
                       with error ->
                           Error error.Message)
                  with
                  | Ok outcome -> Expect.isError outcome broken
                  | Error thrown -> failtest $"threw instead of refusing: {thrown}"
          }

          test "the wizard's offer: classes, the six abilities with their fields, the array, limits and a style" {
              let offer = StoryView.creation
              Expect.equal offer.Classes.Length 12 "twelve classes"
              Expect.equal (offer.Abilities |> List.map _.Field) [ "Str"; "Dex"; "Con"; "Int"; "Wis"; "Cha" ] "fields"
              Expect.equal offer.StandardArray Creation.standardArray "the array"

              Expect.equal
                  (offer.Styles |> List.map _.Key)
                  [ "engraving"; "watercolour"; "gouache"; "ink-and-wash"; "illuminated" ]
                  "the style presets, the default first"

              Expect.equal (offer.MaxParty, offer.MaxTitle) (4, 60) "limits"
          }

          test "the class data offers the twelve SRD classes with their skills and kits" {
              Expect.equal StoryView.classes.Length 12 "twelve classes"
              let rogueView = StoryView.classes |> List.find (fun view -> view.Key = "rogue")
              Expect.equal rogueView.Expertise 2 "rogue expertise"
              Expect.contains (rogueView.Skills |> List.map _.Name) "Sleight of Hand" "spaced skill names"
              Expect.contains rogueView.Kit "Thieves' Tools" "the kit"
          } ]
