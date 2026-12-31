/// The Bestiary: the non-player characters met, only as the party saw them.
module RPGGen.Server.Tests.BestiaryTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fixture = Fixture.story
let private people (story: Store.Story) = Bestiary.people (fun _ -> None) story.Pages
let private tam = CharacterId "old-tam"
let private landing = LocationId "old-ferry-landing" // where the party is at the end of the fixture
let private cliffFoot = LocationId "cliff-foot"

/// The fixture with more pages, each carrying its events.
let private withPages (pages: Event list list) : Store.Story =
    let last = List.last fixture.Pages

    { fixture with
        Pages =
            fixture.Pages
            @ (pages
               |> List.mapi (fun index events ->
                   { last with
                       Number = last.Number + 1 + index
                       Rolls = []
                       // What the players read of the people below, and their names.
                       Narration = $"{Fixture.naming events} They are as first seen. There is a body in the reeds."
                       Events = events })) }

/// A new non-player character, made from Old Tam: alive, somewhere, with tags.
let private stranger (id: string) (name: string) (location: LocationId) (tags: string list) =
    let tamThen = fixture.World.Characters[tam]

    { tamThen with
        Id = CharacterId id
        Name = name
        Location = location
        Life = Alive
        Hp =
            { tamThen.Hp with
                Current = tamThen.Hp.Max }
        Attitude = Indifferent
        Description = $"{name}, as first seen"
        Tags = Set.ofList tags }

let private named (name: string) (list: Bestiary.PersonView list) = list |> List.find (fun person -> person.Name = name)

