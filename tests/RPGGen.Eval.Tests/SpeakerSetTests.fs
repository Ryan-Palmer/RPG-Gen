/// The speaker set (#46): the frozen set's labels fit its quotes, and the scoring rules.
module RPGGen.Eval.Tests.SpeakerSetTests

open System
open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private load (set: string) = SpeakerSet.load (Path.Combine(Context.repoRoot, "evals", "speakers", $"{set}.jsonl"))

let private items = lazy (load "dev")

[<Tests>]
let tests =
    testList
        "speaker set"
        [ test "the frozen set loads, and every quote has a label that names someone there" {
              Expect.hasLength items.Value 89 "pages"
              Expect.isEmpty (items.Value |> List.collect SpeakerSet.problems) "problems"
              Expect.equal (items.Value |> List.sumBy _.Speakers.Length) 113 "quotes"
          }

          test "no word of a frozen page is lost when its quotes change voice" {
              let letters (text: string) = text |> String.filter Char.IsLetterOrDigit

              for item in items.Value @ load "talk" do
                  let voiced =
                      Speakers.quotes item.Narration |> List.indexed |> List.map (fun (index, quote) -> quote, index)

                  let read = Speech.lines voiced item.Narration |> List.map fst |> String.concat ""
                  Expect.equal (letters read) (letters item.Narration) item.Source
          }

          test "a label too many, or for a stranger, is a problem" {
              let item = items.Value.Head

              let more =
                  { item with
                      Speakers = "narrator" :: item.Speakers }

              let stranger =
                  { item with
                      Speakers = item.Speakers |> List.map (fun _ -> "nobody-here") }

              Expect.hasLength (SpeakerSet.problems more) 1 "one too many"
              Expect.isNonEmpty (SpeakerSet.problems stranger) "a stranger"
          }

          testTask "always the narrator: no wrong voice and none right, over the lines judged" {
              let unanswered _ _ _ _ = Task.FromResult(None, RPGGen.Engine.Shared.marker "speakercheck")
              let! outcomes = SpeakerSet.run unanswered items.Value 2

              for tally in SpeakerSet.tallies outcomes do
                  Expect.equal (tally.Judged, tally.Asked, tally.WrongVoice) (110, 47, 0) "judged, and asked about"
                  Expect.equal (tally.Theirs, tally.RightVoice) (30, 0) "a person's"

              Expect.hasLength (SpeakerSet.tallies outcomes) 2 "repeats"
          }

          test "a party member's line or a stranger's in a person's voice is wrong; either is never judged" {
              let outcome label given : SpeakerSet.Outcome =
                  { Repeat = 1
                    Source = "a"
                    Quote = "\"Go.\""
                    Label = label
                    Given = given
                    Odds = [] }

              let tally =
                  SpeakerSet.tallies
                      [ outcome "narrator" "tam"
                        outcome "guard" "tam"
                        outcome "tam" "tam"
                        outcome "tam" "narrator"
                        outcome "either" "tam" ]
                  |> List.exactlyOne

              Expect.equal (tally.WrongVoice, tally.Judged) (2, 4) "wrong"
              Expect.equal (tally.RightVoice, tally.Theirs) (1, 3) "right"
          } ]
