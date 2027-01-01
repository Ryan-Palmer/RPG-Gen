/// A page's summary without code's notes to the storyteller (docs/design/book-notes.md).
module RPGGen.Core.Tests.BookCaptionTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private own = "Mira talks to Old Tam. \"Is there more?\" she asks."

/// The caption of a page whose own summary has these sentences of code's behind it.
let private withCode (sentences: string list) = BookCaption.ofSummary (String.concat " " (own :: sentences))

let private keeps (sentence: string) = Expect.equal (withCode [ sentence ]) $"{own} {sentence}" sentence

let private leaves (sentence: string) =
    Expect.equal (withCode [ sentence ]) own sentence
    Expect.equal (withCode [ sentence; "Old Tam is dead." ]) $"{own} Old Tam is dead." $"news after it: {sentence}"

let private says (sentence: string) (inBook: string) = Expect.equal (withCode [ sentence ]) $"{own} {inBook}" sentence

[<Tests>]
let tests =
    testList
        "the book's captions"
        [ test "what the model wrote stays, and so does code's news" {
              Expect.equal (BookCaption.ofSummary own) own "its own"

              for sentence in
                  [ "Old Tam is dead."
                    "Old Tam told the party of a job: The nets are mended"
                    "Mira still has the lantern."
                    "Fresh tracks led back toward the mill."
                    "Old Tam is there, a fisherman."
                    "The party has not paid, and no more was said."
                    "Old Tam promises them one night, and no more." ] do
                  keeps sentence
          }

          test "a sight is told without its label, and not a second time" {
              let sight = "He has drawn in gravy: a street, a blue door. Beside each he has written a dish."
              says $"In plain view there: {sight}" sight
              says $"The look finds this: {sight}" sight
              leaves $"Still in plain view: {sight}"

              Expect.equal
                  (withCode [ $"Still in plain view: {sight}"; "Old Tam told the party of a job: The nets are mended" ])
                  $"{own} Old Tam told the party of a job: The nets are mended"
                  "the job after it is news"

              Expect.equal
                  (withCode [ $"Still in plain view: {sight}"; "In plain view there: A net hangs by the door." ])
                  $"{own} A net hangs by the door."
                  "a second sight is news too"

              for news in [ "Wend has still to be told."; "The job for Wend is done: the nets are mended." ] do
                  Expect.equal
                      (withCode [ $"Still in plain view: {sight}"; news ])
                      $"{own} {news}"
                      "and what becomes of a job (told-jobs.md)"
          }

          test "what the storyteller is told not to write is no news" {
              let nothing = OnlyAsks.nothingYet world [] |> Option.get
              leaves nothing
              leaves "Nothing is bought yet."
              leaves HandIn.told

              let told: JobStory.Told =
                  { Job = HookKey "nets"
                    Goal = "the nets are mended"
                    Asker = "Old Tam"
                    HasBeen = true
                    HasGone = true
                    IsAskerHere = true
                    IsDoubted = false
                    Happened = []
                    IsThere = false }

              says (JobStory.missing true told) "Old Tam does not take the job for done yet."
              says (JobStory.missing false told) "The job is not done yet."
          }

          test "a correction is short, and speaks of no player and no page" {
              says "But nobody gets a night's sleep: it is too soon after the last one." "Nobody gets a night's sleep."

              says
                  "They have not set out for The Mill yet: it is two days on foot."
                  "They have not set out for The Mill yet."

              Expect.equal
                  (BookCaption.ofSummary PotionKept.told)
                  "No potion is used, and nobody is healed."
                  "a page that is all code's"

              Expect.equal
                  (BookCaption.ofSummary PaidAgain.told)
                  "The heroes speak of their reward, which was paid before."
                  "the same"

              says "But nobody hands over any coin: the reward was paid before." "The reward was paid before."

              says
                  "Mira has only 3 gold, too little to pay 5 gold. No deal is made: no thing and no gold changes hands."
                  "Mira has only 3 gold, too little to pay 5 gold. No deal is made."

              says "Old Tam does not buy it: nothing is handed over, and no gold is paid." "Old Tam does not buy it."
              says "The sale brings 4 gold in all, and no more." "The sale brings 4 gold in all."
              says "In all, Mira pays 25 gold, and no other sum." "In all, Mira pays 25 gold."

              says
                  "The party tries to get on from The Mill, and cannot. A gate bars the bridge. All of them are still at The Mill when the page ends."
                  "The party tries to get on from The Mill, and cannot. A gate bars the bridge."

              says
                  "The party is promised 10 gold in coin, still to be paid, and no larger sum."
                  "The party is promised 10 gold in coin, still to be paid."

              says "Old Tam pays nothing on this page." "Old Tam pays nothing."
          } ]
