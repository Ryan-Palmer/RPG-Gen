/// What a new-story request begins from: a tale by key, the first tale for an empty body, a written world checked by
/// Core.Creation before any folder exists, and never the first tale by accident (review, 9 Dec).
module RPGGen.Server.Tests.BeginningTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Server.Backend

let private tales: Tale list =
    [ { Key = "compass"; Title = "The Silver Compass"; Genre = "coast"; Party = [ "Mira"; "Bram" ] }
      { Key = "bell"; Title = "The Drowned Bell"; Genre = "canals"; Party = [ "Ysolde"; "Fenn" ] } ]

let private rogue: Creation.PcChoice =
    { Name = "Wren"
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

let private body (request: Program.NewStoryRequest) = Json.serialize request

[<Tests>]
let tests =
    testList
        "beginnings"
        [ test "an empty body begins the first tale; a key begins that tale" {
              Expect.equal (Program.beginningOf tales "") (Ok("The Silver Compass", FromTale "compass")) "empty: the first"
              Expect.equal (Program.beginningOf tales "{}") (Ok("The Silver Compass", FromTale "compass")) "{}: the first"

              Expect.equal
                  (Program.beginningOf tales (body { Tale = Some "bell"; World = None }))
                  (Ok("The Drowned Bell", FromTale "bell"))
                  "the named tale"
          }

          test "an unknown tale or unreadable JSON is an error, never the first tale" {
              Expect.stringContains
                  (Expect.wantError (Program.beginningOf tales (body { Tale = Some "nowhere"; World = None })) "unknown key")
                  "no tale"
                  "says which"

              Expect.stringContains (Expect.wantError (Program.beginningOf tales "{\"World\": {\"Title\": 3}") "bad JSON") "unreadable" "unreadable"
          }

          test "a written world becomes its opening spec, titled by the world" {
              match Program.beginningOf tales (body { Tale = None; World = Some world }) with
              | Ok(title, Written spec) ->
                  Expect.equal title "Mill Ford" "the world's title"
                  Expect.equal (spec.Party |> List.map _.Name) [ "Wren" ] "the party"
                  Expect.equal spec.Party.Head.Abilities.Dex 17 "15 + 2"
                  Expect.isNonEmpty spec.Party.Head.Gear "the rogue's kit"
              | other -> failtest $"expected a written world, got %A{other}"
          }

          test "a written world that breaks the rules is refused with every reason" {
              let bad = { world with Title = ""; Party = [ { rogue with Expertise = [] } ] }
              let error = Expect.wantError (Program.beginningOf tales (body { Tale = None; World = Some bad })) "refused"
              Expect.stringContains error "title is empty" "the title"
              Expect.stringContains error "Expertise" "the expertise"
          }

          test "the class data offers the twelve SRD classes with their skills and kits" {
              Expect.equal StoryView.classes.Length 12 "twelve classes"
              let rogueView = StoryView.classes |> List.find (fun view -> view.Key = "rogue")
              Expect.equal rogueView.Expertise 2 "rogue expertise"
              Expect.contains (rogueView.Skills |> List.map _.Name) "Sleight of Hand" "spaced skill names"
              Expect.contains rogueView.Kit "Thieves' Tools" "the kit"
          } ]
