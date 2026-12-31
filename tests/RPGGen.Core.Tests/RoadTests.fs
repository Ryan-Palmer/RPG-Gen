/// Travel between places (#348, docs/design/travel.md) on a small map:
///
///     Cliff Foot --8 open-- Mill --12 rough-- Quarry --6-- Kiln, and Mill --(hidden)-- Den, Mill --(locked)-- Vault
module RPGGen.Core.Tests.RoadTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private foot = LocationId "cliff-foot"
let private mill = LocationId "mill"
let private quarry = LocationId "quarry"
let private kiln = LocationId "kiln"
let private den = LocationId "den"
let private vault = LocationId "vault"
let private heroes = [ CharacterId "mira"; CharacterId "bram" ]

let private place id name =
    LocationCreated
        { Id = id
          Name = name
          Description = name
          Visual = name
          Exits = []
          Tags = Set.empty }

let private wayWith tags one other =
    [ for from, toward in [ one, other; other, one ] ->
          ExitAdded(
              from,
              { To = toward
                Label = $"to {Id.location toward}"
                Tags = tags }
          ) ]

let private way = wayWith Set.empty

let private miles one other count terrain =
    WayMeasured
        { One = one
          Other = other
          Miles = count
          Terrain = terrain }

let private map =
    [ place mill "Mill"
      place quarry "Quarry"
      place kiln "Kiln"
      place den "Den"
      place vault "Vault"
      yield! way foot mill
      yield! way mill quarry
      yield! way quarry kiln
      yield! wayWith (Set.singleton "hidden") mill den
      yield! wayWith (Set.singleton "locked") mill vault
      miles foot mill 8 Terrain.Open
      miles mill quarry 12 Terrain.Rough
      miles quarry kiln 6 Terrain.Open
      miles mill den 3 Terrain.Open
      miles mill vault 3 Terrain.Open ]

let private page number events : Page =
    { NotebookTests.blank with
        Number = number
        Events = events }

/// The opening on the map, then a page for each list of events.
let private story turns =
    page 0 (setupEvents @ map) :: (turns |> List.mapi (fun index events -> page (index + 1) events))

let private went toward = PartyMoved(toward, heroes)
let private been places = story [ for place in places -> [ went place ] ]

let private journeyFrom pages goal = Road.journey (Road.known pages (Evolve.ofPages pages)) (Evolve.ofPages pages) goal

let private pathFrom pages goal = journeyFrom pages goal |> Option.map _.Path

/// These dice in turn, each wrapped to the sides asked for.
let private dice (values: int list) : Rng =
    let fixedDice = Rng.fixedRolls values
    { Next = fun sides -> (fixedDice.Next sides - 1) % sides + 1 }

/// The journey's events with these dice: (d20, minute in the half day) for each half day, then what the stop draws.
let private travelWith difficulty rolls pages goal =
    let world = Evolve.ofPages pages
    let journey = Expect.wantSome (journeyFrom pages goal) "there is a way"
    let events = Road.travel (dice rolls) difficulty pages world journey
    events, Evolve.fold world events

let private travel rolls pages goal = travelWith (Some StoryDifficulty.Normal) rolls pages goal

let private nothing = [ 1; 1 ]

/// Dice for a stop at minute 80 of a march of one half day, then the first of the fair foes (picked before the kind, and
/// used by a threat only) and `kind` on the table of kinds.
let private stopAt80 kind = [ 18; 80; 1; kind; 1; 1; 1 ]

let private minutesBetween (before: World) (after: World) = World.minutes after.Clock - World.minutes before.Clock

/// When they set out again after a long rest whose eight hours ended then: at once from seven to noon, else at the next seven.
let private setOut (GameTime ended) =
    let hour = ended % 1440

    if hour < 7 * 60 then ended - hour + 7 * 60
    elif hour <= 12 * 60 then ended
    else ended - hour + 1440 + 7 * 60

/// The minutes from the morning that ended the last camp.
let private sinceCamp (after: World) =
    World.minutes after.Clock - setOut (Expect.wantSome after.LastLongRest "they slept")

let private lastStop (world: World) = Expect.wantSome (List.tryLast world.Stops) "a stop"

/// Somebody at a place, met there.
let private stranger name attitude statBlock place =
    let made = world.Characters[CharacterId(if statBlock = Some "wolf" then "wolf" else "old-tam")]

    CharacterCreated
        { made with
            Id = CharacterId(Slug.ofName name)
            Name = name
            Attitude = attitude
            StatBlock = statBlock |> Option.orElse made.StatBlock
            Location = place }

/// A place of the arc's that no page has named, on the road from the mill.
let private secret = LocationId "black-spire"

let private withSecret =
    page 1 []
    |> fun page ->
        { page with
            Arced =
                Some(
                    [ place secret "Black Spire" ]
                    @ way mill secret
                    @ way secret kiln
                    @ [ miles mill secret 4 Terrain.Open; miles secret kiln 1 Terrain.Open ]
                ) }

/// An arc whose first act turns on this one entity.
let private turningOn entity : Arc =
    let key = CastKey "k1"

    { Throughline = ""
      Ending = ""
      Opening =
        { Place = key
          Situation = ""
          Present = [] }
      Acts =
        [ { Number = 1
            Question = ""
            Front =
              { Name = ""
                Owner = None
                Wants = ""
                Steps = [] }
            Began = Some 1
            Ended = None
            Detailed = true
            Before = None
            Land = None } ]
      Beats =
        [ { Key = BeatKey "b1"
            Act = 1
            What = ""
            Lead = ""
            Turn = true
            Needs = [ key ]
            Routes = []
            Opened = None
            Pushed = None
            Reached = None
            Lost = None
            Waits = None } ]
      Cast =
        [ { Key = key
            Kind = CastPerson
            Name = ""
            Role = ""
            Wants = None
            Bound = Some(entity, 1)
            Safe = false
            Hub = None
            Pronouns = None } ]
      Closed = None
      Truth = None }

let private invariantsHold (before: World) (after: World) = Expect.isEmpty (Invariants.check before after) "invariants"

