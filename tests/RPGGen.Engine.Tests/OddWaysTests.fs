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

/// The story as it stands once the last act's other events are told and it has ended with nothing met.
let private overWithout (pages: Page list) =
    let world = Evolve.ofPages pages

    pages
    @ [ { blank pages.Length with
            Events = StoryArc.ended world.Arc.Value pages.Length 1 } ]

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

          testTask "the last page is told of a danger that the heroes killed early" {
              let! (pages: Page list) = started true
              let oriel = orielIn (Evolve.ofPages pages)
              let killed = pages |> fight [ oriel.Id ] FightEnd.Won [ LifeChanged(oriel.Id, Dead) ]

              let killed =
                  killed
                  |> List.map (fun page ->
                      { page with
                          Summary = $"summary-of-page-{page.Number}" })

              let death =
                  (killed |> List.find (fun page -> page.Events |> List.contains (LifeChanged(oriel.Id, Dead)))).Number

              let pages = overWithout killed
              let note = ArcPrompts.lastPageNote (Evolve.ofPages pages) pages

              Expect.stringContains
                  note
                  $"Oriel Vane, the danger of this act, died on page {death}: summary-of-page-{death}"
                  "told"

              let! (closed: Page list) = toTheEnd 3 pages
              Expect.equal (counted closed) (1, 1) "ended once, closed once"

              // One who died where the party was not: no page has told that.
              let elsewhere =
                  killed
                  |> List.map (fun page ->
                      if page.Number = death then
                          { page with
                              Events = CharacterMoved(oriel.Id, LocationId "ledge-cave") :: page.Events }
                      else
                          page)
                  |> overWithout

              Expect.isFalse
                  ((ArcPrompts.lastPageNote (Evolve.ofPages elsewhere) elsewhere).Contains "died on page")
                  "not told"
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

          testTask "all fall at the moment: one failed try, unpaid, and it still waits for them" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = struck isLast
                  let downed = [ for hero in (Evolve.ofPages pages).Party -> LifeChanged(hero, Down) ]
                  let! (pages: Page list) = round FightEnd.PartyFell downed pages |> look
                  let! (pages: Page list) = look pages
                  let! (pages: Page list) = look pages
                  Expect.equal (faced pages).Length 1 "counted once, over the page of the fall"
                  Expect.equal (counted pages) (0, 0) "not over"
                  Expect.isEmpty (pages |> List.collect awards) "nothing paid"
          } ]
