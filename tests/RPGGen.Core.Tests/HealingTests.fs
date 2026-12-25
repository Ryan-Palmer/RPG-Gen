/// Clues that heal themselves (#486, docs/design/clue-healing.md): when a holder is lost, who may carry the clue then, and the
/// move. On the fixture story: Old Tam and the party at the cliff foot, a cave above.
module RPGGen.Core.Tests.HealingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"
let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private wren = CharacterId "wren-hale"

let private clue text site : Clue =
    { Text = text
      Site = site
      FoundOn = None
      Was = None }

let private told = clue "Tam says the ferry was holed from inside" (WithPerson tam)

let private secret: Secret =
    { Truth = "Old Tam sank the ferry himself"
      Clues = [ told; clue "a salvage writ dated before the wreck" (Anywhere "") ]
      EarnedOn = None }

let private holding secret =
    { DmNotebook.Empty with
        Secrets = [ secret ] }

let private page number input beat events : Page =
    { NotebookTests.blank with
        Number = number
        Input = input
        Beat = beat
        Events = events }

/// Somebody else whom the party has met: the page names her.
let private wrenHere =
    CharacterCreated
        { world.Characters[tam] with
            Id = wren
            Name = "Wren Hale" }

/// The opening, after which the step wrote the notebook, and the pages after it.
let private story notebook (later: Page list) =
    { page 0 "" "" (setupEvents @ [ wrenHere ]) with
        Narration = "Old Tam and Wren Hale sit by the boats."
        Plotted = Some notebook }
    :: later

let private after pages = Healing.wanted pages (Evolve.ofPages pages)

let private sites (loss: Healing.Loss option) =
    loss |> Option.map (_.Carriers >> List.map _.Site) |> Option.defaultValue []

let private dies = LifeChanged(tam, Dead)

let private loss = after (story (holding secret) [ page 1 "We wait." "A wave takes him." [ dies ] ])

