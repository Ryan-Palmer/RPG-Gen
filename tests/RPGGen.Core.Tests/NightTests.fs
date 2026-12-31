/// Events in the night and on waking (#338, docs/design/night-events.md), on the arc tests' story: Mira and Bram at Cliff
/// Foot with Old Tam, who is of the arc's cast; Oriel is of it too and in no page yet.
module RPGGen.Core.Tests.NightTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Night
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private tam = CharacterId "old-tam"
let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"

/// The arc tests' story, with the act detailed, a beat of it that needs Oriel, the cave the inn of the cast, and Pell, whom
/// no beat needs.
let private arc =
    let drafted = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"

    let oriel = drafted.Cast |> List.find (fun entry -> entry.Name = "Oriel")

    { drafted with
        Cast =
            drafted.Cast
            @ [ { oriel with
                    Key = CastKey "k9"
                    Name = "Pell"
                    Role = "a clerk who sold the guild's secrets" } ]
        Beats =
            { drafted.Beats.Head with
                Key = BeatKey "a2"
                Turn = false
                Needs = [ oriel.Key ] }
            :: drafted.Beats
        Acts = drafted.Acts |> List.map (fun act -> { act with Detailed = act.Number = 1 }) }

let private keyOf name = arc.Cast |> List.find (fun entry -> entry.Name = name) |> _.Key

let private start =
    Evolve.fold
        world
        [ ArcDrafted arc
          CastBound(keyOf "Old Tam", Character tam, 0)
          CastBound(keyOf "The Gull Inn", Location cave, 0) ]

let private night kind after moment =
    { Key = NightKey "n1"
      Kind = kind
      After = after
      Moment = moment
      What = "something comes"
      Ready = Some 1
      Told = None }

let private sign = night Sign (Been(keyOf "The Gull Inn")) InTheNight

let private having nights = Evolve.fold start [ NightsWritten(1, nights) ]

let private sleep (current: World) =
    Mechanics.run
        (Rng.fixedRolls [ 5; 5; 5; 5 ])
        current
        [ { Actor = mira
            Intent = "the party sleeps"
            Kind = TakeRest LongRest } ]

let private tellings (outcome: Mechanics.Outcome) =
    outcome.Events
    |> List.choose (function
        | NightTold(NightKey key, _) -> Some key
        | _ -> None)

let private hourOf (world: World) = World.minutes world.Clock % 1440 / 60

let private later hours (current: World) = Evolve.fold current (Clock.passTime current (hours * 3600))

let private page number narration events =
    { ArcTests.blank with
        Number = number
        Narration = narration
        Events = events }

let private hurt (current: World) =
    Evolve.fold
        current
        [ Damaged(
              mira,
              1,
              Piercing,
              "a test",
              { current.Characters[mira].Hp with
                  Current = 1 }
          )
          ExhaustionSet(mira, 2) ]

