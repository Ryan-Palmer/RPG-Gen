/// The revealed look (#243, docs/design/revealed-look.md): what the DM's arc made, a page has named and still wears its
/// plain look, what the look writer may read, the secret-word guard (through `lookWritten`), refusals and Core's own
/// look, and the event, on the fixture story with an arc-made person, place and thing.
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

let private role = "a goblin spy posing as a halfling pedlar, who smuggled salt past the lighthouse"

let private person name concept =
    CreateCharacter
        { Name = name
          Concept = concept
          Visual = PlayersView.publicLook
          Description = PlayersView.publicLook
          StatBlock = None
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

/// The fixture story, then a page whose plot step made for the arc a person, a place and a thing with their plain looks
/// (ArcStep's creation), the person's Concept the secret role, and `extra` more.
let private madeWith (extra: Op list) =
    let _, arced =
        apply
            world
            ([ person "Wenna Saltgrave" role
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
             @ extra)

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

let private made () = madeWith []

/// `pages` with one more page whose narration is `narration` (and whose plot step's events are `arced`).
let private thenPage (pages: Page list) narration arced =
    pages
    @ [ { blank with
            Number = pages.Length
            Narration = narration
            Arced = (if List.isEmpty arced then None else Some arced) } ]

let private named () =
    thenPage (made ()) "Wenna Saltgrave, small and sharp-eyed, points at Gull Tower and the Brass Seal." []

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

/// The guard's answer for Wenna's look `look`: Ok, or the words it refused.
let private guard look =
    let pages = named ()
    let world = Evolve.ofPages pages
    let wenna, _, _ = find world
    PlayersView.lookWritten pages world wenna look

let private refusedFor look =
    match guard look with
    | Error problem -> problem
    | Ok _ -> failtest $"'{look}' was kept"

[<Tests>]
let tests =
    testList
        "revealed look"
        [ test "only what a page has named gets a look; what the players know waits for nothing else" {
              let pages = made ()
              let world = Evolve.ofPages pages
              Expect.isEmpty (PlayersView.plain pages world) "nothing named, nothing written blind"
              let pages = named ()
              let wenna, tower, seal = find world
              Expect.equal (PlayersView.plain pages world) [ wenna; tower; seal ] "all three named, in the order made"

              let sealOnly = thenPage (made ()) "A brass seal glints. The Brass Seal is cold." []
              Expect.equal (PlayersView.plain sealOnly world) [ seal ] "only the named seal"

              let tam = EntityRef.Character(CharacterId "old-tam")
              Expect.isFalse (PlayersView.plain pages world |> List.contains tam) "never what the arc did not make"
          }

          test "the dead and the destroyed are left out" {
              let pages = named ()
              let world = Evolve.ofPages pages
              let wennaId, _, sealId = ids world
              let after = Evolve.fold world [ LifeChanged(wennaId, Dead); ItemDestroyed(sealId, "melted") ]
              let _, tower, _ = find world
              Expect.equal (PlayersView.plain pages after) [ tower ] "only the tower"
          }

          test "a look written is no longer plain" {
              let pages = named ()
              let world = Evolve.ofPages pages
              let wenna, _, _ = find world
              let after = written pages world wenna "a small woman in a patched coat"
              Expect.isFalse (PlayersView.plain pages after |> List.contains wenna) "Wenna has her look"
          }

          test "refusals send it to the back; more than four stuck never starve the rest; after three Core builds it" {
              let extra = [ for name in [ "Ada Moor"; "Bel Moor"; "Cal Moor" ] -> person name "a fisher" ]
              let pages = madeWith extra
              let world = Evolve.ofPages pages
              let wenna, tower, seal = find world

              let id name =
                  let found = world.Characters.Values |> Seq.find (fun character -> character.Name = name)
                  EntityRef.Character found.Id

              let ada, bel, cal = id "Ada Moor", id "Bel Moor", id "Cal Moor"

              let named =
                  thenPage
                      pages
                      "Wenna Saltgrave stands by Gull Tower with the Brass Seal. Ada Moor, Bel Moor and Cal Moor mend nets."
                      []

              let asked pages =
                  PlayersView.lookJobs pages world
                  |> List.choose (fun job ->
                      match job with
                      | PlayersView.Ask(entity, _) -> Some entity
                      | _ -> None)

              Expect.equal (asked named) [ wenna; tower; seal; ada ] "four asked, in the order made"

              let refuse entities = entities |> List.map (fun entity -> LookRefused(entity, "away"))
              let stuck = thenPage named "Rain." (refuse [ wenna; tower; seal; ada ])
              Expect.equal (asked stuck) [ bel; cal; wenna; tower ] "the never-refused first"

              let thrice = thenPage (thenPage stuck "Rain." (refuse [ wenna ])) "Rain." (refuse [ wenna ])
              let jobs = PlayersView.lookJobs thrice world

              let built =
                  jobs
                  |> List.tryPick (fun job ->
                      match job with
                      | PlayersView.Built(LookWritten(target, visual, _)) when target = wenna -> Some visual
                      | _ -> None)

              Expect.equal
                  built
                  (Some "Wenna Saltgrave stands by Gull Tower with the Brass Seal.")
                  "after three refusals: the newest sentence that names her, which the players read"

              Expect.isFalse
                  (jobs
                   |> List.exists (fun job ->
                       match job with
                       | PlayersView.Ask(target, _) -> target = wenna
                       | _ -> false))
                  "and the writer is not asked again"
          }

          test "the writer reads the kind, the name and the words of the newest pages that named it, never the role" {
              let pages =
                  [ "Wenna Saltgrave, tall and stooped, counts coins."; "Rain." ]
                  |> List.fold (fun pages narration -> thenPage pages narration []) (made ())
                  |> fun pages ->
                      pages
                      @ [ { blank with
                              Number = pages.Length
                              Narration = "Rain."
                              Summary = "Wenna frowns at the ledger." } ]
                  |> fun pages -> thenPage pages "Wenna waves them on, her grey coat flapping." []

              let world = Evolve.ofPages pages
              let wenna, tower, _ = find world
              let ask = Expect.wantSome (PlayersView.lookAsk pages world wenna) "asked"
              Expect.equal (ask.Kind, ask.Name) (CastPerson, "Wenna Saltgrave") "a person, by name"

              Expect.equal
                  ask.Words
                  [ "Wenna frowns at the ledger."; "Wenna waves them on, her grey coat flapping." ]
                  "the newest two pages that name her, each page's words that do"

              for secret in [ "goblin"; "spy"; "smuggled"; "lighthouse" ] do
                  Expect.isFalse (ask.Words |> List.exists (fun words -> words.Contains secret)) $"no '{secret}'"

              let towerAsk = Expect.wantSome (PlayersView.lookAsk pages world tower) "asked"
              Expect.equal (towerAsk.Kind, towerAsk.Words) (CastPlace, []) "no page names the tower"
          }

          test "the guard refuses the role's words and their other forms, the disguise's true people included" {
              Expect.stringContains (refusedFor "a goblin in a pedlar's coat") "goblin" "the true people"
              Expect.stringContains (refusedFor "a known smuggler, weathered and wary") "smuggler" "smuggled: one stem"
              Expect.stringContains (refusedFor "she smuggles nothing today") "smuggles" "another form"
              Expect.stringContains (refusedFor "dressed as a pedlar") "pedlar" "pedlar is the role's"
          }

          test "the guard lets through what the players read, common words and words that only begin alike" {
              Expect.isOk (guard "small and sharp-eyed, her coat hanging under their stares") "stopwords and read words"
              Expect.isOk (guard "a small woman with a light step") "light is not lighthouse"
              Expect.isOk (guard "a sharp-eyed woman with salt on her boots") "salt is too short to tell"

              let known = thenPage (named ()) "The halfling pedlar Wenna Saltgrave sets down her pack." []

              let world = Evolve.ofPages known
              let wenna, _, _ = find world

              Expect.isOk
                  (PlayersView.lookWritten known world wenna "a halfling pedlar with a heavy pack")
                  "a page called her a halfling pedlar: the players' words now"
          }

          test "the event: a person's look and description, a place's too, a thing's description" {
              let pages = named ()
              let world = Evolve.ofPages pages
              let wenna, tower, seal = find world
              let wennaId, towerId, sealId = ids world
              let look = "a small woman in a patched coat"
              let after = written pages world wenna look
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
              let pages = named ()
              let world = Evolve.ofPages pages
              let wenna, _, _ = find world
              let wennaId, _, _ = ids world
              let torn = Evolve.fold world [ DescriptionUpdated(wenna, "her sleeve is torn") ]
              let after = written pages torn wenna "a small woman in a patched coat"
              Expect.equal after.Characters[wennaId].Visual "a small woman in a patched coat" "the look"
              Expect.equal after.Characters[wennaId].Description "her sleeve is torn" "the page's description stays"
          }

          test "refused: blank, only the name, the plain look, one already written, a quest" {
              let pages = named ()
              let world = Evolve.ofPages pages
              let wenna, tower, _ = find world
              Expect.isError (PlayersView.lookWritten pages world wenna "  ") "blank"
              Expect.isError (PlayersView.lookWritten pages world tower "Gull Tower.") "only its name: still plain"
              Expect.isError (PlayersView.lookWritten pages world wenna PlayersView.publicLook) "the plain look"
              let after = written pages world wenna "a small woman in a patched coat"
              Expect.isError (PlayersView.lookWritten pages after wenna "a tall woman") "written once"
              Expect.isError (PlayersView.lookWritten pages world (EntityRef.Quest(QuestId "q")) "a look") "a quest"
          } ]
