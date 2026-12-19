/// The revealed look (#243, docs/design/revealed-look.md): what the DM's arc made and still wears its plain look, what
/// the look writer may read, the secret-word guard, and the event that writes the look, on the fixture story with an
/// arc-made person, place and thing.
module RPGGen.Core.Tests.RevealedLookTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private role = "a corrupt customs official who sells smuggled salt"

/// The fixture story, then a page whose plot step made for the arc a person, a place and a thing with their plain looks
/// (ArcStep's creation), the person's Concept the secret role.
let private made () =
    let _, arced =
        apply
            world
            [ CreateCharacter
                  { Name = "Wenna Saltgrave"
                    Concept = role
                    Visual = PlayersView.publicLook
                    Description = PlayersView.publicLook
                    StatBlock = None
                    Attitude = Indifferent
                    Place = Place "here"
                    Carrying = [] }
              CreateLocation
                  { Name = "Gull Tower"
                    Description = "Gull Tower"
                    Visual = "Gull Tower"
                    ConnectTo = Some(Place "here")
                    WayThere = "the way to Gull Tower"
                    WayBack = "the way back"
                    PartyEntersNow = false }
              CreateItem
                  { Name = "Brass Seal"
                    Description = "Brass Seal"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    ValueCp = None
                    Destination = Destination "here"
                    Quantity = 1 } ]

    let opening =
        { blank with
            Events = setupEvents
            Narration = "The tide is out." }

    let plotted =
        { blank with
            Number = 1
            Narration = "The party waits."
            Arced = Some arced }

    [ opening; plotted ]

let private ids (world: World) =
    let wenna = world.Characters.Values |> Seq.find (fun character -> character.Name = "Wenna Saltgrave")
    let tower = world.Locations.Values |> Seq.find (fun location -> location.Name = "Gull Tower")
    let seal = world.Items.Values |> Seq.find (fun item -> item.Name = "Brass Seal")
    wenna.Id, tower.Id, seal.Id

let private find (world: World) =
    let wenna, tower, seal = ids world
    EntityRef.Character wenna, EntityRef.Location tower, EntityRef.Item seal

let private written pages world entity look =
    let event = Expect.wantOk (PlayersView.lookWritten pages world entity look) "written"
    Evolve.fold world [ event ]

