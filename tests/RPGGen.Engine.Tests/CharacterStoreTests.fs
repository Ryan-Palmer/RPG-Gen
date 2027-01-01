/// The character library's files (#330): kept, changed, copied, deleted, and never lost to a bad one.
module RPGGen.Engine.Tests.CharacterStoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine

let private tamsin: LibraryCharacter =
    { Hero =
        { Name = "Tamsin Reed"
          Pronouns = Some Pronouns.She
          Concept = "a ferrywoman who lost her boat in a wager"
          Looks = "a broad woman in her fifties, grey plait, oilskin coat"
          Class = "fighter"
          Array = (Creation.suggested "fighter").Value
          Plus2 = Strength
          Plus1 = Constitution
          Skills = [ Athletics; Perception ]
          Expertise = [] }
      Talk = Some "Calls everyone 'passenger'."
      Voice = None
      Meet = None
      Portrait = None
      From = None }

/// The smallest file that counts as a whole PNG: its start and its end, with `mark` between.
let private png (mark: byte) =
    [| 0x89uy
       0x50uy
       0x4Euy
       0x47uy
       0x0Duy
       0x0Auy
       0x1Auy
       0x0Auy
       mark
       0uy
       0uy
       0uy
       0uy
       0x49uy
       0x45uy
       0x4Euy
       0x44uy
       0xAEuy
       0x42uy
       0x60uy
       0x82uy |]

let private within (work: string -> CharacterStore.LibraryRoot -> Store.StoriesRoot -> unit) =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-characters-{Guid.NewGuid():N}")

    try
        let library = Path.Combine(folder, "characters")
        work library (CharacterStore.LibraryRoot library) (Store.StoriesRoot(Path.Combine(folder, "stories")))
    finally
        if Directory.Exists folder then
            Directory.Delete(folder, true)

let private ids root = CharacterStore.list root |> fst |> List.map _.Id

let private header (id: string) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = "Mill Ford"
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// A story of Samples.compass's world with `party`, its folder made: the story and its opening's events.
let private begun stories (id: string) (style: string) (party: Setup.PcSpec list) : Store.Story * Event list =
    let events =
        Expect.wantOk
            (Setup.opening
                { Samples.compass with
                    Bible =
                        { Samples.compass.Bible with
                            ArtStyle = style }
                    Party = party })
            "an opening"

    Expect.isOk (Store.create stories (header id)) "created"

    let blank =
        """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Events":[],"Beat":"","Summary":"","Narration":"","Timings":{}}"""
        |> Json.deserialize<Page>

    let page =
        { Expect.wantOk blank "a page" with
            Events = events }

    { Header = header id; Pages = [ page ] }, events