[<Tests>]
let tests =
    testList
        "clues that heal themselves (#486)"
        [ test "a dead, hostile or fled holder has lost the clue; one who lives has not" {
              let lost events = after (story (holding secret) [ page 1 "We wait." "" events ]) |> Option.map _.Clue.Text

              for events in [ [ dies ]; [ AttitudeChanged(tam, Hostile) ]; [ TagSet(Character tam, "fled") ] ] do
                  Expect.equal (lost events) (Some told.Text) $"%A{events}"

              Expect.isNone (lost []) "Tam is well"
              Expect.isNone (lost [ PartyMoved(cave, world.Party) ]) "left behind is not lost"
          }

          test "a clue that was written for an enemy stays with them" {
              let opening = story (holding secret) []

              let foe =
                  { opening.Head with
                      Events = opening.Head.Events @ [ AttitudeChanged(tam, Hostile) ] }

              Expect.isNone (after [ foe; page 1 "We wait." "" [] ]) "hostile when it was written"
              Expect.isNone (after [ foe; page 1 "We strike." "" [ dies ] ]) "and dead later: they never could tell it"
          }

          test "found clues, earned secrets, fights and the opening move nothing" {
              let dead notebook = after (story notebook [ page 1 "We wait." "" [ dies ] ])

              let found =
                  { secret with
                      Clues = [ { told with FoundOn = Some 0 }; secret.Clues[1] ] }

              Expect.isNone (dead (holding found)) "found"
              Expect.isNone (dead (holding { secret with EarnedOn = Some 0 })) "earned"
              Expect.isNone (after (story (holding secret) [])) "nothing has happened"
          }

          test "it is tried for three turn pages, and a fight's rounds do not count" {
              let quiet number = page number "We wait." "" []

              let round number = { quiet number with Round = Some 1 }

              let dead = story (holding secret) [ page 1 "We wait." "" [ dies ] ]
              Expect.isSome (after (dead @ [ quiet 2; quiet 3 ])) "the third"
              Expect.isNone (after (dead @ [ quiet 2; quiet 3; quiet 4 ])) "no more"
              Expect.isSome (after (dead @ [ round 2; round 3; round 4; quiet 5 ])) "after a long fight"
          }

          test "where they fell can hold it, though the party stands there" {
              Expect.contains (sites loss) (AtPlace here) "the place"
              Expect.isFalse (List.contains (WithPerson tam) (sites loss)) "never the dead"

              let bearing =
                  { secret with
                      Clues = [ told; clue "marks in the sand" (AtPlace here) ] }

              let held = sites (after (story (holding bearing) [ page 1 "We wait." "" [ dies ] ]))

              Expect.isFalse (List.contains (AtPlace here) held) "but not where another of its clues waits"
          }

          test "a lost thing leaves its last place; the party's own leaves its clue as it is" {
              let chest = ItemId "chest"

              let losing holder =
                  let opening =
                      story
                          (holding
                              { secret with
                                  Clues = [ clue "a crest is burnt into the lid" (OnThing chest) ] })
                          []

                  let made =
                      ItemCreated
                          { (Seq.head world.Items.Values) with
                              Id = chest
                              Name = "Chest"
                              Holder = holder }

                  after
                      [ { opening.Head with
                            Events = opening.Head.Events @ [ made ] }
                        page 1 "We wait." "" [ ItemDestroyed(chest, "burnt") ] ]

              let there = sites (losing (InLocation cave))
              Expect.contains there (AtPlace cave) "where it was, not where the party is"
              Expect.isFalse (List.contains (AtPlace here) there) "not here"
              Expect.isNone (losing (HeldBy world.Party.Head)) "the party's own"
          }

          test "somebody the party has met can carry it, unless they have dealt with them since it was written" {
              Expect.contains (sites loss) (WithPerson wren) "Wren was only there"

              for input, beat, told in
                  [ "We ask Wren about the ferry.", "", ""
                    "We ask about the ferry.", "Wren shrugs.", ""
                    "We ask about the ferry.", "", "Wren shrugs." ] do
                  let asked =
                      after (
                          story
                              (holding secret)
                              [ { page 1 input beat [] with
                                    Narration = told }
                                page 2 "We wait." "" [ dies ] ]
                      )

                  Expect.isFalse (List.contains (WithPerson wren) (sites asked)) $"{input} {beat}"

              let foe =
                  after (story (holding secret) [ page 1 "We wait." "" [ dies; AttitudeChanged(wren, Hostile) ] ])

              Expect.isFalse (List.contains (WithPerson wren) (sites foe)) "nor an enemy"

              Expect.isFalse
                  (sites loss |> List.exists (fun site -> List.contains site (world.Party |> List.map WithPerson)))
                  "nor the party"
          }

          test "a place where the party has been since does not carry it" {
              let known =
                  { page 1 "We look up." "" [ dies ] with
                      Narration = $"Above them opens {world.Locations[cave].Name}." }

              Expect.contains (sites (after (story (holding secret) [ known ]))) (AtPlace cave) "known, not searched"

              let been =
                  [ page 1 "We climb up." "" [ PartyMoved(cave, world.Party) ]
                    page 2 "We climb down." "" [ PartyMoved(here, world.Party); dies ] ]

              Expect.isFalse (List.contains (AtPlace cave) (sites (after (story (holding secret) been)))) "searched"
          }

          test "the move replaces the clue in its own place and keeps the first words" {
              let loss = Expect.wantSome loss "lost"

              let moved text holder = Healing.moved loss (holding secret) { Holder = holder; Clue = text }

              let notebook = Expect.wantOk (moved "Wren saw Tam carry an axe aboard" "person:wren-hale") "moved"

              let clues = notebook.Secrets.Head.Clues
              Expect.equal clues[0].Site (WithPerson wren) "the new holder"
              Expect.equal clues[0].Was (Some told.Text) "what it was"
              Expect.equal clues[1] secret.Clues[1] "the other is untouched"

              let healed =
                  story
                      (holding secret)
                      [ { page 1 "We wait." "" [ dies ] with
                            Plotted = Some notebook }
                        page 2 "We wait." "" [] ]

              Expect.isNone (after healed) "nothing more to mend"

              Expect.contains
                  (Notebook.cluesOnOffer (Evolve.ofPages healed) 3 |> List.map (snd >> _.Text))
                  "Wren saw Tam carry an axe aboard"
                  "on offer with Wren"

              // Wren is lost too: it moves again, and still knows its first words.
              let again = healed @ [ page 3 "We wait." "" [ LifeChanged(wren, Dead) ] ]

              let second = Expect.wantSome (after again) "lost again"

              let twice =
                  Expect.wantOk
                      (Healing.moved
                          second
                          notebook
                          { Holder = "place:cliff-foot"
                            Clue = "an axe lies in the shingle" })
                      "moved again"

              Expect.equal twice.Secrets.Head.Clues[0].Was (Some told.Text) "the first words"

              for text, holder in
                  [ "Tam says so", "person:old-tam"
                    " ", "person:wren-hale"
                    told.Text.ToUpperInvariant(), "person:wren-hale"
                    String.replicate 300 "x", "person:wren-hale" ] do
                  Expect.isError (moved text holder) $"{holder}: {text}"
          } ]