[<Tests>]
let tests =
    testList
        "revealed look"
        [ test "what the arc made still wears its plain look; what the players know is first" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wenna, tower, seal = find world
              Expect.equal (PlayersView.plain pages world) [ wenna; tower; seal ] "all three, in the order made"

              let named =
                  pages
                  @ [ { blank with
                          Number = 2
                          Narration = "A brass seal glints. The Brass Seal is cold." } ]

              Expect.equal (PlayersView.plain named world) [ seal; wenna; tower ] "the named seal first"

              let tam = EntityRef.Character(CharacterId "old-tam")
              Expect.isFalse (PlayersView.plain pages world |> List.contains tam) "never what the arc did not make"
          }

          test "a look written is no longer plain, and the most one step writes is capped" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wenna, _, _ = find world
              let after = written pages world wenna "a thin woman in a grey coat"
              Expect.isFalse (PlayersView.plain pages after |> List.contains wenna) "Wenna has her look"
              Expect.equal PlayersView.looksPerStep 4 "four a step"
          }

          test "the writer reads the kind, the name and the words of the newest pages that named it, never the role" {
              let pages =
                  made ()
                  @ [ { blank with
                          Number = 2
                          Narration = "Wenna Saltgrave, tall and stooped, counts coins." }
                      { blank with
                          Number = 3
                          Narration = "Rain."
                          Summary = "Wenna frowns at the ledger." }
                      { blank with
                          Number = 4
                          Narration = "Wenna waves them on, her grey coat flapping." } ]

              let world = Evolve.ofPages pages
              let wenna, tower, _ = find world
              let ask = Expect.wantSome (PlayersView.lookAsk pages world wenna) "asked"
              Expect.equal ask.Kind "person" "a person"
              Expect.equal ask.Name "Wenna Saltgrave" "her name"

              Expect.equal
                  ask.Words
                  [ "Wenna frowns at the ledger."; "Wenna waves them on, her grey coat flapping." ]
                  "the newest two pages that name her, each page's words that do"

              Expect.isFalse (ask.Words |> List.exists (fun words -> words.Contains "customs")) "no role"

              let towerAsk = Expect.wantSome (PlayersView.lookAsk pages world tower) "asked"
              Expect.equal (towerAsk.Kind, towerAsk.Words) ("place", []) "no page names the tower"
          }

          test "the guard: a look may not use the secret role's words, unless the players have read them" {
              Expect.equal
                  (PlayersView.leaks [ role ] [ "Wenna Saltgrave" ] "a thin woman in a customs officer's coat")
                  [ "customs" ]
                  "customs is the role's"

              Expect.equal
                  (PlayersView.leaks
                      [ role ]
                      [ "Wenna Saltgrave"; "The customs clerk counts coins." ]
                      "a thin woman in a customs coat")
                  []
                  "a page said customs: it is the players' now"

              Expect.equal
                  (PlayersView.leaks [ role ] [ "Wenna Saltgrave" ] "one of the officials, corrupted by the sea air")
                  [ "corrupt"; "official" ]
                  "a word that begins with the role's word"

              Expect.equal
                  (PlayersView.leaks [ role ] [ "Wenna Saltgrave" ] "she carries a sack of salt")
                  []
                  "short words are free"
          }

          test "a person's sex and people are told to the writer and never refused: the portrait reads them anyway" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wennaId, _, _ = ids world
              let wenna = EntityRef.Character wennaId

              let smith =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.add
                              wennaId
                              { world.Characters[wennaId] with
                                  Concept = "a dwarf woman who forges seals for smugglers" } }

              let ask = Expect.wantSome (PlayersView.lookAsk pages smith wenna) "asked"
              Expect.equal ask.Plainly [ "woman"; "dwarf" ] "her sex, then her people"

              Expect.isOk
                  (PlayersView.lookWritten pages smith wenna "a stocky dwarf woman, soot on her leather apron")
                  "a look that agrees with the role is kept"

              Expect.isError
                  (PlayersView.lookWritten pages smith wenna "a dwarf woman who smells of the smugglers' cove")
                  "the rest of the role is still refused"

              let _, tower, _ = find world
              let towerAsk = Expect.wantSome (PlayersView.lookAsk pages world tower) "asked"
              Expect.isEmpty towerAsk.Plainly "a place has none"

              Expect.isEmpty
                  (Expect.wantSome (PlayersView.lookAsk pages world wenna) "asked").Plainly
                  "nor a role without"
          }

          test "the event: a person's look and description, a place's too, a thing's description" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wenna, tower, seal = find world
              let look = "a thin woman in a grey coat"
              let after = written pages world wenna look
              let wennaId, towerId, sealId = ids world
              Expect.equal after.Characters[wennaId].Visual look "the look draws her"
              Expect.equal after.Characters[wennaId].Description look "and describes her"
              Expect.equal after.Characters[wennaId].Concept role "the role stays on the DM's side"

              let towered = written pages world tower "a leaning stone tower white with gulls"
              Expect.equal towered.Locations[towerId].Visual "a leaning stone tower white with gulls" "the place's look"

              Expect.equal
                  towered.Locations[towerId].Description
                  "a leaning stone tower white with gulls"
                  "and description"

              let stamped = written pages world seal "a heavy brass seal worn smooth"
              Expect.equal stamped.Items[sealId].Description "a heavy brass seal worn smooth" "the thing's description"
          }

          test "a description a page wrote since stays; only the look changes" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wenna, _, _ = find world
              let wennaId, towerId, sealId = ids world
              let torn = Evolve.fold world [ DescriptionUpdated(wenna, "her sleeve is torn") ]
              let after = written pages torn wenna "a thin woman in a grey coat"
              Expect.equal after.Characters[wennaId].Visual "a thin woman in a grey coat" "the look"
              Expect.equal after.Characters[wennaId].Description "her sleeve is torn" "the page's description stays"
          }

          test "refused: a blank look, one already written, one with the role's words, a quest" {
              let pages = made ()
              let world = Evolve.ofPages pages
              let wenna, _, _ = find world
              Expect.isError (PlayersView.lookWritten pages world wenna "  ") "blank"
              let after = written pages world wenna "a thin woman in a grey coat"
              Expect.isError (PlayersView.lookWritten pages after wenna "a tall woman") "written once"

              let leaked = PlayersView.lookWritten pages world wenna "a corrupt official in a salt-stained coat"

              match leaked with
              | Error problem -> Expect.stringContains problem "corrupt" "names the word"
              | Ok _ -> failtest "the role's words were kept"

              Expect.isError (PlayersView.lookWritten pages world (EntityRef.Quest(QuestId "q")) "a look") "a quest"
          } ]
