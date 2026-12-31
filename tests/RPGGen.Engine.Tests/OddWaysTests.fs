/// An act played in ways that nobody planned (docs/design/acts-read.md): the danger killed before its moment, won over, met by a
/// companion, or met and lost to. Whole turns with canned answers, each with its plot step.
module RPGGen.Engine.Tests.OddWaysTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.ActsAndDangersTests

let private blank = NotebookPromptTests.blank

/// A fight with these, begun and ended on its own pages, as code writes them.
let private fight (foes: CharacterId list) how (events: Event list) (pages: Page list) =
    let hostile = foes |> List.map (fun foe -> AttitudeChanged(foe, Hostile))

    let began, _ =
        Combat.ambushWith
            None
            1UL
            pages.Length
            (Evolve.fold (Evolve.ofPages pages) hostile)
            [ StartFight(foes, false, "they come to blows") ]

    pages
    @ [ { blank pages.Length with
            Round = Some 1
            Events = hostile @ began } ]
    |> round how events

/// The pages until the book closes, or six of them.
let rec private toTheEnd left (pages: Page list) : System.Threading.Tasks.Task<Page list> =
    task {
        if left = 0 || StoryArc.closed (Evolve.ofPages pages) then
            return pages
        else
            let! pages = look pages
            return! toTheEnd (left - 1) pages
    }

let private started isLast =
    plotted
        []
        [ openingWith true isLast
          { blank 1 with
              Narration = "The rain falls." } ]

/// How often the acts ended and the book closed.
let private counted (pages: Page list) =
    let events = pages |> List.collect eventsOf
    events |> List.filter _.IsActEnded |> List.length, events |> List.filter _.IsBookClosed |> List.length

/// Every hero is left with one hit point after the last page.
let private badlyHurt (pages: Page list) =
    let world = Evolve.ofPages pages
    let last = List.last pages

    let hurt =
        [ for hero in World.heroes world ->
              Damaged(hero.Id, hero.Hp.Current - 1, Slashing, "an old wound", { hero.Hp with Current = 1 }) ]

    List.truncate (pages.Length - 1) pages
    @ [ { last with
            Events = last.Events @ hurt } ]