[<Tests>]
let tests =
    testList
        "bestiary"
        [ test "Old Tam: met on page 2 at the landing, slain by Bram on page 6, as last seen" {
              let tamView = people fixture |> List.exactlyOne
              Expect.equal tamView.Name "Old Tam" "the fixture's only non-player character"
              Expect.equal tamView.Met 2 "met when he was created beside the party"
              Expect.equal tamView.MetAt "Old Ferry Landing" "where the party was"
              Expect.equal tamView.Fate "slain" "a party member's hit killed him"
              Expect.equal tamView.FatePage (Some 6) "on page 6"
              Expect.equal tamView.Life "dead" "dead"
              Expect.equal tamView.Description tamView.Visual "his look: no page told that he was a fisherman"
              let notes = tamView.Notes |> List.map (fun note -> note.Page, note.Text)
              Expect.contains notes (2, "Met at Old Ferry Landing") "how they met"
              Expect.contains notes (6, "Took 7 damage (Bram's Longsword)") "the blow"
              Expect.contains notes (6, "Slain by Bram") "who slew him"
          }

          test "what only the storyteller knows of somebody is nowhere in the story's view" {
              let secret = "belongs to the Reed Hand, acting under duress"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "pell" "Pell" landing [])
                          DescriptionUpdated(EntityRef.Character(CharacterId "pell"), secret)
                          DescriptionUpdated(EntityRef.Character(CharacterId "mira"), secret) ] ]

              Expect.isFalse
                  ((StoryView.ofStory story |> Json.serialize).Contains "duress")
                  "people, sheets, notes, the DM's table and the suggestions are all made from it"
          }

          test "somebody met at a stop on the road was met at the roadside, not at our name for it (#451)" {
              let spot =
                  { fixture.World.Locations[landing] with
                      Id = LocationId "spot"
                      Name = "Roadside between Cliff Foot and Old Ferry Landing"
                      Tags = Set.singleton World.roadside }

              let story =
                  withPages
                      [ [ LocationCreated spot
                          PartyMoved(spot.Id, fixture.World.Party)
                          CharacterCreated(stranger "pell" "Pell" spot.Id []) ] ]

              let pell = people story |> named "Pell"
              Expect.equal (pell.MetAt, pell.LastSeenAt) ("the roadside", "the roadside") "where"
              Expect.isFalse (pell.Notes |> List.exists (fun note -> note.Text.Contains "between")) "nor in a note"
          }

          test "the view carries the people, with a drawn portrait" {
              let drawn (CharacterId id) = if id = "old-tam" then Some "portraits/old-tam.png" else None
              let view = StoryView.ofStoryWith drawn fixture
              Expect.equal (view.People |> List.map _.Portrait) [ Some "portraits/old-tam.png" ] "Old Tam's portrait"
          }

          test "a wound or a healing of 0 is not told as one (#360)" {
              let hp = { Current = 4; Max = 4; Temp = 0 }

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "bones" "Bones" landing [])
                          Damaged(CharacterId "bones", 0, Poison, "a Poison Spray", hp)
                          Healed(CharacterId "bones", 0, hp) ] ]

              let notes = (people story |> named "Bones").Notes |> List.map _.Text
              Expect.contains notes "Not hurt by a Poison Spray" "it took nothing"
              Expect.isFalse (notes |> List.exists (fun note -> note.StartsWith "Took" || note.StartsWith "Healed")) ""
          }

          test "someone never where the party was, or hidden where it is, has not been met" {
              // The Resolver's NewCharacter has no tags: a hidden character comes as CharacterCreated, then TagSet.
              let story =
                  withPages
                      [ [ CharacterCreated(stranger "far-off" "Far-Off Fenn" cliffFoot [])
                          CharacterCreated(stranger "lurker" "The Lurker" landing [])
                          TagSet(Character(CharacterId "lurker"), "hidden")
                          Damaged(CharacterId "lurker", 1, Piercing, "a bramble", { Current = 3; Max = 4; Temp = 0 }) ] ]

              Expect.equal (people story |> List.map _.Name) [ "Old Tam" ] "only Old Tam"
              let json = Json.serialize (StoryView.ofStory story).People
              Expect.isFalse (json.Contains "Fenn" || json.Contains "Lurker") "neither is in the view's People"
          }

          test "someone hidden is met on the page they are revealed, with nothing from before" {
              let lurker = CharacterId "lurker"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "lurker" "The Lurker" landing [ "hidden" ])
                          AttitudeChanged(lurker, Hostile) ]
                        [ TagRemoved(Character lurker, "hidden") ] ]

              let lurkerView = people story |> named "The Lurker"
              Expect.equal lurkerView.Met 10 "met when revealed"

              Expect.equal
                  (lurkerView.Notes |> List.map _.Text)
                  [ "Met at Old Ferry Landing" ]
                  "the hidden turn is not seen"
          }

          test "a companion who left says how they went (#224)" {
              for attitude, note in [ Hostile, "Turned against the party"; Friendly, "Parted from the party" ] do
                  let bess = stranger "bess" "Bess" landing []

                  let member' =
                      { bess with
                          Kind = PlayerCharacter
                          Joined = Some fixture.World.Clock }

                  let story =
                      withPages
                          [ [ CharacterCreated bess ]
                            [ CompanionJoined member' ]
                            [ CompanionLeft(bess.Id, attitude, []) ] ]

                  let bessView = people story |> named "Bess"
                  Expect.contains (bessView.Notes |> List.map _.Text) note "in the Bestiary again, with the parting"
          }

          test "who may be asked to join: someone here, not while their no holds; nobody who is away (#224)" {
              let asked events =
                  (people (withPages [ [ CharacterCreated(stranger "bess" "Bess" landing []) ]; events ])
                   |> named "Bess")
                      .Ask

              let no =
                  JoinRefused(
                      CharacterId "bess",
                      { Attitude = Indifferent
                        // As the canned story stands: no arc, one quest completed.
                        ActsEnded = 1 }
                  )

              Expect.equal (asked []) (Some { Barred = None; Animal = false }) "here"
              let barred = (Expect.wantSome (asked [ no ]) "here still").Barred
              Expect.stringContains (Expect.wantSome barred "barred") "will not join now" "with the reason"
              Expect.isNone (asked [ CharacterMoved(CharacterId "bess", cliffFoot) ]) "gone"
          }

          test "who waits for the party is said to wait (#582)" {
              let bess = CharacterId "bess"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "bess" "Bess" landing []) ]
                        [ WaitSet(bess, Some landing); PartyMoved(cliffFoot, fixture.World.Party) ] ]

              Expect.equal (people story |> named "Bess").Fate "waiting" "not parted"

              let tied = withPages [ [ CharacterCreated(stranger "bess" "Bess" landing []); BoundSet(bess, true) ] ]
              Expect.equal (people tied |> named "Bess").Fate "bound" "the party's prisoner"
              let here story = Suggest.present (StoryView.ofStory story)
              Expect.exists (here tied) _.Contains("Bess") "the suggester may speak of a prisoner who is with them"

              let left =
                  withPages
                      [ [ CharacterCreated(stranger "bess" "Bess" landing []); BoundSet(bess, true) ]
                        [ WaitSet(bess, Some landing); PartyMoved(cliffFoot, fixture.World.Party) ] ]

              Expect.equal (people left |> named "Bess").Fate "bound" "left tied up"
              Expect.isFalse (here left |> List.exists _.Contains("Bess")) "and not of one who was left"

              // The page that took the party back to her is lost (#599).
              let lost =
                  withPages
                      [ [ CharacterCreated(stranger "bess" "Bess" landing []) ]
                        [ PartyMoved(cliffFoot, fixture.World.Party) ]
                        [ BoundSet(bess, true) ]
                        [ WaitSet(bess, Some landing) ] ]

              Expect.equal (people lost |> named "Bess").Fate "bound" "tied where no page has the party"
          }

          test "what happens after the party leaves someone stays unknown" {
              let bess = CharacterId "bess"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "bess" "Bess" landing []) ]
                        [ PartyMoved(cliffFoot, fixture.World.Party) ]
                        [ Damaged(bess, 9, Piercing, "an arrow from the dark", { Current = 0; Max = 4; Temp = 0 })
                          LifeChanged(bess, Dead)
                          DescriptionUpdated(Character bess, "a body in the reeds")
                          AttitudeChanged(bess, Hostile) ] ]

              let bessView = people story |> named "Bess"
              Expect.equal bessView.Life "alive" "alive as last seen"
              Expect.equal bessView.Fate "parted" "the party went its way"
              Expect.equal bessView.Attitude "indifferent" "as last seen"
              Expect.equal bessView.Description "Bess, as first seen" "as last seen"
              Expect.equal bessView.LastSeen 10 "on the page the party left"
              Expect.equal bessView.LastSeenAt "Old Ferry Landing" "at the landing"
              Expect.equal (bessView.Notes |> List.map _.Text) [ "Met at Old Ferry Landing" ] "nothing from off stage"
          }

          test "someone who walks away flees; someone who turns friendly is befriended; someone present is here" {
              let gull = CharacterId "gull"
              let wren = CharacterId "wren"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "gull" "Gull" landing [])
                          CharacterCreated(stranger "wren" "Wren" landing []) ]
                        [ AttitudeChanged(gull, Hostile)
                          CharacterMoved(gull, cliffFoot)
                          AttitudeChanged(wren, Friendly) ] ]

              let met = people story
              let gullView = met |> named "Gull"
              Expect.equal gullView.Fate "fled" "moved off on page 10"
              Expect.equal gullView.FatePage (Some 10) "page 10"
              Expect.equal gullView.Attitude "hostile" "turned hostile before leaving"
              Expect.contains (gullView.Notes |> List.map _.Text) "Left the party's sight" "the party saw him go"
              let wrenView = met |> named "Wren"
              Expect.equal wrenView.Fate "here" "still with the party"
              Expect.isTrue wrenView.Befriended "turned friendly in front of the party"
              Expect.equal (met |> List.map _.Name) [ "Old Tam"; "Gull"; "Wren" ] "in the order met"
          }

          test "a friend or a stranger who walks away went away; only an enemy fled" {
              for attitude, fate in [ Friendly, "went"; Indifferent, "went"; Hostile, "fled" ] do
                  let gull = CharacterId "gull"

                  let story =
                      withPages
                          [ [ CharacterCreated(stranger "gull" "Gull" landing []) ]
                            [ AttitudeChanged(gull, attitude); CharacterMoved(gull, cliffFoot) ] ]

                  let gullView = people story |> named "Gull"
                  Expect.equal (gullView.Fate, gullView.FatePage) (fate, Some 10) $"{attitude}"
          }

          test "someone who came to the party and was left behind did not flee" {
              let gull = CharacterId "gull"

              let story =
                  withPages
                      [ [ CharacterCreated(stranger "gull" "Gull" cliffFoot [])
                          CharacterMoved(gull, landing)
                          PartyMoved(cliffFoot, fixture.World.Party) ] ]

              let gullView = people story |> named "Gull"
              Expect.equal (gullView.Fate, gullView.FatePage) ("parted", None) "the party left"

              Expect.isFalse
                  (gullView.Notes |> List.exists (fun note -> note.Text.StartsWith "Left"))
                  "nor is it told so"
          }

          test "somebody the plan made is met on the first page that names them, not when the plan did it (#582)" {
              let made = CharacterCreated(stranger "mirelle-voss" "Mirelle Voss" landing [])
              let away = PartyMoved(cliffFoot, fixture.World.Party)

              /// The plan makes her on page 9, beside the party; then a page for each of these words and events.
              let told later =
                  let story = withPages ([] :: List.map snd later)
                  let before = fixture.Pages.Length

                  { story with
                      Pages =
                          story.Pages
                          |> List.mapi (fun index page ->
                              if index < before then
                                  page
                              elif index = before then
                                  { page with
                                      Narration = "Rain falls."
                                      Arced = Some [ made ] }
                              else
                                  { page with
                                      Narration = fst later[index - before - 1] }) }
                  |> people
                  |> List.filter (fun person -> person.Id = "mirelle-voss")
                  |> List.map (fun person -> person.Met, person.Fate)

              Expect.equal (told [ "Still rain.", []; "Mirelle Voss looks up.", [] ]) [ 11, "here" ] "met when told"
              Expect.isEmpty (told [ "They go.", [ away ]; "The letter names Mirelle Voss.", [] ]) "only heard of"
              // A page may show her without her name; the story's own view hides whom no page has named.
              Expect.equal (told [ "A hooded woman nods.", [] ]) [ 9, "here" ] "shown and never named"
          }

          test "a danger that the plan turns on the heroes is hostile here from the page that can warn of it" {
              let made = CharacterCreated(stranger "mirelle-voss" "Mirelle Voss" landing [])

              let shown pages =
                  let story = withPages (List.map fst pages)
                  let before = fixture.Pages.Length

                  { story with
                      Pages =
                          story.Pages
                          |> List.mapi (fun index page ->
                              if index < before then
                                  page
                              else
                                  { page with
                                      Narration = "Mirelle Voss looks up."
                                      Arced = snd pages[index - before] }) }
                  |> people
                  |> named "Mirelle Voss"

              let told = [ made ], Some [ AttitudeChanged(CharacterId "mirelle-voss", Hostile) ]
              let first = shown [ told ]
              Expect.equal first.Attitude "indifferent" "no page has told it"
              Expect.isFalse (first.Notes |> List.exists (fun note -> note.Text.Contains "hostile")) "nor does a note"
              let next = shown [ told; [], None ]
              Expect.equal next.Attitude "hostile" "the page after may warn"
              Expect.contains (next.Notes |> List.map (fun note -> note.Page, note.Text)) (10, "Turned hostile") "then"
          }

          test "somebody who comes to the party, which then walks on, has not fled (#582)" {
              let come = [ CharacterMoved(CharacterId "gull", landing); PartyMoved(cliffFoot, fixture.World.Party) ]

              let story = withPages [ [ CharacterCreated(stranger "gull" "Gull" (LocationId "far-off") []) ]; come ]

              let gull = people story |> List.find (fun person -> person.Id = "gull")
              Expect.equal gull.Fate "parted" "the party left him"
              Expect.isFalse (gull.Notes |> List.exists (fun note -> note.Text = "Left the party's sight")) "not he"
          } ]
