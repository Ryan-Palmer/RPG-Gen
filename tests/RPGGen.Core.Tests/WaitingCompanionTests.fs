/// A companion told to wait really waits (#582, docs/design/companions-wait.md): they are not of the party while it is away.
module RPGGen.Core.Tests.WaitingCompanionTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private world = PropertyTests.world
let private tam = CharacterId "old-tam"
let private tamIn (current: World) = current.Characters[tam]
let private joinTam classKey (current: World) = apply current [ JoinParty(tam, classKey) ]

let private refusal (current: World) (op: Op) =
    match Decide.applyOps (ctx [ 4 ]) current [ op ] with
    | _, [], [ rejection ] -> String.concat "; " rejection.Errors
    | _, events, rejected -> failtestf "not refused: %A %A" events rejected

let private change who (update: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Add(who, update current.Characters[who]) }

let private foot = world.PartyLocation
let private cave = LocationId "ledge-cave"
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"


/// Tam in the party, at the first level, with a cave next door.
let private start = joinTam "fighter" world |> fst

let private blank = { SequelTests.blank with Number = 1 }

/// The page's beginning by its words, on the page after `pages`.
let private said pages input (current: World) = Evolve.fold current (Escorted.waiting pages current input [])

let private goes place current = apply current [ MoveParty place ] |> fst

let private isWith (current: World) =
    let tam' = tamIn current
    Expect.equal (Invariants.check current current) [] "invariants"
    List.contains tam current.Party && tam'.Kind = PlayerCharacter