/// The only act, one of its smaller events told, and all that is left of it needs the danger.
let private allHers () =
    let first = openingWith true true
    let arc = (Evolve.ofPages [ first ]).Arc.Value
    let key = (arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")).Key
    let smaller = StoryArc.beatsOf 1 arc |> List.filter (fun beat -> not beat.Turn) |> List.map _.Key
    let needsHer (beat: Beat) = if beat.Key = smaller.Head then beat else { beat with Needs = [ key ] }

    { first with
        Events =
            (first.Events
             |> List.map (function
                 | ArcDrafted arc ->
                     ArcDrafted
                         { arc with
                             Beats = arc.Beats |> List.map needsHer }
                 | ActDetailed(act, beats, added) -> ActDetailed(act, beats |> List.map needsHer, added)
                 | event -> event))
            @ [ BeatReached(smaller.Head, 0) ] }

[<Tests>]
let tests =
    testList
        "an act played in odd ways"
        [ testTask
              "the danger killed before its moment: another event is the great one, and nothing has ended or paid yet" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = started isLast
                  let oriel = orielIn (Evolve.ofPages pages)

                  let! (pages: Page list) =
                      pages |> fight [ oriel.Id ] FightEnd.Won [ LifeChanged(oriel.Id, Dead) ] |> toTheEnd 4

                  let world = Evolve.ofPages pages
                  let turn = StoryArc.beatsOf 1 world.Arc.Value |> List.filter (fun beat -> beat.Turn)
                  Expect.equal (turn |> List.filter StoryArc.waiting |> List.length) 1 "one great event still to come"
                  Expect.equal (counted pages) (0, 0) "nothing ended"
                  Expect.isEmpty (pages |> List.collect awards) "nothing paid"
          }

          testTask
              "killed early when all that is left needs it: the book closes once by itself, and its last page is told" {
              let! (pages: Page list) =
                  plotted
                      []
                      [ allHers ()
                        { blank 1 with
                            Narration = "The rain falls." } ]

              let oriel = orielIn (Evolve.ofPages pages)

              let killed =
                  pages
                  |> fight [ oriel.Id ] FightEnd.Won [ LifeChanged(oriel.Id, Dead) ]
                  |> List.map (fun page ->
                      { page with
                          Summary = $"summary-of-page-{page.Number}" })

              let death = (killed |> List.find (_.Events >> List.contains (LifeChanged(oriel.Id, Dead)))).Number
              let! (pages: Page list) = toTheEnd 6 killed
              Expect.equal (counted pages) (1, 1) "ended once, closed once"
              Expect.isEmpty (faced pages) "the log has no deed at a great moment"
              Expect.isEmpty (pages |> List.collect awards) "nothing paid"
              let earlier = List.truncate (pages.Length - 1) pages
              let note = ArcPrompts.lastPageNote (Evolve.ofPages earlier) earlier
              Expect.stringContains note $"Oriel Vane died on page {death}: summary-of-page-{death}" "told"
              Expect.isFalse (note.Contains "danger of this act") "but not the plan's word for her"

              // One who died where the party was not: no page has told that.
              let elsewhere =
                  earlier
                  |> List.map (fun page ->
                      if page.Number = death then
                          { page with
                              Events = CharacterMoved(oriel.Id, away) :: page.Events }
                      else
                          page)

              Expect.isFalse
                  ((ArcPrompts.lastPageNote (Evolve.ofPages elsewhere) elsewhere).Contains "died on page")
                  "not told"
          }

          testTask
              "robbed at the moment by one who runs off with the weapons: nobody is left to try again on, so it ends once, at a price, unpaid" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = struck isLast

                  // A way out that the party knows, as it came by it.
                  let here = (Evolve.ofPages pages).PartyLocation

                  let wayOut =
                      [ ExitAdded(
                            here,
                            { To = away
                              Label = "the mill road"
                              Tags = Set.empty }
                        )
                        PartyMoved(away, (Evolve.ofPages pages).Party)
                        PartyMoved(here, (Evolve.ofPages pages).Party) ]

                  let pages =
                      pages
                      |> List.map (fun page ->
                          if page.Number = 0 then
                              { page with
                                  Events = page.Events @ wayOut }
                          else
                              page)

                  let world = Evolve.ofPages pages

                  let thief =
                      { orielIn world with
                          StatBlock = Some "bandit" }

                  let downed = MenaceFitted thief :: [ for hero in world.Party -> LifeChanged(hero, Down) ]
                  let! (pages: Page list) = round FightEnd.PartyFell downed pages |> look
                  let robbed = Evolve.ofPages pages
                  Expect.equal (orielIn robbed).Location away "gone"
                  Expect.equal robbed.PartyLocation here "the heroes wake where they fell"
                  let! (pages: Page list) = look pages
                  let! (pages: Page list) = look pages
                  Expect.equal (faced pages).Length 1 "one try"
                  Expect.equal (counted pages) (1, (if isLast then 1 else 0)) "ended once"
                  Expect.isEmpty (pages |> List.collect awards) "nothing paid"

                  Expect.equal
                      (Deeds.told (Evolve.ofPages pages) 1)
                      (Some "they fought Oriel Vane. It failed, and that had its price.")
                      "told so"
          }

          testTask
              "nobody light enough for a small party: the danger never turns, and the moment is told and ended all the same" {
              for isLast in [ false; true ] do
                  let first = openingWith false isLast
                  let arc = (Evolve.ofPages [ first ]).Arc.Value
                  let key = (arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")).Key
                  // It would attack, but no block suits this party.
                  let judged = MenaceJudged(key, [], true)

                  let! (pages: Page list) =
                      plotted
                          shown
                          [ { first with
                                Events = first.Events @ [ judged ] }
                            { blank 1 with
                                Narration = "Oriel Vane bars the way."
                                Events = [ BeatReached((StoryArc.turnOf 1 arc).Value.Key, 1) ] } ]

                  Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Indifferent "no foe"
                  let! (pages: Page list) = turn true "Mira breaks the seal" [] pages
                  Expect.equal (ends pages) 1 "ended"
                  Expect.equal (awards (List.last pages)) (heroes pages) "paid once each"
          }

          testTask "won over but not in the party: she never turns, and a deed ends the act" {
              for isLast in [ false; true ] do
                  let first = openingWith false isLast
                  let world = Evolve.ofPages [ first ]
                  let befriended = AttitudeChanged((orielIn world).Id, Friendly)

                  let! (pages: Page list) =
                      plotted
                          shown
                          [ first
                            { blank 1 with
                                Narration = "Oriel Vane waits at the seal."
                                Events = [ befriended; BeatReached((StoryArc.turnOf 1 world.Arc.Value).Value.Key, 1) ] } ]

                  Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Friendly "still a friend"
                  let! (pages: Page list) = turn true "Mira breaks the seal" [] pages
                  Expect.equal (ends pages) 1 "ended"
          }

          testTask "never going there: the act stays open, and pays nothing" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) =
                      plotted
                          []
                          [ openingWith false isLast
                            { blank 1 with
                                Events = [ PartyMoved(away, (Evolve.ofPages [ openingWith false isLast ]).Party) ] } ]

                  let! (pages: Page list) = toTheEnd 6 pages
                  Expect.equal (counted pages) (0, 0) "open"
                  Expect.isEmpty (pages |> List.collect awards) "unpaid"
          }

          testTask "a danger that has joined the party can do the deed itself, and is paid like the others" {
              let! (pages: Page list) = started false
              let world = Evolve.ofPages pages
              let oriel = orielIn world

              let joined =
                  CompanionJoined
                      { oriel with
                          Attitude = Friendly
                          Joined = Some(GameTime 0)
                          StatBlock = Some "tough" }

              let beats = [ for beat in StoryArc.beatsOf 1 world.Arc.Value -> BeatReached(beat.Key, 2) ]

              let! (pages: Page list) =
                  plotted
                      shown
                      (pages
                       @ [ { blank 2 with
                               Events = joined :: beats } ])

              Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Friendly "no danger any more"

              let act _ =
                  { Actor = oriel.Id
                    Intent = "Oriel Vane breaks the seal"
                    Kind = NoRoll "easy" }

              let! (pages: Page list) = turnBy act true "Oriel, break the seal!" [] pages
              Expect.equal (ends pages) 1 "a companion's deed ends the act"
              Expect.equal (awards (List.last pages)).Length 3 "once for each"
          }

          testTask "all fall at the moment to one who stays: one failed try, unpaid, and it still waits for them" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = struck isLast
                  let downed = [ for hero in (Evolve.ofPages pages).Party -> LifeChanged(hero, Down) ]
                  let! (pages: Page list) = round FightEnd.PartyFell downed pages |> look
                  let! (pages: Page list) = look pages
                  let! (pages: Page list) = look pages
                  Expect.equal (faced pages).Length 1 "counted once, over the page of the fall"
                  Expect.equal (counted pages) (0, 0) "not over"
                  Expect.isEmpty (pages |> List.collect awards) "nothing paid"
          }

          testTask "badly hurt, with the danger before them: it does not strike, and their deed ends the act and pays" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = striking isLast
                  let hurt = badlyHurt pages
                  let! (waiting: Page list) = look hurt
                  let! (waiting: Page list) = look waiting
                  Expect.isFalse (waiting |> List.collect eventsOf |> List.exists _.IsFightBegan) "no fight"
                  Expect.isSome (Dangers.live waiting (Evolve.ofPages waiting)) "she is still before them"
                  let! (healthy: Page list) = look pages

                  Expect.isTrue
                      (healthy |> List.collect eventsOf |> List.exists _.IsFightBegan)
                      "she would strike the fit"

                  let! (pages: Page list) = turn true "hands Oriel Vane over to the reeve" [] waiting
                  Expect.isFalse ((List.last pages).Events |> List.exists _.IsFightBegan) "nor on the deed's page"
                  Expect.equal (ends pages) 1 "the act is over"
                  Expect.equal (awards (List.last pages)) (heroes pages) "paid once each"
          }

          testTask "an event not told yet waits while a danger stands before a badly hurt party, and is told after it" {
              let first = openingWith true false
              let world = Evolve.ofPages [ first ]
              // One smaller event is at the place where they stand.
              let place = world.Arc.Value.Cast |> List.find _.Kind.IsCastPlace
              let smaller = StoryArc.beatsOf 1 world.Arc.Value |> List.find (fun beat -> not beat.Turn)

              let here (beat: Beat) = if beat.Key = smaller.Key then { beat with Needs = [ place.Key ] } else beat

              let first =
                  { first with
                      Events =
                          (first.Events
                           |> List.map (function
                               | ArcDrafted arc ->
                                   ArcDrafted
                                       { arc with
                                           Beats = arc.Beats |> List.map here }
                               | ActDetailed(act, beats, cast) -> ActDetailed(act, List.map here beats, cast)
                               | event -> event))
                          @ [ CastBound(place.Key, EntityRef.Location world.PartyLocation, 0) ] }

              let stranger =
                  { orielIn world with
                      Id = CharacterId "stranger"
                      Name = "Black Tam"
                      StatBlock = Some "bandit"
                      Attitude = Hostile }

              let telling = "eventcheck" :: shown

              let isTold (pages: Page list) =
                  pages |> List.collect eventsOf |> List.exists (fun event -> event.IsBeatDue || event.IsBeatReached)

              let! (pages: Page list) =
                  plotted
                      shown
                      [ first
                        { blank 1 with
                            Narration = "Black Tam bars the way."
                            Events = [ CharacterCreated stranger ] } ]

              Expect.isSome (Dangers.live pages (Evolve.ofPages pages)) "a danger"
              let count = StoryArc.atParty (Evolve.ofPages pages) |> List.length
              Expect.isGreaterThan count 0 "an event waits here"

              let rec wait left (pages: Page list) : System.Threading.Tasks.Task<Page list> =
                  task {
                      if left = 0 then
                          return pages
                      else
                          let! pages = turn false "looks about" [] pages
                          let! pages = plotted telling pages
                          return! wait (left - 1) pages
                  }

              let! (pages: Page list) = wait 5 (badlyHurt pages)
              Expect.isFalse (isTold pages) "held back"
              Expect.isFalse (pages |> List.collect eventsOf |> List.exists _.IsFightBegan) "and no fight"
              Expect.equal (StoryArc.atParty (Evolve.ofPages pages) |> List.length) count "it waits, it is not lost"

              let gone =
                  pages
                  @ [ { blank pages.Length with
                          Events = [ CharacterMoved(stranger.Id, away) ] } ]

              let! (pages: Page list) = plotted telling gone
              let! (pages: Page list) = wait 1 pages
              Expect.isTrue (isTold pages) "told once nobody threatens them"
          } ]