let private restTests =
    testList
        "the rest"
        [ test "a quiet night is the rest it always was" {
              for quiet in [ start; having []; having [ { sign with Ready = None } ] ] do
                  Expect.equal
                      (Night.rest (Rng.fixedRolls [ 5 ]) quiet LongRest)
                      (Rest.rest (Rng.fixedRolls [ 5 ]) quiet LongRest)
                      "the same events"
          }

          test "in the night: whole recovery, a dark clock, the morning written ahead, then back to sleep" {
              let outcome = sleep (hurt (having [ sign ]))
              let woken = outcome.World
              Expect.equal (tellings outcome) [ "n1" ] "told"
              Expect.equal woken.Characters[mira].Hp.Current woken.Characters[mira].Hp.Max "healed first"
              Expect.equal woken.Characters[mira].Exhaustion 1 "one level less"
              Expect.isTrue (hourOf woken >= 20 || hourOf woken < 5) "dark"
              Expect.equal (World.nightLeft woken) 500 "from 21:40 to 06:00"

              let again = sleep woken
              Expect.isEmpty (tellings again) "one a night"
              Expect.equal (World.minutes again.World.Clock % 1440) 360 "until morning"
              Expect.equal again.World.LastLongRest woken.LastLongRest "the same rest"
              Expect.equal again.World.Characters[mira].Exhaustion 1 "once a night"
              Expect.equal (World.nightLeft again.World) 0 "slept out"
              Expect.isSome (Rest.restRefusal again.World LongRest) "and the next is 16 hours off"
          }

          test "a rest that would end in the dark goes on until 06:00; one that ends by day is eight hours" {
              let at hour = later hour (having [])

              // From 17:40: the hour the party lies down (and 40 minutes), and how long it sleeps, in minutes.
              for wait, lies, minutes in
                  [ 0, 17, 12 * 60 + 20
                    4, 21, 8 * 60 + 20
                    5, 22, 8 * 60
                    13, 6, 8 * 60
                    17, 10, 8 * 60
                    18, 11, 8 * 60
                    19, 12, 17 * 60 + 20
                    21, 14, 15 * 60 + 20 ] do
                  let before = at wait
                  let after = (sleep before).World
                  Expect.equal (hourOf before) lies "lies down"
                  Expect.equal (World.minutes after.Clock - World.minutes before.Clock) minutes $"from {lies}:40"
          }

          test "an early camp costs nothing: the next long rest may start when it always could" {
              let morning = (sleep (having [])).World
              Expect.isSome (Rest.restRefusal (later 10 morning) LongRest) "16:00 is too soon"
              Expect.isNone (Rest.restRefusal (later 11 morning) LongRest) "17:00 is the evening"
          }

          test "staying up needs nothing: the next long rest is 16 hours after that morning" {
              let woken = (sleep (having [ sign ])).World
              Expect.isNone (Rest.restRefusal (later 8 woken) LongRest) "05:40, still the night"
              Expect.isSome (Rest.restRefusal (later 9 woken) LongRest) "past it"
              Expect.isNone (Rest.restRefusal (later 20 woken) LongRest) "16 hours on"
          }

          test "an early camp broken in the night: back to sleep until 06:00, though the eight hours are over" {
              let woken = (sleep (later 20 (having [ sign ]))).World
              Expect.equal (hourOf woken) 20 "camped at 13:40, woken at 20:40"
              let late = hurt (later 3 woken)
              Expect.isTrue (late.Clock > late.LastLongRest.Value) "23:40, past the eight hours"
              Expect.isNone (Rest.restRefusal late LongRest) "still the night"
              let morning = sleep late
              Expect.isEmpty (tellings morning) "one a night"
              Expect.equal (World.minutes morning.World.Clock % 1440) 360 "until morning"
              Expect.equal morning.World.LastLongRest woken.LastLongRest "the same rest"
              Expect.equal morning.World.Characters[mira].Exhaustion 2 "Exhaustion fell once, before"
          }

          test "on waking: at the end of the rest" {
              let outcome = sleep (having [ { sign with Moment = OnWaking } ])
              Expect.equal (tellings outcome) [ "n1" ] "told"
              Expect.equal outcome.World.LastLongRest (Some(Rest.restedAt (having []))) "the whole night slept"
              Expect.equal (hourOf outcome.World) 6 "in the morning"
          }

          test "nothing comes in the night to a party that sleeps by day; it keeps" {
              let day = later 14 (having [ sign ])
              Expect.equal (hourOf day) 7 "morning"
              Expect.isEmpty (tellings (sleep day)) "not now"
              Expect.isSome (Night.due (having [ sign ])) "another night"
          }

          test "a party that sits up first is woken from its sleep, not from the fire" {
              // The last night ended two hours before they lie down at 17:40: sleep begins at 07:40, by day.
              let upSince hours =
                  let ended = GameTime(World.minutes start.Clock - hours * 60)
                  Evolve.fold (having [ sign ]) [ LongRestEnded ended ]

              Expect.isNone (Night.due (upSince 2)) "nothing comes by day"

              // Eight hours before: sleep begins at 01:40.
              let before = upSince 8
              let woken = (sleep before).World
              Expect.equal (Rest.waitUp before) (8 * 60) "they sit up"
              Expect.isGreaterThan (World.minutes woken.Clock) (World.minutes before.Clock + 8 * 60) "asleep first"
              Expect.isTrue (hourOf woken < 5) "and still dark"
          }

          test "a night in two parts is one night to everything counted in hours" {
              let ends hours = Some(GameTime(World.minutes start.Clock + hours * 60))

              let timed =
                  Evolve.fold
                      (having [ sign ])
                      [ ConditionAdded(mira, Poisoned, ends 3)
                        ConditionAdded(mira, Charmed, ends 6)
                        ConditionAdded(mira, Invisible, ends 14) ]

              let held (world: World) = world.Characters[mira].Conditions.Keys |> Set.ofSeq

              let woken = sleep timed
              let morning = sleep woken.World
              Expect.equal (held woken.World) (set [ Charmed; Invisible ]) "four hours gone"
              Expect.equal (held morning.World) (set [ Invisible ]) "the night gone"

              Expect.equal
                  (World.minutes morning.World.Clock - World.minutes start.Clock)
                  (12 * 60 + 20)
                  "from 17:40 to 06:00, not a minute twice"

              let quiet = (sleep (Evolve.fold timed [ NightTold(NightKey "n1", GameTime 0) ])).World
              Expect.equal (held quiet) (held morning.World) "as a quiet night leaves them"
              Expect.equal quiet.Clock morning.World.Clock "and the same morning"
          }

          test "what is ordered for after the sleep waits for the next page; what came before it is played" {
              let order kind : PlannedAction =
                  { Actor = mira
                    Intent = "an act"
                    Kind = kind }

              let search = Check("searching", SkillCheck Investigation, Medium, Normal, None)
              let orders = [ order search; order (TakeRest LongRest); order search ]
              let run world = Mechanics.run (Rng.fixedRolls (List.replicate 9 5)) world orders

              let refused (outcome: Mechanics.Outcome) = outcome.Rolls |> List.map _.IsRefused

              Expect.equal (refused (run (having [ sign ]))) [ false; false; true ] "an event ends the page"
              Expect.equal (refused (run start)) [ false; false; false ] "a quiet night does not"
          }

          test "a short rest tells nothing" {
              Expect.isFalse
                  (Night.rest (Rng.fixedRolls [ 5; 5 ]) (having [ sign ]) ShortRest |> List.exists _.IsNightTold)
                  "none"
          } ]

