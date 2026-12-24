/// Side jobs in Core (#272, docs/design/jobs-place.md), on the fixture story (Mira and Bram at Cliff Foot).
module RPGGen.Core.Tests.JobsTests

open System.Text.RegularExpressions
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tests.Fixture

let private troubles = Troubles.troubles
let private everywhere = Places.places |> List.collect _.Settings |> Set.ofList

let private rollOf (trouble: Rows.Trouble) =
    Places.places
    |> List.filter (fun place -> place.Name = trouble.Place)
    |> Jobs.roll (Rng.seeded 3UL) troubles [ "Old Tam" ] 1
    |> List.exactlyOne

let private made (roll: JobRoll) =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyOps context world (Jobs.parts world roll (Jobs.plain roll))

let private wordCount (text: string) = Regex.Matches(text, @"[\w'-]+").Count

[<Tests>]
let tests =
    testList
        "Side jobs (#272)"
        [ test "every trouble is one of a place that needs nothing, and no place has two" {
              for trouble in troubles do
                  let places = Places.places |> List.filter (fun place -> place.Name = trouble.Place)
                  Expect.hasLength places 1 trouble.Place
                  Expect.isEmpty places.Head.Needs trouble.Place

              Expect.equal (troubles |> List.distinctBy _.Place).Length troubles.Length "one a place"
              Expect.equal (troubles |> List.distinctBy _.Title).Length troubles.Length "one title each"
          }

          test "every trouble keeps to the brief: lengths, slots, no dash, an end that has its thing" {
              for trouble in troubles do
                  let short = [ trouble.Title; trouble.First.Wants; trouble.Second.Wants; trouble.Shown ]
                  let all = trouble.Why :: trouble.Goal :: trouble.Really :: short

                  for text in short do
                      Expect.isLessThanOrEqual (wordCount text) 30 text

                  for text in [ trouble.Why; trouble.Goal ] do
                      Expect.isLessThanOrEqual (wordCount text) 45 text

                  Expect.isLessThanOrEqual (wordCount trouble.Really) 60 trouble.Really
                  Expect.stringContains trouble.Goal "{place}" trouble.Place

                  for text in all do
                      Expect.isFalse (Regex.IsMatch(text, "[—–;]")) text

                      for slot in Regex.Matches(text, @"\{[^}]*\}?") do
                          Expect.contains [ "{asker}"; "{first}"; "{second}"; "{place}" ] slot.Value text

                  if trouble.End = Rows.TroubleEnd.Thing then
                      Expect.isSome trouble.Thing trouble.Place
          }

          test "at most one trouble in three ends with an answer" {
              let answers = troubles |> List.filter (fun trouble -> trouble.End = Rows.TroubleEnd.Answer)
              Expect.isLessThanOrEqual (3 * answers.Length) troubles.Length "answers"
          }

          test "the row's own words pass the check, and Core takes every part" {
              for trouble in troubles do
                  let roll = rollOf trouble
                  let words = Jobs.plain roll
                  Expect.isEmpty (Jobs.problems [ "Old Tam" ] words) trouble.Place

                  match made roll with
                  | made, _, [] ->
                      let at name = (made.Characters.Values |> Seq.find (fun who -> who.Name = name)).Location
                      Expect.equal (at roll.Asker) world.PartyLocation "the one who asks is in the town"
                      Expect.equal made.Locations[at roll.First].Name words.PlaceName "the first person's place"
                      Expect.equal (at roll.Second) (at roll.First) "both are there"
                      Expect.equal made.PartyLocation world.PartyLocation "nobody has gone yet"

                      match trouble.Thing with
                      | None -> ()
                      | Some(thing, holder) ->
                          let item = made.Items.Values |> Seq.find (fun item -> item.Name = thing)

                          match holder, item.Holder with
                          | Rows.ThingAt.Party, HeldBy who -> Expect.equal who world.Party.Head "carried"
                          | Rows.ThingAt.First, HeldBy who ->
                              Expect.equal made.Characters[who].Name roll.First "the first person has it"
                          | Rows.ThingAt.Place, InLocation place -> Expect.equal place (at roll.First) "lying there"
                          | other -> failtestf "%s: %A" trouble.Place other
                  | _, _, rejected -> failtestf "%s: %A" trouble.Place rejected
          }

          test "the offer has no slot left, and what is hidden is only in what the people there know" {
              for trouble in troubles do
                  let roll = rollOf trouble
                  let words = Jobs.plain roll
                  let known = Jobs.known roll words
                  Expect.equal (known |> List.map fst) [ roll.First; roll.Second ] "both know"

                  for text in [ words.Title; words.Why; words.Goal ] @ List.map snd known do
                      Expect.isFalse (text.Contains '{') text

                  let hidden = Jobs.filled roll words.PlaceName trouble.Really
                  Expect.isTrue (known |> List.forall (fun (_, line) -> line.Contains hidden)) "what is so"
                  Expect.isFalse ((words.Title + words.Why + words.Goal).Contains hidden) "not in the offer"
          }

          test "a town gets different places that suit its land, and all its people have names of their own" {
              for seed in 1UL .. 40UL do
                  let rng = Rng.seeded seed
                  let places = Jobs.places rng (Set.singleton Rows.Setting.Coast) Places.places

                  for place in places do
                      Expect.isTrue
                          (place.Settings.IsEmpty || List.contains Rows.Setting.Coast place.Settings)
                          place.Name

                      Expect.isEmpty place.Needs place.Name

                  let jobs = Jobs.places rng everywhere Places.places |> Jobs.roll rng troubles [] 3
                  let names = jobs |> List.collect (fun job -> [ job.Asker; job.First; job.Second ])
                  Expect.hasLength jobs 3 "three jobs"
                  Expect.hasLength (List.distinct names) 9 "nine names"
                  Expect.hasLength (jobs |> List.distinctBy _.Place.Name) 3 "three places"
          }

          test "the words are checked" {
              let good = Jobs.plain (rollOf troubles.Head)
              let problems words = Jobs.problems [ "Gull Light" ] words
              Expect.isEmpty (problems good) "good words"
              Expect.hasLength (problems { good with Why = " " }) 1 "a blank reason"

              Expect.hasLength
                  (problems
                      { good with
                          PlaceName = "Gull Light"
                          Goal = "Go to Gull Light." })
                  1
                  "a name in the story already"

              Expect.hasLength (problems { good with Goal = "Go there." }) 1 "a goal without its place"
          } ]