[<Tests>]
let tests =
    testList
        "the character library's files"
        [ test "a character is kept, changed, copied and deleted" {
              within (fun folder root _ ->
                  Expect.isEmpty (ids root) "no folder yet"
                  let id = Expect.wantOk (CharacterStore.create root tamsin) "kept"
                  Expect.equal id "tamsin-reed" "named for them"
                  Expect.equal (CharacterStore.load root id) (Ok { Id = id; Character = tamsin }) "as they were made"

                  let changed =
                      { tamsin with
                          Hero =
                              { tamsin.Hero with
                                  Concept = "a ferrywoman with a new boat" } }

                  Expect.isOk (CharacterStore.save root id changed) "changed"
                  Expect.equal (CharacterStore.load root id) (Ok { Id = id; Character = changed }) "as changed"

                  Expect.equal (CharacterStore.create root tamsin) (Ok "tamsin-reed-2") "never over another"
                  let copy = Expect.wantOk (CharacterStore.copy root id) "copied"

                  Expect.equal
                      (CharacterStore.load root copy |> Result.map _.Character.Hero.Name)
                      (Ok "Tamsin Reed (copy)")
                      "named as a copy"

                  Expect.isOk (CharacterStore.delete root id) "deleted"
                  Expect.equal (ids root) [ "tamsin-reed-2"; "tamsin-reed-copy" ] "the others stay"
                  Expect.isError (CharacterStore.save root id tamsin) "gone: not made again by a change"
                  Expect.isError (CharacterStore.load root "../characters/tamsin-reed-2") "an id is never a path"

                  Expect.stringContains
                      (File.ReadAllText(Path.Combine(folder, copy + ".json")))
                      "'passenger'"
                      "readable")
          }

          test "a card that says how they sound gives its name a voice, and goes with it (#654)" {
              within (fun folder root stories ->
                  let voiced words = { tamsin with Voice = words }
                  let id = Expect.wantOk (CharacterStore.create root (voiced None)) "kept"
                  let story, _ = begun stories "voices" "woodcut" Samples.compass.Party
                  let hero = story.World.Characters[story.World.Party.Head]

                  let sitter =
                      { hero with
                          Name = tamsin.Hero.Name.ToUpperInvariant() }

                  Expect.isNone (CharacterStore.voice root sitter) "no words, no voice"
                  Expect.wantOk (CharacterStore.save root id (voiced (Some "droll"))) "changed"
                  let path, description = Expect.wantSome (CharacterStore.voice root sitter) "a voice"
                  Expect.stringEnds (Option.defaultValue "" description) "droll" "from the words"
                  Expect.isNone (CharacterStore.voice root { sitter with Name = "Somebody Else" }) "nobody else's"
                  Expect.wantOk (CharacterStore.save root id (voiced (Some "gruff"))) "changed again"

                  Expect.notEqual
                      (CharacterStore.voice root sitter |> Option.map fst)
                      (Some path)
                      "other words, another voice"

                  File.WriteAllText(path, "a clip")
                  Expect.wantOk (CharacterStore.delete root id) "deleted"
                  Expect.isFalse (File.Exists path) "the voice goes too")
          }

          test "a voice that a reader chose comes first, with or without words, and goes with the card (#656)" {
              within (fun folder root stories ->
                  let voiced words = { tamsin with Voice = words }
                  let id = Expect.wantOk (CharacterStore.create root (voiced (Some "droll"))) "kept"
                  let story, _ = begun stories "voices" "woodcut" Samples.compass.Party

                  let sitter =
                      { story.World.Characters[story.World.Party.Head] with
                          Name = tamsin.Hero.Name }

                  let take (text: string) =
                      let path = Path.Combine(folder, "take.tmp")
                      File.WriteAllText(path, text)
                      path

                  let heard () =
                      CharacterStore.voice root sitter
                      |> Option.map (fun (path, description) -> Path.GetFileName path |> string, description.IsSome)

                  let keep isRecorded text =
                      Expect.wantOk (CharacterStore.keepVoice root id isRecorded (take text)) "kept"

                  let there (name: string) = File.Exists(Path.Combine(folder, name))
                  let made, recorded = $"{id}.voice-kept.wav", $"{id}.voice-recorded.wav"

                  keep false "made"
                  Expect.equal (heard ()) (Some(made, false)) "the made take, never made again"
                  keep true "recorded"
                  Expect.equal (heard ()) (Some(recorded, false)) "the recording"
                  Expect.isFalse (there made) "one at a time"

                  Expect.wantOk (CharacterStore.save root id (voiced None)) "no words"
                  Expect.equal (heard ()) (Some(recorded, false)) "a recording stays without words"

                  keep false "made"
                  Expect.isFalse (there recorded) "the other goes"
                  Expect.equal (heard ()) (Some(made, false)) "without words too"
                  Expect.wantOk (CharacterStore.save root id (voiced None)) "the same words"
                  Expect.isTrue (there made) "kept"
                  Expect.wantOk (CharacterStore.save root id (voiced (Some "gruff"))) "other words"
                  Expect.isTrue (there made) "a made one stays until the reader takes it back"
                  Expect.wantOk (CharacterStore.dropVoice root id) "taken back"

                  keep true "recorded"
                  let second = Expect.wantOk (CharacterStore.copy root id) "copied"
                  Expect.isTrue (there $"{second}.voice-recorded.wav") "the copy has it"
                  Expect.wantOk (CharacterStore.dropVoice root id) "dropped"
                  Expect.isFalse (there recorded) "gone"
                  Expect.equal (heard () |> Option.map snd) (Some true) "the words again"
                  Expect.wantOk (CharacterStore.delete root second) "deleted"
                  Expect.isFalse (there $"{second}.voice-recorded.wav") "with its voice"

                  Expect.isError (CharacterStore.keepVoice root "nobody" true (take "x")) "no such card")
          }

          test "no character takes the id of the voices' route, or a voice left behind" {
              within (fun folder root _ ->
                  Directory.CreateDirectory folder |> ignore
                  File.WriteAllText(Path.Combine(folder, "tamsin-reed.voice-recorded.wav"), "left")
                  Expect.equal (CharacterStore.create root tamsin) (Ok "tamsin-reed-2") "not that one"

                  let voices =
                      { tamsin with
                          Hero = { tamsin.Hero with Name = "Voices" } }

                  Expect.equal (CharacterStore.create root voices) (Ok "voices-2") "nor the route")
          }

          test "a file dropped into the folder appears, whatever its name; a bad one is told and left alone" {
              within (fun folder root _ ->
                  Directory.CreateDirectory folder |> ignore
                  let drop (name: string) (text: string) = File.WriteAllText(Path.Combine(folder, name), text)
                  drop "The Ferrywoman.json" (Json.serialize tamsin)
                  drop "broken.json" "{ \"Hero\": "
                  drop "empty.json" ""
                  drop "null.json" "null"
                  drop "older.json" """{ "Hero": { "Name": "Odo" } }"""

                  drop "nameless.json" ((Json.serialize tamsin).Replace("\"Name\":\"Tamsin Reed\"", "\"Name\":null"))

                  drop "notes.txt" "not a character"

                  let kept, unread = CharacterStore.list root
                  Expect.equal (kept |> List.map _.Id) [ "The Ferrywoman" ] "the good one"

                  Expect.equal
                      (unread |> List.map _.File |> List.sort)
                      [ "broken.json"; "empty.json"; "nameless.json"; "null.json"; "older.json" ]
                      "the bad ones"

                  Expect.isTrue (unread |> List.forall (fun file -> file.Reason <> "")) "each with a reason"

                  // Edit would have made this one a Barbarian.
                  let cased = (Json.serialize tamsin).Replace("\"fighter\"", "\" Fighter\"")
                  drop "by hand.json" cased
                  let byHand = Expect.wantOk (CharacterStore.load root "by hand") "read"
                  Expect.isEmpty (faults byHand.Character) "a class by its name is the class"

                  Expect.equal
                      (File.ReadAllText(Path.Combine(folder, "by hand.json")))
                      cased
                      "the file is left as it is"

                  File.Delete(Path.Combine(folder, "by hand.json"))
                  Expect.equal (Directory.GetFiles folder).Length 7 "nothing is deleted")
          }

          test "a hero kept from a story begins another with the same sheet, look and portrait" {
              within (fun folder root stories ->
                  let story, _ = begun stories "first" "woodcut" Samples.compass.Party
                  let who = story.World.Party.Head
                  let sheet = story.World.Characters[who]
                  let drawn = Path.Combine(Store.folder stories "first", Portraits.original who)
                  Store.writeWhole drawn (png 7uy)

                  let id = Expect.wantOk (CharacterStore.keep root stories story who) "kept"
                  let one = Expect.wantOk (CharacterStore.load root id) "there"
                  Expect.isSome (CharacterStore.portrait root one) "with a portrait"
                  Expect.equal (File.ReadAllBytes(Path.Combine(folder, id + ".png"))) (png 7uy) "the one drawn"

                  let begin' story style (hero: Creation.PcChoice) =
                      let next, setup =
                          begun stories story style [ Expect.wantOk (Creation.pc hero) "the rules take them" ]

                      CharacterStore.carryPortraits (Log.text >> failwith) root stories story setup
                      let id = next.World.Party.Head

                      next.World.Characters[id],
                      File.Exists(Path.Combine(Store.folder stories story, Portraits.original id))

                  let again, pictured = begin' "second" "woodcut" one.Character.Hero

                  Expect.equal
                      (again.Name, again.Concept, again.Visual, again.Class, again.Abilities, again.SkillProficiencies)
                      (sheet.Name, sheet.Concept, sheet.Visual, sheet.Class, sheet.Abilities, sheet.SkillProficiencies)
                      "the same character"

                  Expect.isTrue pictured "and the same face"
                  Expect.isFalse (snd (begin' "third" "watercolour" one.Character.Hero)) "another style is drawn again"

                  let aged =
                      { one.Character.Hero with
                          Looks = "an old woman with white hair" }

                  Expect.isFalse (snd (begin' "fourth" "woodcut" aged)) "another look is drawn again"

                  let other =
                      { one.Character.Hero with
                          Pronouns = Some(if sheet.Pronouns = Some Pronouns.He then Pronouns.She else Pronouns.He) }

                  Expect.isFalse (snd (begin' "fifth" "woodcut" other)) "other pronouns are drawn again (#341)"

                  // The library's own card: no portrait while they look otherwise, and it comes back with the look.
                  let shown () =
                      CharacterStore.load root id |> Result.toOption |> Option.bind (CharacterStore.portrait root)

                  Expect.isOk
                      (CharacterStore.save
                          root
                          id
                          { one.Character with
                              Hero = aged
                              Portrait = None })
                      "changed"

                  Expect.isNone (shown ()) "not their face now"
                  Expect.isOk (CharacterStore.save root id { one.Character with Portrait = None }) "changed back"
                  Expect.isSome (shown ()) "their face again"

                  let copy = Expect.wantOk (CharacterStore.copy root id) "copied"
                  Expect.isTrue (File.Exists(Path.Combine(folder, copy + ".png"))) "a copy has the face too"
                  Expect.isOk (CharacterStore.delete root id) "deleted"
                  Expect.isFalse (File.Exists(Path.Combine(folder, id + ".png"))) "with the portrait")
          }

          test "a companion is kept as the players know them, without what no page told" {
              within (fun _ root stories ->
                  let story, _ = begun stories "first" "woodcut" Samples.compass.Party
                  let hero = story.World.Characters[story.World.Party.Head]

                  let spy =
                      { hero with
                          Id = CharacterId "spy"
                          Name = "The Quiet Rower"
                          Concept = "a spy of the Reed Hand" }

                  let joined =
                      CompanionJoined
                          { spy with
                              Joined = Some story.World.Clock }

                  let pages =
                      story.Pages
                      @ [ { story.Pages.Head with
                              Number = 1
                              Events = [ CharacterCreated { spy with Kind = NonPlayer }; joined ] } ]

                  let id = Expect.wantOk (CharacterStore.keep root stories { story with Pages = pages } spy.Id) "kept"

                  let one = Expect.wantOk (CharacterStore.load root id) "there"
                  Expect.equal one.Character.Hero.Concept PlayersView.joined "not the secret")
          }

          test "a hero kept twice, and the same both times, is in the library once" {
              within (fun folder root stories ->
                  let story, _ = begun stories "first" "woodcut" Samples.compass.Party
                  let who = story.World.Party.Head
                  let keep () = Expect.wantOk (CharacterStore.keep root stories story who) "kept"
                  let id = keep ()
                  Expect.equal (keep ()) id "nothing has changed"

                  let one = Expect.wantOk (CharacterStore.load root id) "there"

                  let talks =
                      { one.Character with
                          Talk = Some "slowly" }

                  Expect.isOk (CharacterStore.save root id talks) "told how they talk"
                  Expect.equal (keep ()) id "that is no other hero"

                  Expect.equal
                      (Expect.wantOk (CharacterStore.load root id) "there").Character.Talk
                      (Some "slowly")
                      "and it stays"

                  Store.writeWhole (Path.Combine(Store.folder stories "first", Portraits.original who)) (png 7uy)
                  let drawn = keep ()
                  Expect.equal drawn id "the face goes to the one who is there"

                  Expect.equal
                      (Expect.wantOk (CharacterStore.load root id) "there").Character.Talk
                      (Some "slowly")
                      "who talks as before"

                  Expect.isTrue (File.Exists(Path.Combine(folder, drawn + ".png"))) "and is kept"
                  Expect.equal (keep ()) drawn "once"

                  let aged =
                      { one.Character.Hero with
                          Looks = "an old woman with white hair" }

                  Expect.isOk (CharacterStore.save root drawn { one.Character with Hero = aged }) "changed there"
                  Expect.notEqual (keep ()) drawn "the one of the library is somebody else now"
                  Expect.hasLength (ids root) 2 "both are there")
          }

          test "a hero made in the library, played and kept is the one of the library, however the form was filled in" {
              within (fun folder root stories ->
                  // Constitution 13 + 1 and Dexterity 14 is also Constitution 14 and Dexterity 13 + 1.
                  let made =
                      { tamsin with
                          Hero =
                              { tamsin.Hero with
                                  Concept = ""
                                  Skills = List.rev tamsin.Hero.Skills } }

                  let id = Expect.wantOk (CharacterStore.create root made) "made"
                  let spec = Expect.wantOk (Creation.pc made.Hero) "the rules take them"
                  let story, _ = begun stories "first" "woodcut" [ spec ]
                  let who = story.World.Party.Head
                  Store.writeWhole (Path.Combine(Store.folder stories "first", Portraits.original who)) (png 7uy)
                  Expect.equal (CharacterStore.keep root stories story who) (Ok id) "the same"

                  Expect.isSome
                      (CharacterStore.load root id |> Result.toOption |> Option.bind (CharacterStore.portrait root))
                      "with a face"

                  // A picture that is there already is the player's.
                  let id =
                      Expect.wantOk
                          (CharacterStore.create
                              root
                              { made with
                                  Hero = { made.Hero with Concept = "another" } })
                          "made"

                  File.WriteAllText(Path.Combine(folder, id + ".png"), "mine")
                  let spec = { spec with Concept = "another" }
                  let story, _ = begun stories "second" "woodcut" [ spec ]
                  Store.writeWhole (Path.Combine(Store.folder stories "second", Portraits.original who)) (png 7uy)
                  Expect.notEqual (CharacterStore.keep root stories story who) (Ok id) "so it is another file"
                  Expect.equal (File.ReadAllText(Path.Combine(folder, id + ".png"))) "mine" "and theirs is as it was")
          }

          test "a save from the form keeps where somebody is from (#640)" {
              within (fun folder root _ ->
                  let from: Origin =
                      { Home = "The Mill, The Vale"
                        Work = Some "miller"
                        Died = Some 90 }

                  Directory.CreateDirectory folder |> ignore

                  File.WriteAllText(
                      Path.Combine(folder, "ferry.json"),
                      Json.serialize { tamsin with From = Some from }
                  )

                  let one = Expect.wantOk (CharacterStore.load root "ferry") "read"
                  Expect.equal one.Character.From (Some from) "from the file"
                  // As the form sends them: with no word of where they are from.
                  Expect.isOk (CharacterStore.save root "ferry" { tamsin with Talk = None }) "saved"
                  let again = Expect.wantOk (CharacterStore.load root "ferry") "there"
                  Expect.equal (again.Character.Talk, again.Character.From) (None, Some from) "kept")
          }

          test "somebody of a land's people has their portrait as a page makes them (#640)" {
              within (fun folder root stories ->
                  let drawn =
                      { tamsin with
                          Portrait =
                              Some
                                  { Look = tamsin.Hero.Looks
                                    Pronouns = tamsin.Hero.Pronouns
                                    ArtStyle = "woodcut" } }

                  Directory.CreateDirectory folder |> ignore
                  File.WriteAllText(Path.Combine(folder, "ferry.json"), Json.serialize drawn)
                  Store.writeWhole (Path.Combine(folder, "ferry.png")) (png 7uy)
                  let story, _ = begun stories "first" "woodcut" Samples.compass.Party
                  let card = CharacterLibrary.asGiven drawn

                  let made =
                      { story.World.Characters[story.World.Party.Head] with
                          Id = CharacterId "tamsin-reed"
                          Name = card.Name
                          Pronouns = card.Pronouns
                          Visual = tamsin.Hero.Looks }

                  let face = Path.Combine(Store.folder stories "first", Portraits.original made.Id)
                  let opening = List.head story.Pages

                  let page events =
                      { opening with
                          Number = 1
                          Events = events }

                  let carry events =
                      CharacterStore.carryToMade (Log.text >> failwith) root stories "first" [ opening; page events ]

                  carry [ CharacterCreated made ]
                  Expect.isFalse (File.Exists face) "nobody of the land's people"
                  carry [ PeopleKept [ card ]; CharacterCreated made ]
                  Expect.isTrue (File.Exists face) "their face")
          }

          test "someone picked for a new story's arc has their portrait waiting there" {
              within (fun folder root stories ->
                  let look = tamsin.Hero.Looks.Trim()

                  let drawn =
                      { tamsin with
                          Portrait =
                              Some
                                  { Look = look
                                    Pronouns = tamsin.Hero.Pronouns
                                    ArtStyle = "woodcut" } }

                  Directory.CreateDirectory folder |> ignore
                  File.WriteAllText(Path.Combine(folder, "ferry.json"), Json.serialize drawn)
                  Store.writeWhole (Path.Combine(folder, "ferry.png")) (png 7uy)
                  let given = Expect.wantOk (CharacterLibrary.people [] [] [ drawn ]) "given"
                  let story, setup = begun stories "first" "woodcut" Samples.compass.Party

                  CharacterStore.carryPortraits
                      (Log.text >> failwith)
                      root
                      stories
                      "first"
                      (setup @ [ PeopleGiven given ])

                  Expect.equal
                      (File.ReadAllBytes(Path.Combine(Store.folder stories "first", "portraits", "tamsin-reed.png")))
                      (png 7uy)
                      "under the id the arc will give them"

                  let kept =
                      [ { story.Pages.Head with
                            Events = setup @ [ PeopleGiven given ] } ]

                  Expect.isEmpty
                      (Illustrate.stale (Store.folder stories "first") kept)
                      "a tear-out leaves it, though they are not in the story yet"

                  Expect.isTrue ((Portraits.allPaths kept).Contains "portraits/tamsin-reed.png") "and a fork takes it")
          }

          test "whoever has no portrait of their look is given one, and a new story of that style carries it (#634)" {
              within (fun folder root stories ->
                  let write (name: string) (text: string) = File.WriteAllText(Path.Combine(folder, name), text)
                  let text (name: string) = File.ReadAllText(Path.Combine(folder, name))

                  let sitters () =
                      CharacterStore.faceless root (fun _ -> false)
                      |> List.choose (fun one -> CharacterStore.sitter one |> Option.map (fun _ -> one.Id))

                  let likeness =
                      { Look = tamsin.Hero.Looks
                        Pronouns = tamsin.Hero.Pronouns
                        ArtStyle = "woodcut" }

                  Directory.CreateDirectory folder |> ignore
                  let plain = (Json.serialize tamsin).TrimEnd '}'
                  // A hand's own: a comment, a field of theirs and a comma too many.
                  write "byhand.json" (plain + ", // my own\n \"Notes\": \"ask about the boat\",\n}")
                  write "broken.json" "{"

                  write
                      "faulty.json"
                      (Json.serialize
                          { tamsin with
                              Hero = { tamsin.Hero with Skills = [] } })

                  write "ownpicture.json" (Json.serialize tamsin)
                  Store.writeWhole (Path.Combine(folder, "ownpicture.png")) (png 1uy)
                  Expect.equal (sitters ()) [ "byhand" ] "one is to be painted"
                  let character = CharacterStore.faceless root (fun _ -> false) |> List.pick CharacterStore.sitter
                  Expect.equal (Portraits.looks character) tamsin.Hero.Looks "by their own look"

                  let painted = Path.Combine(stories |> (fun (Store.StoriesRoot path) -> path), "painted.png")
                  Store.writeWhole painted (png 9uy)
                  let give = CharacterStore.giveFace root "byhand" likeness
                  let before = text "byhand.json"

                  Expect.isError
                      (CharacterStore.giveFace root "byhand" { likeness with Look = "a tall man" } painted)
                      "changed while it was painted"

                  Expect.equal (text "byhand.json") before "and nothing is written"
                  Expect.isOk (give painted) "given"
                  Expect.isEmpty (sitters ()) "everybody has one"

                  for words in [ "// my own"; "\"Notes\": \"ask about the boat\"" ] do
                      Expect.stringContains (text "byhand.json") words "the rest of the file stands"

                  let hero = (Expect.wantOk (CharacterStore.load root "byhand") "loads").Character.Hero
                  let spec = Expect.wantOk (Creation.pc hero) "a hero"
                  let _, setup = begun stories "first" "woodcut" [ spec ]
                  CharacterStore.carryPortraits (Log.text >> failwith) root stories "first" setup

                  Expect.equal
                      (File.ReadAllBytes(Path.Combine(Store.folder stories "first", "portraits", "tamsin-reed.png")))
                      (png 9uy)
                      "carried"

                  // A look that is changed in the form wants a new one, whose record takes the old one's place.
                  let changed =
                      { tamsin with
                          Hero =
                              { tamsin.Hero with
                                  Looks = "a broad woman with short hair" } }

                  Expect.isOk (CharacterStore.save root "byhand" changed) "changed"
                  Expect.equal (sitters ()) [ "byhand" ] "again"

                  let likeness =
                      { likeness with
                          Look = changed.Hero.Looks }

                  Expect.isOk (CharacterStore.giveFace root "byhand" likeness painted) "given"

                  Expect.equal
                      (Expect.wantOk (CharacterStore.load root "byhand") "loads").Character.Portrait
                      (Some likeness)
                      "the new record"

                  Expect.equal ((text "byhand.json").Split("\"Portrait\"").Length) 2 "once"
                  Expect.isOk (CharacterStore.delete root "byhand") "gone"
                  Expect.isError (CharacterStore.giveFace root "byhand" likeness painted) "nobody's"
                  Expect.isFalse (File.Exists(Path.Combine(folder, "byhand.png"))) "no picture is left")
          }

          test "a picture dropped in is never written over, and a failed write leaves nothing" {
              within (fun folder root _ ->
                  let id = Expect.wantOk (CharacterStore.create root tamsin) "kept"
                  let file (name: string) = Path.Combine(folder, name)
                  File.WriteAllBytes(file (id + ".png"), png 1uy)
                  File.WriteAllBytes(file "tamsin-reed-copy.png", png 2uy)
                  Expect.equal (CharacterStore.copy root id) (Ok "tamsin-reed-copy-2") "the name is taken"
                  Expect.equal (File.ReadAllBytes(file "tamsin-reed-copy.png")) (png 2uy) "the reader's picture"

                  // A folder in the way of the picture's part file: the picture cannot be written.
                  Directory.CreateDirectory(file "tamsin-reed-copy-3.png.part") |> ignore
                  Expect.isError (CharacterStore.copy root id) "told"
                  Expect.equal (ids root |> List.sort) [ "tamsin-reed"; "tamsin-reed-copy-2" ] "and nobody half made")
          }

          test "only someone in the party is kept" {
              within (fun _ root stories ->
                  let story, _ = begun stories "first" "woodcut" Samples.compass.Party
                  Expect.isError (CharacterStore.keep root stories story (CharacterId "nobody")) "nobody")
          }

          test "a file keeps pronouns when made, changed, copied and kept from a story; one without them still opens" {
              within (fun folder root stories ->
                  let saidOf id = (Expect.wantOk (CharacterStore.load root id) "reads").Character.Hero.Pronouns

                  let withPronouns pronouns =
                      { tamsin with
                          Hero = { tamsin.Hero with Pronouns = pronouns } }

                  for pronouns in [ Pronouns.She; Pronouns.He; Pronouns.They ] do
                      let said = Some pronouns
                      let id = Expect.wantOk (CharacterStore.create root (withPronouns said)) "made"
                      Expect.equal (saidOf id) said "made"
                      Expect.equal (saidOf (Expect.wantOk (CharacterStore.copy root id) "copied")) said "copied"
                      Expect.isOk (CharacterStore.save root id (withPronouns (Some Pronouns.It))) "changed"
                      Expect.equal (saidOf id) (Some Pronouns.It) "changed"

                      let story, _ =
                          begun
                              stories
                              $"tale-{Pronouns.subject pronouns}"
                              "woodcut"
                              [ { Samples.compass.Party.Head with
                                    Pronouns = said } ]

                      let id = Expect.wantOk (CharacterStore.keep root stories story story.World.Party.Head) "kept"
                      Expect.equal (saidOf id) said "kept from a story"

                  let older = (Json.serialize tamsin).Replace("\"Pronouns\":\"She\",", "")
                  Expect.isFalse (older.Contains "Pronouns") "a file from before"
                  File.WriteAllText(Path.Combine(folder, "older.json"), older)
                  Expect.isNone (saidOf "older") "opens, and says none"
                  Expect.isEmpty (snd (CharacterStore.list root)) "no bad file")
          } ]