[<Tests>]
let tests =
    testList
        "road"
        [ testList
              "what they may set out for"
              [ test "a place next to them, and any place they have been to however far" {
                    Expect.equal (pathFrom (story []) mill) (Some [ mill ]) "next door"

                    Expect.equal
                        (pathFrom (been [ mill; quarry; kiln ]) foot)
                        (Some [ quarry; mill; foot ])
                        "the whole way back"
                }

                test "a far place they have not been to: as far as the first new place on the way" {
                    let first = Expect.wantSome (journeyFrom (story []) kiln) "never refused"
                    Expect.equal first.Path [ mill ] "the first stage"
                    Expect.equal first.Goal kiln "and where they are going is kept"
                    Expect.equal (pathFrom (been [ mill; foot ]) kiln) (Some [ mill; quarry ]) "past what they know"
                }

                test "a longer way over places they know is taken before a short one over new ground" {
                    let pages =
                        story
                            [ way foot quarry @ [ miles foot quarry 60 Terrain.Open; went mill ]
                              way foot kiln @ [ miles foot kiln 1 Terrain.Open; went quarry ] ]

                    Expect.equal (pathFrom pages foot) (Some [ mill; foot ]) "not by the kiln, though it is shorter"
                }

                test "back from where a ride took them, all the way, past places they never saw" {
                    Expect.equal (pathFrom (been [ kiln ]) foot) (Some [ quarry; mill; foot ]) "no stage at the quarry"
                }

                test "a hidden way only once they have used it, a locked one never; no way is no journey" {
                    Expect.isNone (pathFrom (been [ mill ]) den) "hidden"
                    Expect.equal (pathFrom (been [ mill; den; mill ]) den) (Some [ den ]) "they have gone it"
                    Expect.isNone (pathFrom (been [ mill ]) vault) "locked"
                    Expect.isNone (pathFrom (story []) foot) "they are there"
                    Expect.isNone (pathFrom (story []) (LocationId "nowhere")) "no such place"
                }

                test
                    "a place the players do not know of is no goal, is gone round, and is come upon if there is no other way" {
                    let pages = story [] @ [ withSecret ]
                    Expect.isNone (pathFrom pages secret) "nobody has named it"
                    let there = pages @ [ page 2 [ went mill ]; page 3 [ went quarry; went mill ] ]
                    Expect.equal (pathFrom there kiln) (Some [ quarry; kiln ]) "round it, though it is longer"

                    let named =
                        there
                        @ [ { page 4 [] with
                                Narration = "They speak of Black Spire." } ]

                    Expect.equal (pathFrom named secret) (Some [ secret ]) "once a page names it"

                    let only =
                        [ { withSecret with
                              Arced =
                                  Some(
                                      [ place secret "Black Spire"; place (LocationId "inn") "Inn" ]
                                      @ way foot secret
                                      @ way secret (LocationId "inn")
                                  ) }
                          { page 2 [] with
                              Narration = "The Inn is two days off." } ]

                    Expect.equal (pathFrom (story [] @ only) (LocationId "inn")) (Some [ secret ]) "they come upon it"
                }

                test "a road that goes one way is not gone the other" {
                    let falls = LocationId "falls"

                    let pages =
                        story [ [ place falls "Falls"; List.head (way foot falls); miles foot falls 8 Terrain.Open ] ]

                    Expect.equal (pathFrom pages falls) (Some [ falls ]) "down"
                    let events, after = travel (stopAt80 1) pages falls
                    let exits = after.Locations[(lastStop after).Place].Exits |> List.map _.To
                    Expect.equal exits [ falls ] "nor from the stop on it"
                    Expect.isNone (pathFrom (pages @ [ page 2 (events @ [ went falls ]) ]) foot) "nor back up"
                }

                test "the places gone past are seen from the road, not visited, and open no hidden way" {
                    let pages = been [ kiln ]
                    let events, after = travel nothing pages foot
                    Expect.equal after.Passed (Set.ofList [ quarry; mill ]) "seen"
                    let later = pages @ [ page 2 events ]
                    let known = Road.known later after
                    Expect.isFalse (known.Been.Contains quarry) "not visited"
                    let used = PlayersView.usedWays (StoryBegan(bible, kiln) :: events)
                    Expect.isTrue (used.Contains(mill, foot) && used.Contains(kiln, quarry)) "each way"
                    Expect.isFalse (used.Contains(kiln, foot)) "and none from end to end"
                } ]

          testList
              "the road"
              [ test "a quiet journey takes the SRD's time and changes nothing but the time and the place" {
                    let pages = story []
                    let before = Evolve.ofPages pages
                    let events, after = travel nothing pages mill
                    Expect.equal after.PartyLocation mill "there"
                    Expect.equal (minutesBetween before after) 160 "8 miles at 3 an hour"

                    Expect.all
                        events
                        (fun event -> event.IsTimeAdvanced || event.IsRoadTaken || event.IsPartyMoved)
                        "no other change, so nothing is lost by it"
                }

                test "a way nobody has measured is a short walk, and nothing stops it" {
                    let pages = story []
                    let before = Evolve.ofPages pages
                    let _, after = travel [ 20; 1 ] pages (LocationId "ledge-cave")
                    Expect.equal (minutesBetween before after) 10 "ten minutes"
                    Expect.isEmpty after.Stops "a stroll"
                }

                test "after eight hours they camp till the morning, and each night is a long rest" {
                    let hurt = Damaged(heroes.Head, 3, Cold, "the sea", { (mira' world).Hp with Current = 1 })
                    let pages = story [ [ went mill; hurt ]; [ went quarry ]; [ went kiln ] ]
                    let before = Evolve.ofPages pages
                    // 6 open, 12 rough and 8 open miles: 120 + 480 + 160 minutes, so one night.
                    let events, after = travel [ 1 ] pages foot
                    Expect.equal (sinceCamp after) 280 "eight hours before the night, the rest after it"
                    Expect.equal (events |> List.filter _.IsLongRestEnded |> List.length) 1 "slept"
                    Expect.equal (mira' after).Hp.Current (mira' after).Hp.Max "and healed"
                    invariantsHold (Evolve.ofPages pages) after
                }

                test "whom the party escorts heals in its camp, and somebody left behind does not" {
                    let weaver, potter = CharacterId "weaver", CharacterId "potter"
                    let wounded name = stranger name Indifferent None mill

                    let hurt who =
                        Damaged(
                            who,
                            3,
                            Cold,
                            "the sea",
                            { (mira' world).Hp with
                                Current = 1
                                Max = 4 }
                        )

                    let job =
                        QuestStarted
                            { Id = QuestId "job"
                              Title = "A Slow Walk"
                              Goal = "Escort the weaver to Foot."
                              Notes = []
                              Status = Active }

                    let pages =
                        story
                            [ [ went quarry ]
                              [ went mill; wounded "Weaver"; wounded "Potter"; hurt weaver; hurt potter; job ]
                              [ went quarry; CharacterMoved(weaver, quarry); CharacterMoved(potter, quarry) ]
                              [ went kiln; CharacterMoved(weaver, kiln); CharacterMoved(potter, kiln) ] ]

                    let _, after = travel [ 1 ] pages foot

                    Expect.equal
                        (after.Characters[weaver].Location, after.Characters[weaver].Hp.Current)
                        (foot, 4)
                        "healed"

                    Expect.equal
                        (after.Characters[potter].Location, after.Characters[potter].Hp.Current)
                        (kiln, 1)
                        "left"
                }

                test "the evening lasts until the last long rest is 16 hours behind, so each night heals" {
                    let hurt = Damaged(heroes.Head, 3, Cold, "the sea", { (mira' world).Hp with Current = 1 })
                    let slept = LongRestEnded world.Clock
                    let pages = story [ way foot kiln @ [ miles foot kiln 30 Terrain.Open; slept; hurt ] ]
                    let before = Evolve.ofPages pages
                    let events, after = travel [ 1 ] pages kiln
                    Expect.equal (sinceCamp after) 120 "two hours were left"
                    Expect.equal (events |> List.filter _.IsLongRestEnded |> List.length) 1 "slept"
                    Expect.equal (mira' after).Hp.Current (mira' after).Hp.Max "and healed"
                }

                test "a bed on the evening after a night by the road is not refused" {
                    // From eight: eight hours' march, a camp at four, and the rest of the way in the morning.
                    let now = World.minutes world.Clock
                    let atEight = TimeAdvanced((1440 + 8 * 60 - now % 1440) % 1440)
                    let pages = story [ way foot kiln @ [ miles foot kiln 30 Terrain.Open; atEight ] ]
                    let _, after = travel [ 1 ] pages kiln
                    let evening = Evolve.fold after [ TimeAdvanced(20 * 60 - World.minutes after.Clock % 1440) ]
                    Expect.equal (World.minutes evening.Clock % 1440) (20 * 60) "eight in the evening"
                    Expect.isNone (Rest.restRefusal evening LongRest) "they may go to bed"
                    Expect.isSome (Rest.restRefusal after LongRest) "not on arrival"
                    // An hour after the camp at four, and eight hours: one in the night.
                    Expect.equal (World.minutes after.LastLongRest.Value % 1440) 60 "over at one"
                }

                test
                    "the day's march is carried over a halt and lost over a night; a stroll never waits for the morning" {
                    // Six hours to the kiln, then three on: one night, after two of them.
                    let map = way foot kiln @ [ miles foot kiln 18 Terrain.Open ]
                    let onward = way kiln den @ [ miles kiln den 9 Terrain.Open ]
                    let pages = story [ map @ onward ]
                    let events, there = travel nothing pages kiln
                    let halted = pages @ [ page 2 events ]
                    let _, on = travel [ 1 ] halted den
                    Expect.equal (sinceCamp on) 60 "eight hours in the day"
                    let rested = halted @ [ page 3 [ TimeAdvanced(8 * 60) ] ]
                    let _, fresh = travel [ 1 ] rested den
                    Expect.equal (minutesBetween (Evolve.ofPages rested) fresh) 180 "a new day"

                    let full = story [ way foot kiln @ way kiln den @ [ miles foot kiln 24 Terrain.Open ] ]
                    let events, there = travel [ 1 ] full kiln
                    let _, inn = travel [ 1 ] (full @ [ page 2 events ]) den
                    Expect.equal (minutesBetween there inn) 10 "ten minutes to the inn"
                }

                test "a night that an event cuts short ends the day's march too" {
                    let pages =
                        story
                            [ way foot kiln
                              @ way kiln den
                              @ [ miles foot kiln 24 Terrain.Open; miles kiln den 6 Terrain.Open ] ]

                    let events, there = travel nothing pages kiln
                    let night = Rest.restFor (3 * 60) (Rng.fixedRolls [ 4 ]) there LongRest
                    let woken = Evolve.fold there night
                    let broken = pages @ [ page 2 events; page 3 night ]
                    let _, on = travel nothing broken den
                    Expect.equal (minutesBetween woken on) 120 "two hours on, and no second camp"
                    // The rest is written ahead of the clock; the march after it counts all the same.
                    Expect.equal (Road.marchedToday on) 120 "a new day's march"
                }

                testProperty
                    "any march, begun at any hour: a camp after each eight hours, and on again between seven and noon"
                    (fun (miles': byte) (quarters: byte) (hasSlept: bool) ->
                        let length = int miles' + 1
                        let set = [ miles foot kiln length Terrain.Open; TimeAdvanced(int quarters * 15) ]

                        let pages =
                            story [ way foot kiln @ set; (if hasSlept then [ LongRestEnded world.Clock ] else []) ]

                        let before = Evolve.ofPages pages
                        let events, after = travel [ 1 ] pages kiln

                        let ended =
                            events
                            |> List.choose (function
                                | LongRestEnded time -> Some time
                                | _ -> None)

                        let marching = length * 20
                        let nights = (marching - 1) / 480

                        ended.Length = nights
                        && (if nights = 0 then minutesBetween before after else sinceCamp after) =
                            marching - nights * 480)

                test "the page that first walks a way measures it, once" {
                    let before = story []
                    let cave = LocationId "ledge-cave"
                    let time = Travel(5, Pace.Fast, Terrain.Rough)

                    Expect.equal
                        (Road.measured before time [ went cave ])
                        [ miles foot cave 5 Terrain.Rough ]
                        "measured"

                    Expect.isEmpty (Road.measured before time [ went mill ]) "it has a length"
                    Expect.isEmpty (Road.measured before (Hours 3) [ went cave ]) "no journey"
                    Expect.isEmpty (Road.measured before time [ went kiln ]) "more than one way"
                    Expect.isEmpty (Road.measured before time []) "they went nowhere"

                    // Two pages before, they walked it there and back in minutes.
                    let walked minutes =
                        story [ [ TimeAdvanced minutes; went cave ]; [ TimeAdvanced minutes; went foot ] ]

                    Expect.isEmpty (Road.measured (walked 5) time [ went cave ]) "a short walk stays one"
                    Expect.isNonEmpty (Road.measured (walked 180) time [ went cave ]) "a long one gets its length"
                } ]

          testList
              "a page of its own"
              [ test "half an hour's march or more; not with a hero dying, a foe here, or a danger to answer" {
                    let alone pages goal = Road.alone pages (Evolve.ofPages pages) goal
                    let pages = story []
                    Expect.isSome (alone pages mill) "eight miles"
                    Expect.isNone (alone (story [ way foot kiln ]) kiln) "a way with no length is a few steps"
                    let near = story [ way foot kiln @ [ miles foot kiln 1 Terrain.Open ] ]
                    Expect.isNone (alone near kiln) "twenty minutes"
                    Expect.isNone (alone (story [ [ LifeChanged(heroes.Head, Down) ] ]) mill) "a hero is dying"

                    let down hero = [ LifeChanged(hero, Down); DeathSaveRolled(hero, { Successes = 3; Failures = 0 }) ]

                    Expect.isSome (alone (story [ down heroes.Head ]) mill) "one is carried"
                    Expect.isNone (alone (story [ List.collect down heroes ]) mill) "nobody is on their feet"

                    let met = [ stranger "Hound" Friendly (Some "wolf") foot ]

                    let _, joins =
                        Fixture.apply (Evolve.ofPages (story [ met ])) [ JoinParty(CharacterId "hound", "wolf") ]

                    Expect.isNonEmpty joins "the hound is one of the party"
                    Expect.isSome (alone (story [ met; joins ]) mill) "it goes along"

                    Expect.isNone
                        (alone (story [ met; joins; List.collect down heroes ]) mill)
                        "an animal does not set out alone (#319)"

                    Expect.isNone
                        (alone (story [ [ stranger "Hound" Hostile (Some "wolf") foot ] ]) mill)
                        "a foe is here"

                    Expect.isNone (alone pages vault) "no way they may go"
                }

                test "prisoners do not walk away: not until the party has moved, or nobody is left to hold them (#466)" {
                    let alone pages = Road.alone pages (Evolve.ofPages pages) mill

                    let down hero =
                        [ Damaged(
                              hero,
                              99,
                              Slashing,
                              "a sword",
                              { world.Characters[hero].Hp with
                                  Current = 0 }
                          )
                          LifeChanged(hero, Down)
                          DeathSaveRolled(hero, { Successes = 3; Failures = 0 }) ]

                    let fallen = [ [ stranger "Captor" Hostile (Some "guard") foot ]; List.collect down heroes ]

                    let taken =
                        Expect.wantSome
                            (Aftermath.after (fun _ -> true) 1UL 3 (Evolve.ofPages (story fallen)))
                            "the page after the fall"

                    Expect.isTrue taken.Kind.IsCaptured "a guard takes prisoners"
                    let held = fallen @ [ taken.Events ]
                    Expect.isNone (alone (story held)) "he stands over them"
                    Expect.isNone (alone (story (held @ [ [] ]))) "and still does a page later"

                    let captor = CharacterId "captor"
                    let isFree events why = Expect.isSome (alone (story (held @ [ events ]))) why
                    isFree [ LifeChanged(captor, Dead) ] "he is dead"

                    let goes pages =
                        (PartyMove.press pages (Evolve.ofPages pages) [] [] (LocationId "ledge-cave")).IsSome

                    Expect.isFalse (goes (story held)) "nor to a place near by (#435)"
                    Expect.isTrue (goes (story (held @ [ [ LifeChanged(captor, Dead) ] ]))) "until he is dead"

                    isFree [ AttitudeChanged(captor, Friendly) ] "he was won over"
                    isFree [ CharacterMoved(captor, mill) ] "he left"
                    isFree [ ConditionAdded(captor, Restrained, None) ] "he is tied up"
                    let after pages why = Expect.isSome (alone (story (held @ pages))) why
                    after [ [ went kiln ]; [ went foot ] ] "they got away, and came back"

                    after
                        [ [ AttitudeChanged(captor, Hostile) ]; [ AttitudeChanged(captor, Indifferent) ] ]
                        "they fought him, and he yielded"

                    after [ [ went kiln ] ] "a road leads back from the kiln"

                    Expect.isNone
                        (alone (story (held @ [ [ went kiln; CharacterMoved(captor, kiln) ] ])))
                        "he marched them off"
                }

                test "a short walk is no journey, however many come one after another (#451)" {
                    let to' count = story [ way foot kiln @ [ miles foot kiln count Terrain.Open ] ]

                    let alone pages goal = Road.alone pages (Evolve.ofPages pages) goal
                    Expect.isNone (alone (to' 3) kiln) "three miles, up to a cave"
                    Expect.isSome (alone (to' 4) kiln) "four miles: a road"
                    let rough = story [ way foot kiln @ [ miles foot kiln 3 Terrain.Rough ] ]
                    Expect.isSome (alone rough kiln) "three miles of rough land take two hours"

                    let hut = LocationId "hut"

                    let two =
                        story
                            [ place hut "Hut" :: way foot kiln
                              @ way kiln hut
                              @ [ miles foot kiln 3 Terrain.Open; miles kiln hut 3 Terrain.Open ]
                              [ went kiln; went foot ] ]

                    Expect.isNone (alone two hut) "two short walks"
                }

                test "the rest of a road after a stop is a journey, however short a walk it is (#451)" {
                    let pages = story [ way foot kiln @ [ miles foot kiln 5 Terrain.Open ] ]
                    // Stopped at minute 60 of 100: three miles behind them and two to go.
                    let events, stopped = travelWith (Some StoryDifficulty.Normal) [ 18; 60; 1; 1; 1; 1; 1 ] pages kiln
                    Expect.isTrue (World.isRoadside stopped stopped.PartyLocation) "at the roadside"
                    let pages = pages @ [ page pages.Length events ]
                    let onward = Expect.wantSome (Road.alone pages stopped kiln) "on to the kiln"
                    Expect.isLessThan (Road.marching stopped onward) 61 "a short walk's length"
                    Expect.isGreaterThanOrEqual (Road.marching stopped onward) 30 "half an hour or more"

                    // A path that a page finds there is none of that road (#479).
                    let cave = LocationId "cave"

                    let found =
                        pages
                        @ [ page
                                pages.Length
                                (place cave "Cave" :: way stopped.PartyLocation cave
                                 @ [ miles stopped.PartyLocation cave 3 Terrain.Open ]) ]

                    Expect.isNone (Road.alone found (Evolve.ofPages found) cave) "three miles, up to a cave"
                }

                test "the ways a page made are the ones with no length, once each, and not a stop's own two" {
                    let before = Evolve.ofPages (story [])
                    let camp = LocationId "camp"
                    let after = Evolve.fold before (place camp "Camp" :: way foot camp)

                    Expect.equal
                        (Road.newWays before after |> List.map (fun (from, exit) -> set [ from; exit.To ]))
                        [ set [ foot; camp ] ]
                        "one way"

                    Expect.isEmpty (Road.newWays after after) "an old way stays as it is"
                    let measured = Evolve.fold after [ miles foot camp 2 Terrain.Open ]
                    Expect.isEmpty (Road.newWays before measured) "it has a length"
                    let _, stopped = travel (stopAt80 1) (story []) mill
                    Expect.isEmpty (Road.newWays before stopped) "a roadside"

                    let led = Evolve.fold stopped (place camp "Camp" :: way stopped.PartyLocation camp)
                    Expect.hasLength (Road.newWays stopped led) 1 "but a way that a page found there (#479)"
                }

                test "a new way is at least half as long as the road that joins its ends already (#458)" {
                    // The road from the start to the far end is `near` miles and `far` more.
                    let one, two, start = LocationId "one", LocationId "two", LocationId "start"

                    let world near far =
                        Evolve.fold
                            (Evolve.ofPages (story []))
                            [ yield place start "Start"
                              yield place one "One"
                              yield place two "Two"
                              yield! way start one
                              yield! way one two
                              if near > 0 then
                                  yield miles start one near Terrain.Open
                              if far > 0 then
                                  yield miles one two far Terrain.Open ]

                    let given before made lengths = Road.noShortCuts before (Evolve.fold before made) lengths

                    let long = world 5 33
                    let short = way two start

                    Expect.equal
                        (given long short [ miles start two 9 Terrain.Rough ])
                        [ miles start two 19 Terrain.Rough ]
                        "half of 38 miles, over its own land"

                    Expect.equal
                        (given long short [])
                        [ miles start two 19 Terrain.Open ]
                        "no few steps past a march of days"

                    let asked = [ miles start two 25 Terrain.Open ]
                    Expect.equal (given long short asked) asked "long enough"
                    Expect.equal (given (world 5 4) short []) [ miles start two 5 Terrain.Open ] "half, rounded up"

                    Expect.isEmpty (given (world 1 2) short []) "a stair within a town keeps its few steps"
                    let walk = [ miles start two 1 Terrain.Open ]
                    Expect.equal (given (world 1 2) short walk) walk "and a short walk its mile"
                    Expect.isEmpty (given (world 0 0) short []) "no road between them was measured"

                    let hut = LocationId "hut"
                    let made = place hut "Hut" :: way start hut
                    Expect.isEmpty (given long made []) "nothing joined them before"
                    Expect.isEmpty (Road.noShortCuts long long []) "no new way"
                }

                test "two new ways through a new place are no short cut either (#458)" {
                    let before =
                        Evolve.fold
                            (Evolve.ofPages (story []))
                            [ yield place (LocationId "one") "One"
                              yield place (LocationId "two") "Two"
                              yield! way (LocationId "one") (LocationId "two")
                              yield miles (LocationId "one") (LocationId "two") 30 Terrain.Open ]

                    let gate = LocationId "gate"

                    let after =
                        Evolve.fold
                            before
                            (place gate "Gate" :: way (LocationId "one") gate @ way gate (LocationId "two"))

                    match Road.noShortCuts before after [] with
                    | [ WayMeasured way ] -> Expect.equal way.Miles 15 "the second of them is half the road"
                    | other -> failtest $"%A{other}"
                } ]

          testList
              "a stop"
              [ test "it is a real place on that road, with a way on and back, and the goal is kept" {
                    let pages = story []
                    let before = Evolve.ofPages pages
                    let events, after = travel (stopAt80 1) pages mill
                    let stop = lastStop after
                    Expect.equal stop.Kind RoadKind.Traveller "the first on the table"
                    Expect.equal after.PartyLocation stop.Place "they are there"
                    Expect.equal (after.Going) (Some mill) "going on is to the mill"
                    Expect.equal (minutesBetween before after) 80 "four miles"
                    let exits = after.Locations[stop.Place].Exits |> List.map _.To
                    Expect.equal (Set.ofList exits) (Set.ofList [ foot; mill ]) "both ends"
                    Expect.equal (after.Judged.TryFind stop.Place) (Some false) "no question to ask of it"
                    invariantsHold (Evolve.ofPages pages) after

                    let there = pages @ [ page 1 events ]
                    let _, on = travel [ 20 ] there mill
                    Expect.equal on.PartyLocation mill "going on is not stopped again"
                    Expect.equal (minutesBetween after on) 80 "the other four miles"
                    Expect.isNone (on.Going) "and the journey is over"
                    let _, back = travel [ 20 ] there foot
                    Expect.equal back.PartyLocation foot "nor is turning back"
                }

                test "quiet for a day, and on the same short trip until another road has had a stop" {
                    let first = story []
                    let events, _ = travel (stopAt80 1) first mill
                    let there = first @ [ page 1 events; page 2 [ went mill ] ]
                    let _, soon = travel [ 20 ] there quarry
                    Expect.equal soon.PartyLocation quarry "the same day, another road"

                    let later = there @ [ page 3 [ TimeAdvanced(3 * 1440) ] ]
                    let _, home = travel [ 20 ] later foot
                    Expect.equal home.PartyLocation foot "days later, the same short trip"
                    let _, other = travel [ 20; 80; 1; 1; 1; 1; 1 ] later quarry
                    Expect.equal other.Stops.Length 2 "days later, another road"
                }

                test "each road has one roadside: the next stop there is at the same spot, with no new sight or find" {
                    let first = story []
                    let events, after = travel (stopAt80 1) first mill
                    let spot = (lastStop after).Place

                    let elsewhere =
                        { lastStop after with
                            Place = foot
                            From = mill
                            Next = quarry }

                    let later =
                        first @ [ page 1 events; page 2 [ went mill; RoadStopped elsewhere; TimeAdvanced(3 * 1440) ] ]

                    for roll in 1..24 do
                        let _, again = travelWith None [ 20; 10; 1; roll; 1; 1 ] later foot
                        let stop = lastStop again
                        Expect.equal stop.Place spot "the same spot"
                        Expect.equal again.Locations.Count after.Locations.Count "no new place"

                        Expect.isFalse
                            (stop.Kind.IsSight || stop.Kind.IsFind || stop.Kind.IsTraveller)
                            "nor the last kind"
                }

                test "after nights on the road the stop's hour counts them" {
                    let pages = story [ way foot kiln @ [ miles foot kiln 48 Terrain.Open ] ]
                    // The first two half days are quiet, the third (hours 8 to 12 of the march) stops them.
                    let _, after = travel [ 1; 1; 1; 1; 20; 60; 1; 1; 1 ] pages kiln
                    let stop = lastStop after
                    Expect.equal stop.At after.Clock "now"
                    Expect.equal (sinceCamp after) 60 "nine hours and a night"
                    Expect.equal after.Going (Some kiln) "still going"
                    Expect.isNone (Evolve.fold after [ went kiln ]).Going "until they move"
                }

                test "the people met there go on after a day, along the road; foes, helpless ones and debtors stay" {
                    let first = story []
                    let events, after = travel (stopAt80 1) first mill
                    let spot = (lastStop after).Place

                    let owed =
                        PromiseMade
                            { Id = PromiseId "debtor-1"
                              From = CharacterId "debtor"
                              Amount = 2
                              Item = None
                              For = "the wheel"
                              Made = after.Clock
                              Open = true }

                    let met =
                        [ stranger "Tinker" Friendly None spot
                          stranger "Debtor" Friendly None spot
                          stranger "Hound" Hostile (Some "wolf") spot
                          owed
                          DescriptionUpdated(Location spot, "a cart on a broken wheel")
                          went mill ]

                    let whereAfter minutes =
                        let pages = first @ [ page 1 events; page 2 met; page 3 [ TimeAdvanced minutes ] ]
                        let _, later = travel [ 1 ] pages foot
                        let at name = later.Characters[CharacterId name].Location
                        [ at "tinker"; at "debtor"; at "hound" ], later.Locations[spot].Description

                    Expect.equal (whereAfter 60) ([ spot; spot; spot ], "a cart on a broken wheel") "the same day"

                    Expect.equal
                        (whereAfter (30 * 60))
                        ([ spot; spot; spot ], "a cart on a broken wheel")
                        "a day and a night slept out"

                    Expect.equal
                        (whereAfter (2 * 1440))
                        ([ mill; spot; spot ], "a road through open country")
                        "two days later"
                }

                test "a friend told to wait at a roadside is there for as long as it takes (#604)" {
                    let first = story []
                    let events, after = travel (stopAt80 1) first mill
                    let spot = (lastStop after).Place
                    let friend = stranger "Tobin" Friendly None spot
                    let here = Evolve.fold after [ friend; stranger "Tinker" Friendly None spot ]
                    let told = Escorted.toldToWait here "Mira tells Tobin to wait here with the cart."
                    Expect.equal told [ WaitSet(CharacterId "tobin", Some spot) ] "he alone"

                    let pages =
                        first
                        @ [ page 1 events
                            page 2 ([ friend; stranger "Tinker" Friendly None spot ] @ told @ [ went mill ])
                            page 3 [ TimeAdvanced(9 * 1440) ] ]

                    let _, later = travel [ 1; 1; 1; 1 ] pages foot
                    Expect.equal later.Characters[CharacterId "tobin"].Location spot "nine days later"
                    Expect.equal later.Characters[CharacterId "tinker"].Location mill "the tinker has gone on"

                    let back = Evolve.fold (Evolve.ofPages pages) [ went spot ]
                    Expect.isFalse (Escorted.isWaiting back back.Characters[CharacterId "tobin"]) "until they are back"
                }

                test "a companion left at a roadside is found on the way home, and gone back to by his name (#582)" {
                    let first = story []
                    let events, after = travel (stopAt80 1) first mill
                    let spot = (lastStop after).Place
                    let tam = CharacterId "old-tam"

                    let companion =
                        { after.Characters[tam] with
                            Kind = PlayerCharacter
                            Class = Some "fighter"
                            Joined = Some after.Clock
                            Location = spot }

                    let pages =
                        first
                        @ [ page 1 (events @ [ CompanionJoined companion ])
                            page 2 [ WaitSet(tam, Some spot); went mill; TimeAdvanced(2 * 1440) ] ]

                    let world = Evolve.ofPages pages
                    Expect.isTrue (World.isAway world world.Characters[tam]) "away"
                    let _, home = travel [ 1; 1; 1; 1 ] pages foot
                    Expect.equal home.PartyLocation foot "home"
                    Expect.isTrue (List.contains tam home.Party) "with him"

                    Expect.equal (PartyMove.goingFor pages world "We go back to Tam.") (Some spot) "to him"
                    Expect.equal (PartyMove.goingFor pages world "We go back to Old Tam.") (Some spot) "his name"
                    Expect.isNone (PartyMove.goingFor pages world "We ask about Old Tam.") "only spoken of"

                    Expect.isNone
                        (PartyMove.goingFor pages world "We go back to Cliff Foot and give the compass to Tam.")
                        "a second act"

                    let visited = pages |> Seq.collect _.Events |> Evolve.visited
                    let seen = PlayersView.seenOnMap pages world
                    Expect.isOk (Travel.maySetOut seen visited spot) "the button's rules let them"
                    let journey = Expect.wantSome (Road.alone pages world spot) "a journey"
                    let back = Evolve.fold world (Road.travel (dice nothing) None pages world journey)
                    Expect.equal back.PartyLocation spot "there"
                    Expect.isTrue (List.contains tam back.Party) "together"
                }

                test "a place made beside the spot is joined to the rest of the map by it" {
                    let first = story []
                    let events, after = travel (stopAt80 1) first mill
                    let spot = (lastStop after).Place
                    let camp = LocationId "tinker-camp"
                    let made = place camp "Tinker Camp" :: way spot camp @ [ went camp ]
                    let pages = first @ [ page 1 events; page 2 made ]
                    Expect.equal (pathFrom pages foot) (Some [ spot; foot ]) "back"
                    Expect.equal (pathFrom pages mill) (Some [ spot; mill ]) "and on"

                    Expect.equal
                        (pathFrom (pages @ [ page 3 [ went foot ] ]) mill)
                        (Some [ mill ])
                        "the road is one way"
                }

                test "a name the players do not know is not in the roadside's" {
                    let pages = story [] @ [ withSecret; page 2 [ went mill ] ]
                    let world = Evolve.ofPages pages
                    let journey: Road.Journey = { Goal = kiln; Path = [ secret ] }

                    let after =
                        Evolve.fold world (Road.travel (dice (20 :: 40 :: List.replicate 9 1)) None pages world journey)

                    let spot = after.Locations[(lastStop after).Place]
                    Expect.equal spot.Name "Roadside near Mill" "the one they know"

                    Expect.isFalse
                        (spot.Exits |> List.exists (fun exit -> exit.Label.Contains "Spire"))
                        "nor on its ways"
                }

                test "none with a hero down, none on a journey under half an hour" {
                    let down = story [ [ LifeChanged(heroes.Head, Down) ] ]
                    let _, after = travel (stopAt80 1) down mill
                    Expect.isEmpty after.Stops "a hero is down"
                    let near = story [ way foot kiln @ [ miles foot kiln 1 Terrain.Open ] ]
                    let _, after = travel (stopAt80 1) near kiln
                    Expect.isEmpty after.Stops "twenty minutes"
                }

                test "a row of the table is told: its people wait there, and no row comes twice while another is left" {
                    let events, after = travel (stopAt80 1) (story []) mill
                    let stop = lastStop after
                    let rowOf id = Tables.OnTheRoad.met |> List.find (fun row -> Some row.Id = id)
                    let row = rowOf stop.Row
                    Expect.equal row.Kind Tables.Rows.MetKind.Traveller "a traveller's"

                    let met =
                        after.Characters.Values |> Seq.filter (fun person -> person.Location = stop.Place) |> Seq.toList

                    let people = met |> List.filter (fun person -> not (List.contains person.Id after.Party))
                    Expect.equal people.Length row.People.Length "its people"
                    Expect.all people (fun person -> person.Attitude = Indifferent) "nobody's friend or foe yet"

                    Expect.all
                        people
                        (fun person -> World.itemsHeldBy person.Id after |> List.isEmpty)
                        "with no weapon in hand"

                    let rows =
                        [ for first in 1..60 ->
                              let _, again =
                                  travel
                                      [ 20; 80; 1; 1; first; 1; 1 ]
                                      (story [] @ [ page 1 [ went mill; RoadStopped stop; TimeAdvanced(5 * 1440) ] ])
                                      quarry

                              (lastStop again).Row ]

                    Expect.isFalse (rows |> List.contains stop.Row) "not told twice"
                    Expect.isNonEmpty events "it happened"
                }

                test "weather and threats keep code's own words, and news that names a place has a row with room for it" {
                    for kind in 1..44 do
                        let _, after = travel (stopAt80 kind) (story []) mill
                        let stop = lastStop after

                        let row =
                            stop.Row
                            |> Option.map (fun id -> Tables.OnTheRoad.met |> List.find (fun row -> row.Id = id))

                        match stop.Kind with
                        | RoadKind.Weather
                        | RoadKind.Threat -> Expect.isNone row "none"
                        | RoadKind.News about ->
                            Expect.equal (row.Value.Text.Contains "{place}") about.IsSome "room for the name"
                        | _ -> Expect.isSome row "a row"
                }

                test "everybody on the table can be called something short" {
                    for row in Tables.OnTheRoad.met do
                        for met in row.People do
                            let called = Road.calledBy met.Look
                            Expect.isTrue (called.Length > 2 && called.Split(' ').Length <= 5) $"{met.Look} -> {called}"

                    Expect.equal
                        (Road.calledBy "a hawk catcher with a scratched face")
                        "Hawk Catcher"
                        "the look is cut off"
                }

                test "how often: about one short journey in seven, and one in four of a day's" {
                    let share length =
                        let pages = story [ way foot kiln @ [ miles foot kiln length Terrain.Open ] ]
                        let world = Evolve.ofPages pages
                        let journey = (journeyFrom pages kiln).Value

                        [ 1UL .. 1000UL ]
                        |> List.filter (fun seed ->
                            let rng = Rng.forPageMixed seed 3
                            Road.travel rng None pages world journey |> List.exists _.IsRoadStopped)
                        |> List.length

                    Expect.isTrue (abs (share 6 - 150) < 40) "two hours: 15%"
                    Expect.isTrue (abs (share 24 - 278) < 50) "a day: 28%"
                }

                test "rough land and an enemy at an end each make a stop likelier by one" {
                    let _, open' = travel [ 17; 80; 1; 1 ] (story []) mill
                    Expect.isEmpty open'.Stops "17 is not enough on an open road"
                    let _, rough = travel [ 17; 80; 1; 1; 1; 1; 1 ] (been [ mill ]) quarry
                    Expect.equal rough.Stops.Length 1 "it is on rough land"
                    let wolfHere = story [ [ AttitudeChanged(CharacterId "wolf", Hostile) ] ]
                    let _, enemy = travel [ 17; 80; 1; 1 ] wolfHere mill
                    Expect.equal enemy.Stops.Length 1 "and near an enemy"

                    let bound =
                        story
                            [ [ AttitudeChanged(CharacterId "wolf", Hostile)
                                TagSet(Character(CharacterId "wolf"), "captive") ] ]

                    let _, captive = travel [ 17; 80; 1; 1 ] bound mill
                    Expect.isEmpty captive.Stops "a captive is no danger"
                } ]

          testList
              "what it is"
              [ test "a threat: Hostile foes within #286's limit, warned of before they can strike" {
                    let pages = story []

                    for difficulty, most in
                        [ StoryDifficulty.Gentle, 1; StoryDifficulty.Normal, 2; StoryDifficulty.Hard, 3 ] do
                        for choice in 1..2 do
                            let table = if difficulty = StoryDifficulty.Gentle then 42 else 43
                            // The foes are picked before the kind, so that a road where none is fair has no threat.
                            let events, after = travelWith (Some difficulty) [ 18; 80; choice; table ] pages mill
                            Expect.equal (lastStop after).Kind RoadKind.Threat "a threat"
                            let foes = Encounter.foesAt after after.PartyLocation
                            Expect.isTrue (foes.Length >= 1 && foes.Length <= most) "so many at the most"
                            Expect.isLessThanOrEqual (foes |> List.sumBy Encounter.xp) (Dangers.limit after) "fair"
                            Expect.isNone after.Combat "no fight yet"
                            Expect.isNone after.Notebook.Danger "nor a warning code made up"

                            match Dangers.question (pages @ [ page 1 events ]) with
                            | Some(Dangers.Threatens foe) ->
                                Expect.equal foe.Location after.PartyLocation "#286 asks about it"
                            | other -> failwithf "%A" other

                            invariantsHold (Evolve.ofPages pages) after
                }

                test "a stronger party meets more: one at Gentle, two at Normal, three at Hard" {
                    let strong = story [ [ for hero in heroes -> LevelGained(hero, 5, (mira' world).Hp) ] ]

                    for difficulty, count in
                        [ StoryDifficulty.Gentle, 1; StoryDifficulty.Normal, 2; StoryDifficulty.Hard, 3 ] do
                        let _, after = travelWith (Some difficulty) [ 18; 80; 1; 42 ] strong mill
                        let stop = lastStop after
                        Expect.equal stop.Kind RoadKind.Threat "a threat"
                        Expect.equal (Encounter.foesAt after stop.Place).Length count "so many"
                }

                test "an enemy at an end of the road doubles the threat's share" {
                    let threats pages =
                        [ for roll in 1..46 do
                              let _, after = travel [ 18; 80; 1; roll ] pages mill

                              if (lastStop after).Kind.IsThreat then
                                  roll ]

                    let quiet = threats (story [])
                    Expect.equal quiet [ 41..44 ] "four parts in 44"
                    let enemy = threats (story [ [ AttitudeChanged(CharacterId "wolf", Hostile) ] ])
                    Expect.equal enemy [ 41..46 ] "eight in 48"
                }

                test "no threat between two safe places, nor just after a fight" {
                    let kinds pages =
                        [ for roll in 1..60 ->
                              let _, after = travelWith None [ 18; 80; 1; roll ] pages mill
                              (lastStop after).Kind ]

                    Expect.exists (kinds (story [])) _.IsThreat "there can be one"

                    let safe = story [ [ PlaceJudged(foot, true); PlaceJudged(mill, true) ] ]
                    Expect.all (kinds safe) (_.IsThreat >> not) "a safe road"
                    let fought = story [] @ [ { page 1 [] with Round = Some 1 } ]
                    Expect.all (kinds fought) (_.IsThreat >> not) "just after a fight"
                }

                test "news names a place they have not been to, never one behind a hidden way" {
                    let named =
                        [ for index in 1..5 ->
                              let _, after = travel [ 18; 80; 1; 13; index ] (story []) mill

                              match (lastStop after).Kind with
                              | RoadKind.News about -> about
                              | other -> failwithf "%A" other ]

                    Expect.all named Option.isSome "a place"

                    Expect.isFalse
                        (named |> List.exists (fun about -> about = Some den || about = Some vault))
                        "not hidden"

                    Expect.isFalse (named |> List.contains (Some mill)) "nor where they are going"
                }

                test "news never names a place the players do not know of, nor where the act turns" {
                    let named (pages: Page list) =
                        [ for index in 1..4 ->
                              let _, after = travel [ 18; 80; 1; 13; index ] pages mill

                              match (lastStop after).Kind with
                              | RoadKind.News about -> about
                              | other -> failwithf "%A" other ]
                        |> Set.ofList

                    let both = Set.ofList [ Some quarry; Some kiln ]
                    Expect.equal (named (story [])) both "the two at the end of a road"
                    Expect.equal (named (story [] @ [ withSecret ])) both "not the arc's own"

                    let turns entity extra =
                        named (
                            story []
                            @ [ { page 1 extra with
                                    Arced = Some [ ArcDrafted(turningOn entity) ] } ]
                        )

                    Expect.equal (turns (Location kiln) []) (Set.singleton (Some quarry)) "the place itself"
                    let someone = stranger "Kilner" Indifferent None kiln

                    Expect.equal
                        (turns (Character(CharacterId "kilner")) [ someone ])
                        (Set.singleton (Some quarry))
                        "a person there"

                    let thing =
                        ItemCreated
                            { (world.Items.Values |> Seq.head) with
                                Id = ItemId "seal"
                                Name = "Seal"
                                Holder = HeldBy(CharacterId "kilner") }

                    Expect.equal
                        (turns (Item(ItemId "seal")) [ someone; thing ])
                        (Set.singleton (Some quarry))
                        "a thing they hold"
                }

                testProperty
                    "whatever the dice, the world is sound and the party is on its way or there"
                    (fun (seed: uint64) ->
                        let pages = been [ mill; quarry; kiln ]
                        let world = Evolve.ofPages pages
                        let journey = (journeyFrom pages foot).Value
                        let after = Evolve.fold world (Road.travel (Rng.seeded seed) None pages world journey)

                        Invariants.check world after = []
                        && (after.PartyLocation = foot && after.Stops.IsEmpty
                            || World.isRoadside after after.PartyLocation && after.Going = Some foot)) ]

          testList
              "a ride"
              [ let arrivedAtHub = story [ [ HubJudged(mill, true); went mill ] ]

                let offered rolls pages waiting = Road.ride (dice rolls) pages waiting (Evolve.ofPages pages)

                test "offered when they come to a place with work, one time in four, and only then" {
                    Expect.isNonEmpty (offered [ 1 ] arrivedAtHub Set.empty) "a one"
                    Expect.isEmpty (offered [ 2 ] arrivedAtHub Set.empty) "not a one"
                    Expect.isEmpty (offered [ 1 ] (arrivedAtHub @ [ page 2 [] ]) Set.empty) "they had been there a page"
                    Expect.isEmpty (offered [ 1 ] (been [ mill ]) Set.empty) "no work there"
                }

                test "a traveller on the road offers one, one time in two" {
                    let first = story []
                    let events, _ = travel (stopAt80 1) first mill
                    let met = first @ [ page 1 events ]
                    Expect.isNonEmpty (offered [ 1; 2; 1 ] met Set.empty) "a one"
                    Expect.isEmpty (offered [ 2 ] met Set.empty) "a two"
                    let back = met @ [ page 2 [ went mill ]; page 3 [ went (lastStop (Evolve.ofPages met)).Place ] ]
                    Expect.isEmpty (offered [ 1; 2; 1 ] back Set.empty) "not on coming back to the spot"
                }

                test "a place the players do not know of only if something waits there" {
                    let pages = story [ [ HubJudged(mill, true) ] ] @ [ withSecret; page 2 [ went mill ] ]

                    let toward waiting =
                        [ for index in 1..4 do
                              for event in offered [ 1; 2; index ] pages waiting do
                                  match event with
                                  | RideOffered ride -> ride.Toward
                                  | _ -> () ]

                    Expect.isFalse (toward Set.empty |> List.contains secret) "never by chance"
                    Expect.isTrue (toward (Set.singleton secret) |> List.contains secret) "a carter goes there"
                }

                test "to a place they have not been to; to where something waits, half the time" {
                    let toward dice =
                        offered dice arrivedAtHub (Set.singleton kiln)
                        |> List.map (function
                            | RideOffered ride -> ride.Toward
                            | other -> failwithf "%A" other)

                    Expect.equal (toward [ 1; 1; 1 ]) [ kiln ] "one that waits"
                    let any = [ for index in 1..4 -> toward [ 1; 2; index ] ] |> List.concat |> Set.ofList

                    Expect.equal
                        any
                        (Set.ofList [ quarry; kiln ])
                        "any at the end of a road: not a cave by the beach, nor hidden or locked"
                }

                test "it stands until they leave, costs whole gold or a hand, and goes the whole way" {
                    let pages = arrivedAtHub @ [ page 2 [ RideOffered { Toward = kiln; Fare = 1 } ]; page 3 [] ]
                    let world = Evolve.ofPages pages
                    Expect.isSome world.Ride "it waits"
                    let board payer = Road.board (Rng.fixedRolls [ 1 ]) pages world payer
                    let paid = Evolve.fold world (Expect.wantOk (board (Some heroes.Head)) "paid")
                    Expect.equal paid.PartyLocation kiln "past the quarry"
                    Expect.equal paid.Passed (Set.singleton quarry) "seen from the cart"
                    Expect.equal (mira' paid).Purse ((mira' world).Purse - 1) "1 gold"
                    let worked = Evolve.fold world (Expect.wantOk (board None) "a hand with the load")
                    Expect.equal (mira' worked).Purse (mira' world).Purse "for nothing"
                    Expect.isNone worked.Ride "taken"
                    Expect.isNone (Evolve.fold world [ went foot ]).Ride "gone when they leave"

                    let poor = Evolve.fold world [ GoldChanged(heroes.Head, -(mira' world).Purse) ]
                    Expect.isError (Road.board (Rng.fixedRolls [ 1 ]) pages poor (Some heroes.Head)) "cannot pay"
                    let fallen = Evolve.fold world [ LifeChanged(heroes.Head, Dead) ]
                    Expect.isError (Road.board (Rng.fixedRolls [ 1 ]) pages fallen (Some heroes.Head)) "nor the dead"
                    Expect.isError (Road.board (Rng.fixedRolls [ 1 ]) pages { world with Ride = None } None) "no ride"
                } ]

          testList
              "what the questions say"
              [ let odds pairs = Some(Map pairs)

                test "the length with the most odds over both orders; none is a few steps" {
                    let leaning word share = odds [ word, share; "WALK", 1.0 - share ]
                    Expect.equal (Road.stretch [ leaning "ROAD" 0.9; leaning "ROAD" 0.4 ]) Road.Stretch.Road "together"
                    Expect.equal (Road.stretch [ leaning "DAYS" 0.9; None ]) Road.Stretch.Steps "an order is missing"

                    Expect.equal
                        (Road.land [ odds [ "YES", 0.9; "NO", 0.1 ]; odds [ "YES", 0.4; "NO", 0.6 ] ])
                        Terrain.Rough
                        "rough"

                    Expect.equal (Road.land [ None; None ]) Terrain.Open "not known"
                }

                test "code rolls the miles of each length" {
                    let all stretch =
                        [ for seed in 1UL .. 500UL -> Road.miles (Rng.seeded seed) stretch ]
                        |> List.distinct
                        |> List.sort

                    Expect.equal (all Road.Stretch.Steps) [ None ] "a short walk"
                    Expect.equal (all Road.Stretch.Walk) [ Some 1; Some 2; Some 3 ] "up to an hour"
                    Expect.equal (all Road.Stretch.Road) [ for miles in 4..10 -> Some miles ] "hours"
                    let days = all Road.Stretch.Days
                    Expect.equal (List.head days, List.last days) (Some 22, Some 44) "a night on the way or more"
                } ]

          test "a roadside begins no chapter" {
              let turns = [ []; []; [] ]
              let pages = story turns
              let events, after = travel (stopAt80 1) pages mill
              Expect.isNonEmpty after.Stops "stopped"
              Expect.equal (Chapters.ofPages (pages @ [ page 4 events ])).Length 1 "still the first"
              Expect.equal (Chapters.ofPages (pages @ [ page 4 [ went mill ] ])).Length 2 "the mill begins one"
          }

          test
              "the next book keeps the roads, their stops and a week's road between; a book that ended at a stop leaves from its road's end, never one the players do not know" {
              let first = story []
              let events, after = travel (stopAt80 1) first mill
              let spot = (lastStop after).Place

              let pages =
                  first
                  @ [ { page 1 events with
                          Arced =
                              Some
                                  [ ArcDrafted
                                        { turningOn (Location kiln) with
                                            Closed = None
                                            Truth = None }
                                    BookClosed 1 ] } ]

              let sequel = Expect.wantOk (Sequel.ofBook "The Road" pages) "a sequel"
              let begun = Sequel.startingAt (Sequel.wayside sequel) sequel
              let next = begun.World
              Expect.equal (Evolve.fold Evolve.empty begun.Setup) next "fold is state"
              Expect.equal (next.Stops |> List.map _.Place) [ spot ] "the stop"
              Expect.isTrue (World.isRoadside next spot) "is still beside the road"
              let opened = [ page 0 begun.Setup ]
              Expect.equal (pathFrom opened foot |> Option.map List.head) (Some foot) "home by the foot"

              let secretEnd =
                  { sequel with
                      Secrets = Set.singleton (Location(sequel.World.Locations[spot].Exits.Head.To)) }

              let begun = (Sequel.startingAt (Sequel.wayside secretEnd) secretEnd).World
              let back = begun.Locations[begun.PartyLocation].Exits |> List.map _.To
              Expect.equal back [ sequel.World.Locations[spot].Exits[1].To ] "by the end they know"
              let miles = next.Ways |> List.find (fun way -> way.Joins next.PartyLocation foot) |> _.Miles
              Expect.equal (Srd.travelMinutes miles Pace.Normal Terrain.Open / 1440) 6 "the seventh day"
          }

          test "somebody goes with the party only as an open quest gives it to bring them, by name (#483)" {
              let along title goal status attitude =
                  let quest =
                      { Id = QuestId "job"
                        Title = title
                        Goal = goal
                        Notes = []
                        Status = status }

                  let pages = story [ [ went mill ]; [ stranger "The Weaver" attitude None mill; QuestStarted quest ] ]

                  Evolve.ofPages pages |> Escorted.along |> List.map _.Name

              let open' title goal = along title goal Active Indifferent

              for title, goal in
                  [ "A Slow Walk", "Escort the weaver to Kiln."
                    "Escort the Weaver", "She fears the road."
                    "Home", "Bring the weaver safely to Quarry"
                    "Home", "Walk the weaver home."
                    "From Mill", "Take the Weaver to Kiln from Mill" ] do
                  Expect.equal (open' title goal) [ "The Weaver" ] goal

              for title, goal in
                  [ "A Letter", "Bring the weaver the letter."
                    "Justice", "Bring the weaver to justice."
                    "A Favour", "Help the weaver to move the crate."
                    "A Daughter", "Escort the weaver's daughter to Kiln."
                    "A Potter", "Escort the potter to Kiln."
                    "Here Already", "Escort the weaver to the Mill." ] do
                  Expect.equal (open' title goal) [] goal

              // The people of the road are called by their look ("Cheerful Weaver").
              let called names =
                  let job =
                      QuestStarted
                          { Id = QuestId "job"
                            Title = "A Slow Walk"
                            Goal = "Escort the weaver, who waits at Mill, to Kiln."
                            Notes = []
                            Status = Active }

                  story [ went mill :: job :: [ for name in names -> stranger name Indifferent None mill ] ]
                  |> Evolve.ofPages
                  |> Escorted.along
                  |> List.map _.Name

              Expect.equal (called [ "Cheerful Weaver"; "Old Potter" ]) [ "Cheerful Weaver" ] "by what they are"
              Expect.equal (called [ "Cheerful Weaver"; "Other Weaver" ]) [] "which of the two?"

              let goal = "Escort the weaver to Kiln."
              Expect.equal (along "Done" goal (Completed "there") Indifferent) [] "the job is over"
              Expect.equal (along "Foe" goal Active Hostile) [] "a foe is not led"
          }

          test "whom the party escorts goes along on a walk and in a flight, unless held, down or told to wait (#604)" {
              let job =
                  QuestStarted
                      { Id = QuestId "job"
                        Title = "A Slow Walk"
                        Goal = "Escort the weaver to Kiln."
                        Notes = []
                        Status = Active }

              let weaver = CharacterId "weaver"

              let start =
                  Evolve.ofPages (
                      story [ [ stranger "Weaver" Indifferent None foot; stranger "Potter" Friendly None foot; job ] ]
                  )

              let walked events =
                  let after, _ = apply (Evolve.fold start events) [ MoveParty mill ]
                  Expect.equal after.PartyLocation mill "the party walks"
                  Expect.equal after.Characters[CharacterId "potter"].Location foot "the potter stays"
                  after.Characters[weaver].Location

              Expect.equal (walked []) mill "she walks with them"
              Expect.equal (walked [ ConditionAdded(weaver, Restrained, None) ]) foot "held"
              Expect.equal (walked [ ConditionAdded(weaver, Unconscious, None) ]) foot "senseless"
              Expect.equal (walked [ LifeChanged(weaver, Down) ]) foot "down"
              Expect.equal (walked (Escorted.toldToWait start "The weaver waits here.")) foot "told to wait"

              let fled = Evolve.fold start (Road.gotAway start mill)
              Expect.equal fled.Characters[weaver].Location mill "she runs with them"

              // The answer may say itself where she goes.
              let context =
                  { Decide.unchecked (dice [ 1 ]) with
                      Denials = Some(Denials.ofPage start []) }

              let own =
                  Decide.applyInOrder context start [ MoveParty mill; MoveCharacter(weaver, Place(Id.location foot)) ]

              Expect.isEmpty own.Rejected "allowed"
              Expect.equal own.World.Characters[weaver].Location foot "the answer leaves her"
              Expect.isFalse (own.Events |> List.contains (CharacterMoved(weaver, mill))) "she never went"
          }

          test "who stays, who goes and who is only named is told apart (#604)" {
              let start = Evolve.ofPages (story [ [ stranger "Tobin" Friendly None foot ] ])
              let tobin = CharacterId "tobin"
              let waiting = Evolve.fold start [ WaitSet(tobin, Some foot) ]
              let wrong world expected = List.filter (fun words -> Escorted.toldToWait world words <> expected)

              // The party waits, for him or with him.
              Expect.equal
                  (wrong
                      start
                      []
                      [ "Wait until Tobin is ready, then go to Kiln."
                        "Stay here with Tobin tonight."
                        "Wait here until Tobin wakes."
                        "Tobin, we stay here tonight."
                        "We thank Tobin and stay here for the night."
                        "I tell Tobin I'll wait here."
                        "We leave the mill with Tobin close behind."
                        "We leave with Tobin right behind us." ])
                  []
                  "nobody told to wait"

              Expect.equal
                  (wrong
                      waiting
                      []
                      [ "We leave Tobin and follow the path into the woods."
                        "We leave the horses with Tobin and go into the barn."
                        "Let's leave Tobin to rest."
                        "We nod to Tobin and follow the tracks."
                        "Mira follows the river along to Tobin."
                        "Let's ask Tobin about the mill." ])
                  []
                  "nobody fetched"

              let still = "Tobin waits while we follow the tracks."

              Expect.isFalse
                  (Escorted.toldToWait waiting still |> List.contains (WaitSet(tobin, None)))
                  "he waits, they go"

              Expect.equal
                  (wrong
                      waiting
                      [ WaitSet(tobin, None) ]
                      [ "Come with us, Tobin."
                        "We ask Tobin to come."
                        "Tobin follows us."
                        "We leave with Tobin."
                        "We take Tobin to Kiln and tell him to rest there."
                        "Let's go, Tobin!" ])
                  []
                  "fetched"
          }

          test "whom the player's words tell to wait, and whom they fetch (#604)" {
              let start =
                  Evolve.ofPages (
                      story
                          [ [ stranger "Cheerful Weaver" Indifferent None foot; stranger "Tobin" Friendly None foot ] ]
                  )

              let told words =
                  Escorted.toldToWait start words
                  |> List.map (function
                      | WaitSet(who, Some _) -> Id.character who
                      | other -> string other)

              for words in
                  [ "The weaver waits here."
                    "Mira tells the weaver to stay here."
                    "We leave the weaver here and go on."
                    "We go to Kiln, and the weaver waits here."
                    "They leave the cheerful weaver behind."
                    "They leave behind the weaver."
                    "Weaver, wait for us."
                    "The weaver waits here until we come back."
                    "We are off. Ready? The weaver waits here."
                    "Wait here, weaver." ] do
                  Expect.equal (told words) [ "cheerful-weaver" ] words

              for words in
                  [ "We go on with the weaver."
                    "Mira waits for the weaver."
                    "We stay close to the weaver."
                    "Weaver, stay close."
                    "Stay behind me, weaver!"
                    "Tell the weaver to stay with us."
                    "We won't leave the weaver here."
                    "Don't leave the weaver behind."
                    "The weaver cannot stay here."
                    "We leave here with the weaver."
                    "I tell the weaver we wait for nobody."
                    "Wait, weaver, come with us!"
                    "The weaver stays with us at the inn."
                    "We take the weaver to Kiln and leave her there."
                    "We take the weaver to Kiln and tell her to wait there."
                    "We bring the weaver to Kiln and ask the weaver to wait for us."
                    "Mira says she will stay here on watch."
                    "We stay here for the night with the weaver."
                    "They leave the mill with the weaver."
                    "Wait here for the potter."
                    "Should the weaver stay here?"
                    "Mira asks Tobin: does the weaver wait here?"
                    "The weaver should stay here, Mira thinks."
                    "If the weaver stays here, the wolves will get her." ] do
                  Expect.equal (told words) [] words

              let waiting = Evolve.fold start [ WaitSet(CharacterId "tobin", Some foot) ]

              Expect.equal
                  (Escorted.toldToWait waiting "Tobin, come along!")
                  [ WaitSet(CharacterId "tobin", None) ]
                  "fetched"

              for words in
                  [ "We thank Tobin."
                    "Mira talks with Tobin."
                    "Mira sees Tobin and waves."
                    "Mira takes Tobin's hand."
                    "Mira brings Tobin a cup of water."
                    "Shall we take Tobin along?"
                    "If Tobin comes with us, we are slow."
                    "We don't take Tobin with us." ] do
                  Expect.isEmpty (Escorted.toldToWait waiting words) words

              for words in
                  [ "We escort Tobin to Kiln."
                    "We take Tobin to Kiln."
                    "Mira brings Tobin along."
                    "Take Tobin and go on to Kiln."
                    "Mira walks Tobin home."
                    "Tobin, let's go!"
                    "Mira tells Tobin to follow them." ] do
                  Expect.equal (Escorted.toldToWait waiting words) [ WaitSet(CharacterId "tobin", None) ] words

              Expect.hasLength (Escorted.toldToWait waiting "We set out with Tobin.") 1 "fetched too"

              // Beside the party, it holds for the line after it: "wait here", then "we go into the barn". Then it is over, and
              // what a member does "while" it lasts is over with its page. Elsewhere it holds until the party is back.
              let ends said pages moved =
                  let told =
                      { page 1 [ WaitSet(CharacterId "tobin", Some foot) ] with
                          Input = said }

                  let later = [ for number in 2..pages -> page number [] ]

                  Escorted.waitsOver (told :: later) (Evolve.fold waiting moved)
                  |> List.contains (WaitSet(CharacterId "tobin", None))

              Expect.isFalse (ends "Tobin, wait here." 1 []) "the next line may be the walk itself"
              Expect.isTrue (ends "Tobin, wait here." 2 []) "a page later the party is still beside him"
              Expect.isTrue (ends "Tobin waits here while Mira looks into the barn." 1 []) "she has looked"
              Expect.isFalse (ends "Tobin waits here while we look into the barn." 1 []) "nobody has gone yet"
              Expect.isFalse (ends "Tobin, wait here." 9 [ PartyMoved(mill, start.Party) ]) "they are away"

              // By the first name of two.
              let hilde = Evolve.fold start [ stranger "Hilde Marsh" Friendly None foot ]
              Expect.hasLength (Escorted.toldToWait hilde "Hilde, wait here.") 1 "Hilde"

              let person = hilde.Characters[CharacterId "hilde-marsh"]
              Expect.isTrue (Escorted.partsThere person "We walk Hilde home and say goodbye.") "she comes along to it"
              Expect.isFalse (Escorted.partsThere person "We leave Hilde here and walk to the mill.") "she is left here"
          }

          test "whom the party has the job of bringing is stopped with it, and arrives with it; others stay (#483)" {
              let job =
                  QuestStarted
                      { Id = QuestId "job"
                        Title = "A Slow Walk"
                        Goal = "Escort the weaver to Mill."
                        Notes = []
                        Status = Active }

              let pages =
                  story [ [ stranger "Weaver" Indifferent None foot; stranger "Potter" Friendly None foot; job ] ]

              let at name (world: World) = world.Characters[CharacterId name].Location
              let events, stopped = travel (stopAt80 1) pages mill
              Expect.isTrue (World.isRoadside stopped stopped.PartyLocation) "stopped"
              Expect.equal (at "weaver" stopped) stopped.PartyLocation "at the roadside too"
              Expect.equal (at "potter" stopped) foot "he stayed"

              let _, there = travel nothing (pages @ [ page 2 events ]) mill
              Expect.equal there.PartyLocation mill "they arrive"
              Expect.equal (at "weaver" there) mill "with her"
              Expect.isEmpty (Escorted.along there) "and the walk is over"
          }
          test "a companion who waits on the way is taken along, and one at its end has slept the nights too (#582)" {
              let tam = CharacterId "old-tam"

              let waitingAt place =
                  let companion =
                      { world.Characters[tam] with
                          Kind = PlayerCharacter
                          Class = Some "fighter"
                          Joined = Some world.Clock }

                  let hurt =
                      Damaged(
                          tam,
                          1,
                          Piercing,
                          "an arrow",
                          { companion.Hp with
                              Current = companion.Hp.Max - 1 }
                      )

                  been [ mill; quarry; kiln; quarry; mill; foot ]
                  @ [ page 7 [ CompanionJoined companion; hurt; CharacterMoved(tam, place); went foot ] ]

              for place, goal in [ mill, quarry; kiln, kiln ] do
                  let pages = waitingAt place
                  Expect.isTrue (World.isAway (Evolve.ofPages pages) (Evolve.ofPages pages).Characters[tam]) "away"
                  let events, after = travel (List.replicate 12 1) pages goal
                  Expect.equal after.PartyLocation goal "they come there"
                  Expect.isTrue (List.contains tam after.Party) $"with him, from {Id.location place}"
                  Expect.equal after.Characters[tam].Location goal "and he is there"
                  Expect.isTrue (events |> List.exists _.IsLongRestEnded) "a night on the way"
                  Expect.equal after.Characters[tam].Hp.Current after.Characters[tam].Hp.Max "whole again"
          }

          test "a land has its own weather when they come from another, by whatever way, and keeps what it gets (#592)" {
              let land name weather places =
                  RegionOpened
                      { Name = name
                        Places = Set.ofList places
                        World = None
                        Weather = weather }

              let begun far =
                  [ page
                        0
                        (setupEvents
                         @ map
                         @ [ land "Shore" (Some "sun") [ foot ]
                             land "Hills" far [ mill; quarry; kiln; den; vault ]
                             WeatherSet "gulls" ]) ]

              let world = Evolve.ofPages (begun (Some "snow"))
              let weather world events = (Evolve.fold world events).Weather
              Expect.equal world.Weather "gulls" "the story's own, where it began"
              Expect.equal (weather world [ went mill ]) "snow" "there"
              Expect.equal (weather world [ went mill; WeatherSet "fog"; went quarry ]) "fog" "the same land"
              Expect.equal (weather world [ went mill; went foot ]) "sun" "and back"
              Expect.equal (weather (Evolve.ofPages (begun None)) [ went mill ]) "gulls" "a story from before"

              // A story begun before a land had weather, whose next land has it: home is as they left it.
              let older =
                  Evolve.ofPages
                      [ page
                            0
                            (setupEvents
                             @ map
                             @ [ land "Shore" None [ foot ]
                                 land "Hills" (Some "snow") [ mill; quarry; kiln; den; vault ]
                                 WeatherSet "gulls" ]) ]

              Expect.equal (weather older [ went mill ]) "snow" "there"
              Expect.equal (weather older [ went mill; WeatherSet "fog"; went foot ]) "gulls" "and home"
              Expect.equal (weather older [ went mill; went foot; went mill ]) "snow" "and there again"

              // By the road, with whatever stops them there: the weather changes at a roadside only by a stop for it.
              let stopped =
                  [ 1UL .. 200UL ]
                  |> List.choose (fun seed ->
                      let pages = begun (Some "snow")

                      Road.alone pages world mill
                      |> Option.map (Road.travel (Rng.seeded seed) (Some StoryDifficulty.Gentle) pages world))
                  |> List.filter (List.exists _.IsRoadStopped)

              Expect.isGreaterThan stopped.Length 10 "enough stops"

              for events in stopped do
                  let there = Evolve.fold world events

                  if not (events |> List.exists _.IsWeatherSet) then
                      Expect.equal there.Weather "gulls" "on the way still"
                      Expect.equal (weather there [ went foot ]) "gulls" "turned round"

                  Expect.equal (weather there [ went mill ]) "snow" "and then there"

                  // Home from the hills by the same spot.
                  let home = [ went mill; went there.PartyLocation ]
                  Expect.equal (weather there home) "snow" "the hills' until they are home"
                  Expect.equal (weather there (home @ [ went foot ])) "sun" "home"
                  Expect.equal (weather there (home @ [ WeatherSet "fog"; went mill ])) "fog" "or back again"
          } ]