let private storyTests =
    testList
        "the story needs no rest"
        [ test "writing, readying and telling one changes nothing of the arc, its clues or the clocks" {
              let events =
                  [ NightsWritten(1, [ sign ]); NightReady(NightKey "n1", 1); NightTold(NightKey "n1", start.Clock) ]

              Expect.equal
                  { Evolve.fold start events with
                      Nights = start.Nights }
                  start
                  "only the events' own record"
          }

          test "whoever the turning point needs is in no event, and whoever else the act needs still waits outside it" {
              let needing =
                  { arc with
                      Beats =
                          arc.Beats
                          |> List.map (fun beat ->
                              if beat.Turn && beat.Act = 1 then { beat with Needs = [ keyOf "Oriel" ] } else beat) }

              Expect.isFalse
                  (Night.people start needing arc.Acts.Head |> List.exists (fun entry -> entry.Name = "Oriel"))
                  "not a visitor"

              Expect.isFalse
                  (Night.afters [] start needing arc.Acts.Head |> List.exists (snd >> (=) (Met(keyOf "Oriel"))))
                  "nor waited for"

              Expect.isFalse
                  (Night.people start arc arc.Acts.Head |> List.exists (fun entry -> entry.Name = "Oriel"))
                  "nor a stranger whom a waiting beat brings by day"

              let visit = having [ night (Comes(keyOf "Pell")) (Met(keyOf "Old Tam")) InTheNight ]
              Expect.equal (StoryArc.due visit) (StoryArc.due start) "offered by day as before"
              Expect.equal (StoryArc.unsited visit) (StoryArc.unsited start) "and made by day as before"
          } ]