[<Tests>]
let tests =
    testList
        "a companion told to wait (#582)"
        [ test "he stays when the party goes, out of the party, and is of it again when it is back" {
              let told = said [] "Tam, wait here with the horses." start
              Expect.isTrue (isWith told) "until they go he is with them"
              let away = goes cave told
              Expect.isFalse (isWith away) "he stayed"
              Expect.equal (tamIn away).Location foot "where he was told to"
              Expect.equal away.Party [ mira; bram ] "the others went"
              Expect.equal (Invariants.check told away) [] "invariants"
              let back = goes foot away
              Expect.isTrue (isWith back) "with them again"
              Expect.equal (tamIn back) (tamIn start) "as he was"
              Expect.isTrue (goes cave back |> isWith) "the wait is over with that"
          }

          test "however long: a line or five later, he still stays" {
              let told = Escorted.waiting [] start "Tam, wait here." []

              let page =
                  { blank with
                      Input = "Tam, wait here."
                      Events = told }

              let world = Evolve.fold start told
              let later = [ page; { blank with Number = 2 }; { blank with Number = 3 } ]
              Expect.isFalse (said later "We go up." world |> goes cave |> isWith) "he waits"
              Expect.isTrue (said later "Tam, come along!" world |> goes cave |> isWith) "until a word fetches him"

              let brief = "Tam waits here while Mira looks into the barn."
              let told = Escorted.waiting [] start brief []

              let page =
                  { blank with
                      Input = brief
                      Events = told }

              Expect.isTrue
                  (Evolve.fold start told |> said [ page ] "We go up." |> goes cave |> isWith)
                  "she has looked"
          }

          test "nobody stays who cannot, or who would be all that is left, or with foes" {
              let told = said [] "Tam, wait here." start

              let asleep id =
                  change id (fun hero ->
                      { hero with
                          Conditions = hero.Conditions.Add(Unconscious, None) })

              Expect.isTrue (told |> asleep mira |> asleep bram |> goes cave |> isWith) "nobody else could go on"
              Expect.isFalse (told |> asleep mira |> goes cave |> isWith) "Bram can"

              let down =
                  told
                  |> change tam (fun tam' ->
                      { tam' with
                          Life = Down
                          Hp = { tam'.Hp with Current = 0 } })

              Expect.isTrue (List.contains tam (goes cave down).Party) "they carry him"

              let wolf =
                  { (tamIn world) with
                      Id = CharacterId "wolf"
                      Name = "Wolf"
                      Attitude = Hostile }

              let foe =
                  { told with
                      Characters = told.Characters.Add(wolf.Id, wolf) }

              Expect.isTrue (goes cave foe |> isWith) "not alone with a foe"
          }

          test "nothing takes him from where he waits, and his place in the party is kept" {
              let away = said [] "Tam, wait here." start |> goes cave

              match Decide.applyOps (ctx [ 4 ]) away [ MoveCharacter(tam, Place "here") ] with
              | after, [], [ _ ] -> Expect.equal after away "refused"
              | _, events, _ -> failtestf "moved: %A" events

              Expect.stringContains (refusal away (LeaveParty(tam, Friendly))) "is not with the party" "nor sent off"

              let _, _, held = Mechanics.shapeMoves away [ MoveCharacter(tam, Place "here") ]
              Expect.hasLength held 1 "the answer's move is held back"

              let more =
                  [ for number in 1..3 ->
                        { (tamIn world) with
                            Id = CharacterId $"guest-{number}"
                            Name = $"Guest {number}"
                            Location = cave } ]

              let full =
                  more
                  |> List.fold
                      (fun (current: World) one ->
                          { current with
                              Characters = current.Characters.Add(one.Id, one) })
                      away

              let joins current id = Decide.applyOps (ctx [ 4 ]) current [ JoinParty(id, "fighter") ]
              let two, _, _ = joins full more[0].Id
              let two, _, _ = joins two more[1].Id
              Expect.hasLength two.Party 4 "two find room"
              let _, events, _ = joins two more[2].Id
              Expect.isEmpty events "the fifth place is his"
              Expect.hasLength (goes foot two).Party 5 "and he has it back"
          }

          test "a wait is no parting, and is not asked about as one" {
              let told = said [] "Tam, wait here." start
              Expect.isEmpty (CompanionCheck.asked told [] [] "Old Tam stays behind.") "not asked"
              Expect.hasLength (CompanionCheck.asked start [] [] "Old Tam stays behind.") 1 "else he is"
          }

          test "a night apart rests him, and he has the party's level when they are together again" {
              let hurt =
                  start
                  |> change tam (fun tam' ->
                      { tam' with
                          Hp = { tam'.Hp with Current = 2 }
                          Resources = tam'.Resources |> Map.map (fun _ pool -> { pool with Current = 0 }) })

              let away = said [] "Tam, wait here." hurt |> goes cave
              Expect.equal (tamIn (goes foot away)).Hp.Current 2 "an hour heals nothing"

              let later =
                  Evolve.fold
                      away
                      (TimeAdvanced(20 * 60) :: Xp.gained away (mira' away) 2700 @ Xp.gained away (bram' away) 2700)

              let back = goes foot later
              let tam' = tamIn back
              Expect.isTrue (isWith back) "with them"
              Expect.equal tam'.Level back.Characters[mira].Level "their level"
              Expect.equal tam'.Hp.Current tam'.Hp.Max "whole"
              Expect.isTrue (tam'.Resources.Values |> Seq.forall (fun pool -> pool.Current = pool.Max)) "and fresh"
          }

          test "a wait begun in the small hours of the first day has its night too (#582)" {
              let spent =
                  { start with Clock = GameTime 120 }
                  |> change tam (fun tam' ->
                      { tam' with
                          Hp = { tam'.Hp with Current = 2 } })

              let away = said [] "Tam, wait here." spent |> goes cave
              let back minutes = tamIn (goes foot (Evolve.fold away [ TimeAdvanced minutes ]))
              let morning = back (10 * 60)
              Expect.equal morning.Hp.Current morning.Hp.Max "ten hours, and the morning of that day"
              Expect.equal (back 120).Hp.Current 2 "two hours are no night"
          }

          test "what tells him to wait, and what only tells of him" {
              let stays words = said [] words start |> goes cave |> isWith |> not

              for words in
                  [ "Tam, stay behind."
                    "Tam stays behind and watches the horses while we go down."
                    "Tam, wait here until we are back."
                    "Tam and Bram, wait here."
                    "Tam and the others wait here for us." ] do
                  Expect.isTrue (stays words) words

              for words in
                  [ "Tam stays behind Mira as we creep down to the cellar."
                    "Tam waits until the guard has passed, then we slip into the cellar."
                    "Bram nods to Tam and waits here a moment." ] do
                  Expect.isFalse (stays words) words

              let told = said [] "Tam, wait here." start

              // Plain words fetch him; of all others the model is asked (`unsure`).
              Expect.isTrue (said [] "Tam, come along with us." told |> goes cave |> isWith) "fetched"

              for words in
                  [ "Tam goes down to the cellar with us."
                    "Mira and Tam go down to the cellar."
                    "Everyone, let's go."
                    "All of us head down."
                    "Tam joins us and we go on."
                    "We nod to Tam and go down."
                    "Tam stays and we all go down."
                    "We leave Tam and go down." ] do
                  Expect.isFalse (said [] words told |> goes cave |> isWith) words
                  Expect.equal (Escorted.unsure told words |> List.map _.Id) [ tam ] $"asked: {words}"
          }

          test "a word fetches him from next door, and only a call" {
              let away = said [] "Tam, wait here." start |> goes cave
              let isCalled words = Escorted.called away words |> List.isEmpty |> not

              for words in [ "Tam, come up to us!"; "Come here, Tam."; "We call down to Tam to come." ] do
                  Expect.isTrue (isCalled words) words

              for words in
                  [ "We wait for Tam to come."
                    "Tam does not come."
                    "Will Tam come?"
                    "Mira thinks of Tam."
                    "Come on, Tam needs us!"
                    "Come on, Tam is waiting."
                    "Come, Tam needs us!"
                    "Follow the path to Tam."
                    "We go back to Tam." ] do
                  Expect.isFalse (isCalled words) words

              let back = Evolve.fold away (Road.calledBack [] away "Tam, come up to us!")
              Expect.isTrue (isWith back) "with them"
              Expect.equal (tamIn back).Location cave "where they are"
          }

          test "what is handed to or from him as they part is, and his armour is counted when he is back" {
              let shield = start.Items.Values |> Seq.find (fun item -> item.Name = "Shield")
              let told = said [] "Tam, wait here." start

              let after, _ = apply told [ MoveParty cave; TransferItem(shield.Id, Destination "old-tam") ]

              Expect.equal after.Items[shield.Id].Holder (HeldBy tam) "handed over before they went"

              let armoured =
                  told
                  |> change tam (fun tam' ->
                      { tam' with
                          ArmorClass = tam'.ArmorClass + 2 })
                  |> goes cave
                  |> goes foot

              Expect.equal (Invariants.check armoured armoured) [] "his armour is what he wears"
          }

          test "an animal waits as well" {
              let mule =
                  { (tamIn world) with
                      StatBlock = Some "mule"
                      Class = None }

              let world =
                  { world with
                      Characters = world.Characters.Add(tam, mule) }

              let start = joinTam "" world |> fst
              let away = said [] "Tam waits here." start |> goes cave
              Expect.isFalse (isWith away) "it stays"
              Expect.isTrue (goes foot away |> isWith) "and comes along again"
          }

          test "the next book finds him where he waits" {
              let _, joining = joinTam "fighter" world
              let joined = Evolve.fold world joining
              let waits = WaitSet(tam, Some foot)
              let _, moved = apply (Evolve.fold joined [ waits ]) [ MoveParty cave ]
              let pages = SequelTests.closedBook (joining @ waits :: moved) "" []
              let sequel = (Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel").World
              Expect.equal (sequel.Waiting.TryFind tam) (Some foot) "he waits on"
              Expect.isFalse (isWith sequel) "and is not with them"
              Expect.isTrue (goes foot sequel |> isWith) "until they are back"
          }

          test "a walk of two steps through the place where he waits takes him along" {
              let shore = LocationId "shore"

              let map =
                  Evolve.fold
                      start
                      [ LocationCreated
                            { start.Locations[cave] with
                                Id = shore
                                Name = "Shore"
                                Exits = [] }
                        ExitAdded(
                            cave,
                            { To = shore
                              Label = "down"
                              Tags = Set.empty }
                        )
                        ExitAdded(
                            shore,
                            { To = cave
                              Label = "up"
                              Tags = Set.empty }
                        ) ]

              // He waits in the cave, between the cliff's foot and the shore.
              let away = map |> goes cave |> said [] "Tam, wait here." |> goes shore
              Expect.isFalse (isWith away) "he stayed"
              let home = goes foot away
              Expect.isTrue (isWith home) "they came by him"
              Expect.equal (tamIn home).Location foot "and he is where they are"
              Expect.isFalse (map |> said [] "Tam, wait here." |> goes cave |> goes shore |> isWith) "not on their way"
          }

          test
              "any part of a name that only one here has will do, and what is said to him first calls him over (evening 3)" {
              let ferryman =
                  start
                  |> change tam (fun person ->
                      { person with
                          Name = "The Silent Ferryman" })

              let asked (current: World) words = CompanionCheck.maySend current words |> List.map _.Id

              let goodbyes =
                  [ "\"You have done enough, old friend. Go home and rest,\" Mira tells the ferryman."
                    "\"Here our ways part, ferryman. You are free to leave us, with our thanks.\"" ]

              for words in goodbyes do
                  Expect.equal (asked ferryman words) [ tam ] words

              let captain =
                  start
                  |> change tam (fun person ->
                      { person with
                          Name = "Captain Mirelle Voss" })

              Expect.equal (asked captain "Captain, our ways part here.") [ tam ] "a title"
              Expect.equal (Escorted.unsure captain "The captain guards the door." |> List.map _.Id) [ tam ] "who stays"

              for words in [ "Mira is silent and guards the door."; "They wait for the silent hour." ] do
                  Expect.isEmpty (asked ferryman words) words
                  Expect.isEmpty (Escorted.unsure ferryman words) words

              // Another ferryman stands here: which of them is meant, nobody knows.
              let two =
                  { ferryman with
                      Characters =
                          ferryman.Characters.Add(
                              CharacterId "other",
                              { world.Characters[tam] with
                                  Id = CharacterId "other"
                                  Name = "The Old Ferryman" }
                          ) }

              for words in goodbyes do
                  Expect.isEmpty (asked two words) "two ferrymen"

              Expect.isEmpty (Escorted.unsure two "The ferryman guards the door.") "nor who stays"
              Expect.equal (asked two "The Silent Ferryman may go home.") [ tam ] "by his whole name"

              let away = said [] "Ferryman, wait here." ferryman |> goes cave
              let isCalled words = Escorted.called away words |> List.isEmpty |> not

              let prone =
                  away
                  |> change tam (fun person ->
                      { person with
                          Conditions = Map [ Prone, None ] })

              let call = "\"Ferryman, on your feet! Come here, come to us!\" Mira shouts through the fog."
              Expect.isTrue (isCalled call) "called in two sentences"
              Expect.equal (Escorted.called prone call |> List.map _.Id) [ tam ] "also from the ground"

              for words in
                  [ "The ferryman is on his feet. Come here, Bram!"
                    "\"Ferryman, stay down! Come on, Bram.\""
                    "Ferryman, on your feet! Come and see, Bram."
                    "Ferryman, farewell! Come here, Bram!" ] do
                  Expect.isFalse (isCalled words) words

              for words in
                  [ "We go back to the Silent Ferryman."
                    "We go back to the ferryman."
                    "We walk back to Silent Ferryman." ] do
                  Expect.equal (PartyMove.walkFor [] away words) (Some foot) words

              for words in [ "We go to the ferryman's hut."; "We ask about the ferryman."; "To the ferryman!" ] do
                  Expect.isNone (PartyMove.walkFor [] away words) words
          }

          test "asked again to join while he is told to wait, he comes along" {
              let _, joining = joinTam "fighter" world
              let told = Evolve.fold world [ WaitSet(tam, Some foot) ]
              Expect.isTrue (Evolve.fold told joining |> goes cave |> isWith) "the old wait is over"
          }

          test "called into a fight from next door, he does not come, and a line says why" {
              let away = said [] "Tam, wait here." start |> goes cave

              let fight =
                  { away with
                      Combat =
                          Some
                              { Round = 1
                                Order = []
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              Expect.isEmpty (Escorted.called fight "Tam, come up and help us!") "he is not there"

              Expect.equal
                  (Escorted.calledToFight fight "Tam, come up and help us!")
                  [ $"Old Tam waits at {World.placeName away foot} and is too far off to come into this fight." ]
                  "said"

              Expect.isEmpty (Escorted.calledToFight fight "Mira hits it.") "not called"
              Expect.isEmpty (Escorted.calledToFight away "Tam, come up to us!") "no fight"
          }

          test "whom one question is asked about: a companion named, or meant by all, where the words are not plain" {
              let asked (current: World) words = Escorted.unsure current words |> List.map _.Id
              let told = said [] "Tam, wait here." start

              for words in
                  [ "We leave Tam with the mule and ride to the mill."
                    "Tam, wait here and shout if anyone comes."
                    "We go to the crypt and Tam guards the door." ] do
                  Expect.equal (asked start words) [ tam ] words

              for words in
                  [ "We all go to the mill."; "We pick up Tam and go."; "We go to the mill and Tam picks the lock." ] do
                  Expect.equal (asked told words) [ tam ] words

              for words in [ "Tam, wait here."; "We all go to the mill."; "Mira looks around."; "/look Tam" ] do
                  Expect.isEmpty (asked start words) words

              Expect.isEmpty (asked told "Tam, come along.") "plain"
              Expect.isEmpty (asked world "Tam guards the door.") "no companion"

              Expect.isEmpty (Escorted.answered start (tamIn start) false) "he goes as it is"
              Expect.equal (Escorted.answered start (tamIn start) true) [ WaitSet(tam, Some foot) ] "he stays"
              Expect.equal (Escorted.answered told (tamIn told) false) [ WaitSet(tam, None) ] "he comes"
          }
          test "gone back to by his name next door, and what is no walk to him" {
              let away = said [] "Tam, wait here." start |> goes cave
              let walks words = PartyMove.walkFor [] away words

              for words in [ "We go back to Tam."; "We walk back to Old Tam and Mira waves." ] do
                  Expect.equal (walks words) (Some foot) words

              for words in
                  [ "To Tam!"
                    "Back to Tam, wherever he is!"
                    "We take to Tam."
                    "We go to the tam."
                    "We go to Tam's hut."
                    "We ask about Tam." ] do
                  Expect.isNone (walks words) words

              Expect.isNone (PartyMove.goingFor [] away "We go back to Tam.") "near by, so no button"
          }

          test "whoever waits on the way to a new place comes along, and nobody whom a way as short goes round" {
              let away = said [] "Tam, wait here." start |> goes cave

              let boathouse =
                  CreateLocation
                      { Name = "Boat House"
                        Description = "A shed"
                        Visual = "A shed"
                        ConnectTo = Some(Place "cliff-foot")
                        WayThere = "along the shore"
                        WayBack = "back"
                        PartyEntersNow = true }

              Expect.isTrue (apply away [ boathouse ] |> fst |> isWith) "one op"

              let place id =
                  LocationCreated
                      { start.Locations[cave] with
                          Id = id
                          Name = Id.location id
                          Exits = [] }

              let ways tag one other =
                  [ for from, toward in [ one, other; other, one ] ->
                        ExitAdded(
                            from,
                            { To = toward
                              Label = "on"
                              Tags = tag }
                        ) ]

              let orchard, crypt = LocationId "orchard", LocationId "crypt"

              let map tag =
                  Evolve.fold
                      away
                      ([ place orchard; place crypt ]
                       @ ways Set.empty foot crypt
                       @ ways tag cave orchard
                       @ ways tag orchard crypt)

              Expect.isFalse (map Set.empty |> goes crypt |> isWith) "by either way"
              Expect.isTrue (map (Set.singleton "hidden") |> goes crypt |> isWith) "the other way is hidden"
          }

          test "a stranger who waits is not asked about, unless the party is to bring them" {
              let told = Evolve.fold world [ WaitSet(tam, Some foot) ]
              Expect.isEmpty (Escorted.unsure told "We all go to the mill.") "a stranger"
          } ]