let private dueTests =
    testList
        "when one is due"
        [ test "one a rest, the longest ready first, and never two rests running" {
              let second =
                  { sign with
                      Key = NightKey "n2"
                      Ready = Some 0
                      Moment = OnWaking }

              let first = sleep (having [ sign; second ])
              Expect.equal (tellings first) [ "n2" ] "ready longest"
              let next = sleep (later 16 first.World)
              Expect.isEmpty (tellings next) "a quiet night after it"
              let third = sleep (later 20 next.World)
              Expect.equal (tellings third) [ "n1" ] "then the other"
              Expect.isNone (Night.due (later 40 third.World)) "each once"
          }

          test "one that its page left out is ready for a later rest, once" {
              let what = "Three slow knocks shake the shutters, and wet footprints lead away toward the harbour."
              let before = having [ { sign with What = what } ]

              let told (pages: Page list) narration =
                  let world = List.last (Pacing.worldsOf pages)
                  let events = (sleep world).Events
                  Expect.isTrue (events |> List.exists _.IsNightTold) "a rest that tells it"
                  pages @ [ page (pages.Length) narration events ]

              let missed pages = Night.missed pages (List.last (Pacing.worldsOf pages))

              let opening = [ page 0 "It begins." (setupEvents @ [ ArcDrafted arc ]) ]

              let ready =
                  opening
                  @ [ page
                          1
                          "Rain."
                          [ NightsWritten(1, before.Nights[1] |> List.map (fun one -> { one with Ready = Some 1 })) ] ]

              let camp = "They shake the wet from their cloaks, bar the shutters and sleep, far from the harbour."
              Expect.isEmpty (missed ready) "no rest"

              Expect.isEmpty
                  (missed (told ready $"{camp}\n\nThen a knock, slow and heavy. Wet footprints led to the harbour."))
                  "the page has it, in other words"

              Expect.isEmpty
                  (missed (
                      told ready "Slow knocks: three. The shutters shake; wet footprints lead away.\n\nThey lie awake."
                  ))
                  "told at once, in the first paragraph"

              let left = told ready $"{camp}\n\nThe morning came grey and quiet, and they woke rested."
              Expect.equal (missed left) [ NightReady(NightKey "n1", 2) ] "the words before the sleep do not count"

              let again = left @ [ page 3 "On the road." [ yield! missed left; TimeAdvanced(24 * 60) ] ]
              let second = told again $"{camp}\n\nThe morning came grey and quiet, and they woke rested."
              Expect.isEmpty (missed second) "tried twice, and no more"

              let comes who after =
                  let one =
                      { sign with
                          Kind = Comes(keyOf who)
                          After = after
                          What = what }

                  let pages =
                      [ page 0 "It begins." (setupEvents @ [ ArcDrafted arc; NightsWritten(1, [ one ]) ])
                        page 1 $"{camp}\n\nNothing came." [ NightTold(NightKey "n1", GameTime 500) ] ]

                  missed pages

              Expect.isEmpty (comes "Pell" (Been(keyOf "The Gull Inn"))) "a visitor is at the camp already"
              Expect.hasLength (comes "Pell" (Joined(keyOf "Pell"))) 1 "a companion may speak another night"
          }

          test "never two rests running, though a new act has begun" {
              let told = (sleep (having [ sign ])).World
              let next = { sign with Key = NightKey "n2" }

              let second =
                  Evolve.fold (sleep told).World [ ActEnded(1, 2); ActBegan(2, 2); NightsWritten(2, [ next ]) ]

              let quiet = sleep (later 16 second)
              Expect.isEmpty (tellings quiet) "a quiet night first"
              Expect.equal (tellings (sleep (later 16 quiet.World))) [ "n2" ] "then the new act's"
          }

          test "not in a fight, on a side job, or while a hero is dying" {
              let ready = having [ sign ]

              let fight =
                  { Round = 1
                    Order = []
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              Expect.isNone (Night.due { ready with Combat = Some fight }) "a fight"

              let job =
                  { Key = SideKey "s1"
                    Hook = HookKey "h1"
                    Quest = QuestId "a-job"
                    Shape = Hunt
                    Stakes = { Who = keyOf "Pell"; Loses = "a name" }
                    HandIn = None
                    Cast = []
                    Beats = []
                    Drafted = 1
                    Stage = SideRunning }

              Expect.isNone
                  (Night.due
                      { ready with
                          Sides = [ job ]
                          Serving = Some job.Key })
                  "a side job"

              Expect.isNone (Night.due (Evolve.fold ready [ LifeChanged(mira, Down) ])) "a dying hero"
          }

          test "not while something else has the party's attention" {
              let ready = having [ sign ]
              let plus notebook = Evolve.fold ready [ NotebookUpdated notebook ]
              Expect.isSome (Night.due ready) "due"

              let danger stage =
                  plus
                      { ready.Notebook with
                          Danger = Some { Foe = tam; Stage = stage } }

              Expect.isNone (Night.due (danger (DangerStage.Warned 1))) "a danger"
              Expect.isSome (Night.due (danger (DangerStage.Over 1))) "one that is over"

              Expect.isNone
                  (Night.due (
                      plus
                          { ready.Notebook with
                              Pending = [ Complication None ] }
                  ))
                  "another event about to be told"
          }

          test "an act that ends takes its events with it, and so does the book" {
              let ready = having [ sign ]
              Expect.isNone (Night.due (Evolve.fold ready [ ActEnded(1, 2); ActBegan(2, 2) ])) "the act"
              Expect.isNone (Night.due (Evolve.fold ready [ BookClosed 2 ])) "the book"
          }

          test "whoever comes must be able to, and be no enemy" {
              let visit = having [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ]
              Expect.isSome (Night.due visit) "can"
              Expect.isNone (Night.due (Evolve.fold visit [ AttitudeChanged(tam, Hostile) ])) "an enemy"
              Expect.isNone (Night.due (Evolve.fold visit [ LifeChanged(tam, Dead) ])) "dead"

              let joined =
                  { visit with
                      Party = visit.Party @ [ tam ] }

              Expect.isNone (Night.due joined) "one of the party does not come to it"

              let behind =
                  Evolve.fold
                      visit
                      [ CharacterMoved(tam, cave)
                        WayShut
                            { One = here
                              Other = cave
                              Seen = "A door."
                              Open = "It is open."
                              Until = Opener.Held(ItemId "key") } ]

              Expect.isNone (Night.due behind) "nor through a shut way (#582)"
              Expect.isSome (Night.due { behind with Shut = [] }) "it waits until that is open"

              let speaks = having [ night (Comes(keyOf "Old Tam")) (Joined(keyOf "Old Tam")) InTheNight ]
              Expect.isNone (Night.due speaks) "nor a companion speak who is none"

              Expect.isSome
                  (Night.due
                      { speaks with
                          Party = speaks.Party @ [ tam ] })
                  "a companion speaks"
          }

          test "whoever comes is brought to the party" {
              let away =
                  Evolve.fold
                      (having [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ])
                      [ CharacterMoved(tam, cave) ]

              Expect.equal (sleep away).World.Characters[tam].Location here "here"
          }

          test "and goes home once the party has gone on" {
              let before =
                  page
                      0
                      ""
                      (setupEvents
                       @ [ ArcDrafted arc
                           CastBound(keyOf "Old Tam", Character tam, 0)
                           NightsWritten(1, [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ])
                           CharacterMoved(tam, cave) ])

              let told = page 1 "Old Tam is at the fire." (sleep (Evolve.ofPages [ before ])).Events
              let home pages = Night.home pages (Evolve.ofPages pages)
              Expect.isEmpty (home [ before; told ]) "not while the party is there"

              let gone events =
                  [ before
                    told
                    page 2 "On the road." (events @ [ PartyMoved(LocationId "elsewhere", world.Party) ]) ]

              Expect.equal (home (gone [])) [ CharacterMoved(tam, cave) ] "back where they were"
              Expect.isEmpty (home (gone [ CharacterMoved(tam, here) ])) "not once the story has moved them"

              let after = gone [] @ [ page 3 "" (home (gone [])) ]
              Expect.isEmpty (home after) "once"
          }

          test "goes with the party to the bed that the same page takes them to, and home from there" {
              let before =
                  page
                      0
                      ""
                      (setupEvents
                       @ [ ArcDrafted arc
                           CastBound(keyOf "Old Tam", Character tam, 0)
                           NightsWritten(1, [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ])
                           CharacterMoved(tam, LocationId "elsewhere") ])

              let slept = sleep (Evolve.ofPages [ before ])
              let walk = [ PartyMoved(cave, world.Party) ]
              let follow = Night.follow slept.World slept.Events (Evolve.fold slept.World walk)
              Expect.equal follow [ CharacterMoved(tam, cave) ] "to the cave"
              Expect.isEmpty (Night.follow slept.World slept.Events slept.World) "nobody went anywhere"

              let parted = Evolve.fold slept.World (CharacterMoved(tam, LocationId "elsewhere") :: walk)
              Expect.isEmpty (Night.follow slept.World slept.Events parted) "the answer sent him away"

              let told = page 1 "Old Tam is at the fire." (slept.Events @ walk @ follow)
              let home pages = Night.home pages (Evolve.ofPages pages)
              Expect.isEmpty (home [ before; told ]) "still by the bed"

              let gone = [ before; told; page 2 "On." [ PartyMoved(here, world.Party) ] ]
              Expect.equal (home gone) [ CharacterMoved(tam, LocationId "elsewhere") ] "home once they have gone on"
          }

          test "somebody who walks away on the page of an event that did not bring them stays away" {
              for kind in [ Sign; Comes(keyOf "Old Tam") ] do
                  let before =
                      page
                          0
                          ""
                          (setupEvents
                           @ [ ArcDrafted arc
                               CastBound(keyOf "Old Tam", Character tam, 0)
                               CastBound(keyOf "The Gull Inn", Location cave, 0)
                               NightsWritten(1, [ night kind (Met(keyOf "Old Tam")) InTheNight ]) ])

                  let slept = (sleep (Evolve.ofPages [ before ])).Events
                  Expect.exists slept _.IsNightTold "told"
                  let pages = [ before; page 1 "Old Tam went up to the cave." (slept @ [ CharacterMoved(tam, cave) ]) ]
                  Expect.isEmpty (Night.home pages (Evolve.ofPages pages)) $"{kind}: he is where he went"
          }

          test "a stranger is made there, and stays the arc's secret until a page names them" {
              let visit = having [ night (Comes(keyOf "Pell")) (Met(keyOf "Old Tam")) InTheNight ]
              let outcome = sleep visit

              let pell = outcome.World.Characters.Values |> Seq.find (fun someone -> someone.Name = "Pell")

              Expect.equal pell.Location here "with the party"

              let pages narration = [ page 0 "" setupEvents; page 1 narration outcome.Events ]

              // The page that tells it, before it is stored: its own events count (the Narrator's request, the picture).
              let seen beat = PlayersView.seenOn [ page 0 "" setupEvents ] outcome.Events beat outcome.World

              let entityNow = EntityRef.Character pell.Id
              Expect.isTrue ((seen "It is dark.").ArcMade.Contains entityNow) "their role is known to be the arc's"
              Expect.isFalse (PlayersView.showsCharacter (seen "It is dark.") pell.Id) "unnamed, not shown"
              Expect.isTrue (PlayersView.showsCharacter (seen "Pell is here.") pell.Id) "named, shown"
              let entity = EntityRef.Character pell.Id

              Expect.isTrue ((PlayersView.unrevealed (pages "It is dark.") "" outcome.World).Contains entity) "secret"
              Expect.isFalse ((PlayersView.unrevealed (pages "Pell is here.") "" outcome.World).Contains entity) "met"

              Expect.notEqual
                  (PlayersView.roleless (pages "Pell is here.") outcome.World).Characters[pell.Id].Concept
                  pell.Concept
                  "the role is never shown"
          } ]

let private readyTests =
    testList
        "ready"
        [ test "by what the party did, whenever that was, and never by pages alone" {
              let wrote nights =
                  page
                      0
                      ""
                      (setupEvents
                       @ [ ArcDrafted arc
                           CastBound(keyOf "Old Tam", Character tam, 0)
                           CastBound(keyOf "The Gull Inn", Location cave, 0)
                           NightsWritten(1, nights) ])

              let unready night = { night with Ready = None }

              let nights =
                  [ unready sign
                    { unready (night Dream (Met(keyOf "Old Tam")) InTheNight) with
                        Key = NightKey "n2" } ]

              let readied pages = Night.ready pages (Evolve.ofPages pages)
              let idle = wrote nights :: [ for number in 1..40 -> page number "Rain." [] ]
              Expect.isEmpty (readied idle) "forty pages do nothing"

              Expect.equal
                  (readied (idle @ [ page 41 "Old Tam nods." [] ]))
                  [ NightReady(NightKey "n2", 41) ]
                  "met, once a page has them there"

              let captain =
                  CharacterCreated
                      { world.Characters[tam] with
                          Id = CharacterId "captain-tam"
                          Name = "Captain Tam" }

              Expect.isEmpty (readied (idle @ [ page 41 "Tam nods." [ captain ] ])) "which Tam? no meeting (#432)"

              let moved = idle @ [ page 41 "The inn." [ PartyMoved(cave, world.Party) ] ]
              Expect.equal (readied moved) [ NightReady(NightKey "n1", 41) ] "been there"

              let marked = moved @ [ page 42 "Rain." [ NightReady(NightKey "n1", 41) ] ]
              Expect.isEmpty (readied marked) "once"
          } ]

let private draftTests =
    let act = arc.Acts.Head
    let pages = [ page 0 "" setupEvents; page 1 "Old Tam nods." [] ]

    let afters world =
        Night.afters
            [ pages[0]
              { pages[1] with
                  Events = [ ArcDrafted arc; CastBound(keyOf "Old Tam", Character tam, 0) ] } ]
            world
            start.Arc.Value
            act

    let draft after kind who : NightDraft.Night =
        { After = after
          Kind = kind
          Who = who
          Moment = OnWaking
          What = " It  comes. " }

    let ofDraft world nights = Night.ofDraft world arc act (afters world) { Nights = nights }

    testList
        "drafts"
        [ test "an event waits for what is not done yet, or for a companion; the turning point's needs are left out" {
              Expect.equal
                  (afters start |> List.map fst)
                  [ "the party has met Oriel"; "the party has been to The Gull Inn" ]
                  "not Old Tam, met already, nor the foundry"

              Expect.contains
                  (afters
                      { start with
                          Party = start.Party @ [ tam ] }
                   |> List.map fst)
                  "Old Tam is in the party"
                  "a companion"
          }

          test "an event waits only for what is in this act" {
              let without =
                  { arc with
                      Beats = arc.Beats |> List.filter (fun beat -> beat.Key <> BeatKey "a2") }

              let named (arc: Arc) = Night.afters [] start arc act |> List.map snd
              Expect.contains (named arc) (Met(keyOf "Oriel")) "a waiting beat of the act needs them"
              Expect.isFalse (named without |> List.contains (Met(keyOf "Oriel"))) "only the next act does"

              let lost =
                  { arc with
                      Beats =
                          arc.Beats
                          |> List.map (fun beat ->
                              if beat.Key = BeatKey "a2" then { beat with Lost = Some 1 } else beat) }

              Expect.isFalse (named lost |> List.contains (Met(keyOf "Oriel"))) "a lost beat brings nobody"
          }

          test "code keeps what it can use, with its own keys; a dream comes in the night" {
              let kept =
                  Expect.wantOk
                      (ofDraft
                          start
                          [ draft "the party has met Oriel" NightDraft.Kind.Dream "Old Tam"
                            draft "the party has met nobody" NightDraft.Kind.Sign "nobody" ])
                      "one is good"

              Expect.equal
                  kept
                  [ { night Dream (Met(keyOf "Oriel")) InTheNight with
                        What = "It comes."
                        Ready = None } ]
                  "kept"

              let more =
                  Expect.wantOk
                      (ofDraft (having [ sign ]) [ draft "the party has met Oriel" NightDraft.Kind.Person "Old Tam" ])
                      "a visitor"

              Expect.equal (more |> List.map _.Key) [ NightKey "n2" ] "a key is never used again"
          }

          test "refused: nobody who can come, an enemy, a companion as a visitor" {
              let visitor who world = ofDraft world [ draft "the party has met Oriel" NightDraft.Kind.Person who ]

              Expect.isError (visitor "nobody" start) "nobody"
              Expect.isError (visitor "Old Tam" (Evolve.fold start [ AttitudeChanged(tam, Hostile) ])) "an enemy"

              Expect.isError
                  (visitor
                      "Old Tam"
                      { start with
                          Party = start.Party @ [ tam ] })
                  "a companion"
          }

          test "asked for once an act, when the act is detailed" {
              Expect.isSome (Night.unwritten start) "to write"
              Expect.isNone (Night.unwritten (having [])) "none is an answer"
              Expect.isNone (Night.unwritten (Evolve.fold start [ ActEnded(1, 2); ActBegan(2, 2) ])) "not detailed yet"
          }

          test
              "a night on a long march tells no event: a ready one waits for the next rest that the player takes (#348)" {
              let far =
                  [ LocationCreated
                        { world.Locations[here] with
                            Id = LocationId "far-town"
                            Name = "Far Town"
                            Exits = [] }
                    ExitAdded(
                        here,
                        { To = LocationId "far-town"
                          Label = "the long road"
                          Tags = Set.empty }
                    )
                    WayMeasured
                        { One = here
                          Other = LocationId "far-town"
                          Miles = 33
                          Terrain = Terrain.Open } ]

              let current = Evolve.fold (having [ sign ]) far
              Expect.isSome (due current) "ready before they go"
              let pages = [ page 0 "" [] ]
              let known = Road.known pages current
              let journey = Expect.wantSome (Road.journey known current (LocationId "far-town")) "a road"
              // A die that never stops them.
              let marched = Road.travel (Rng.fixedRolls (List.replicate 40 1)) None pages current journey
              Expect.exists marched _.IsLongRestEnded "they slept on the way"
              Expect.isFalse (marched |> List.exists _.IsNightTold) "and nothing came"
              let arrived = Evolve.fold current marched
              // Ten in the evening of the day after.
              let arrived = later (24 + 22 - hourOf arrived) arrived
              Expect.equal (tellings (sleep arrived)) [ "n1" ] "it comes in the next night they choose"
          } ]

[<Tests>]
let tests =
    testList "events in the night (#338)" [ restTests; storyTests; dueTests; readyTests; draftTests ]
