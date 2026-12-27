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
    let rng = Rng.seeded 3UL

    Places.places
    |> List.filter (fun place -> place.Name = trouble.Place)
    |> Jobs.places rng everywhere troubles
    |> Jobs.roll rng [ "Old Tam" ] 1
    |> List.exactlyOne

let private context: Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let private made (roll: JobRoll) = Decide.applyOps context world (Jobs.parts world roll)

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
                  let all = trouble.Why :: trouble.Goal :: trouble.Done :: trouble.Really :: short

                  for text in short do
                      Expect.isLessThanOrEqual (wordCount text) 30 text

                  Expect.isLessThanOrEqual (wordCount trouble.Done) 25 trouble.Done

                  Expect.isTrue
                      (Regex.IsMatch(trouble.Done, @"^[a-z{].*[^.]$"))
                      $"reads on after 'that': {trouble.Done}"
                  // What others do afterwards is no part of it.
                  Expect.isFalse (Regex.IsMatch(trouble.Done, @"\b(so that|will read|can (?!not))\b")) trouble.Done

                  for text in [ trouble.Why; trouble.Goal ] do
                      Expect.isLessThanOrEqual (wordCount text) 45 text

                  Expect.isLessThanOrEqual (wordCount trouble.Title) 5 trouble.Title
                  Expect.isLessThanOrEqual (wordCount trouble.Really) 60 trouble.Really
                  Expect.stringContains trouble.Goal "{place}" trouble.Place

                  for text in all do
                      Expect.isFalse (Regex.IsMatch(text, "[—–;]")) text
                      Expect.isFalse (Regex.IsMatch(text, @"(^|[.:?!] )\{place\}")) "a place's name has a small letter"

                      for slot in Regex.Matches(text, @"\{[^}]*\}?") do
                          Expect.contains [ "{asker}"; "{first}"; "{second}"; "{place}" ] slot.Value text

                  if trouble.End.IsThing || trouble.End.IsBrought then
                      Expect.isSome trouble.Thing trouble.Place

                  // Such a job ends only in front of the asker (#334), so its row must say that something is brought to them.
                  let isBrought = trouble.End.IsBrought || trouble.End.IsBroughtSo
                  let says = trouble.Done.Contains "brought" && not (trouble.Done.Contains "to {second}")
                  Expect.equal isBrought says trouble.Place
          }

          test "at most one trouble in three ends with an answer" {
              let answers = troubles |> List.filter (fun trouble -> trouble.End = Rows.TroubleEnd.Answer)
              Expect.isLessThanOrEqual (3 * answers.Length) troubles.Length "answers"
          }

          test "Core takes every part of every trouble" {
              for trouble in troubles do
                  let roll = rollOf trouble

                  match made roll with
                  | made, _, [] ->
                      let at name = (made.Characters.Values |> Seq.find (fun who -> who.Name = name)).Location
                      Expect.equal (at roll.Asker) world.PartyLocation "the one who asks is in the town"
                      Expect.equal made.Locations[at roll.First].Name (Jobs.placeName roll) "the first person's place"
                      Expect.equal (at roll.Second) (at roll.First) "both are there"
                      Expect.equal made.PartyLocation world.PartyLocation "nobody has gone yet"

                      match trouble.Thing with
                      | None -> ()
                      | Some(thing, holder) ->
                          let item = made.Items.Values |> Seq.find (fun item -> item.Name = thing)

                          match holder, item.Holder with
                          | Rows.ThingAt.Party, HeldBy who ->
                              Expect.equal
                                  made.Characters[who].Name
                                  roll.Asker
                                  "the asker's, until the party takes the job"
                          | Rows.ThingAt.First, HeldBy who ->
                              Expect.equal made.Characters[who].Name roll.First "the first person has it"
                          | Rows.ThingAt.Place, InLocation place -> Expect.equal place (at roll.First) "lying there"
                          | other -> failtestf "%s: %A" trouble.Place other
                  | _, _, rejected -> failtestf "%s: %A" trouble.Place rejected
          }

          test "the hook has no slot left, names its people by id, and hides what is so" {
              for trouble in troubles do
                  let roll = rollOf trouble

                  let made =
                      match Decide.applyOps context world (Jobs.parts world roll) with
                      | made, _, [] -> made
                      | _, _, rejected -> failtestf "%s: %A" trouble.Place rejected

                  let hook = Jobs.hook made (HookKey "h1") roll
                  let place = hook.Place.Value
                  let named (who, _) = made.Characters[who].Name
                  Expect.equal (place.Wants |> List.map named) [ roll.First; roll.Second ] "the two there"
                  Expect.equal made.Locations[place.At].Name (Jobs.placeName roll) "the place"

                  Expect.equal
                      hook.Holder
                      (ContactPerson (made.Characters.Values |> Seq.find (fun who -> who.Name = roll.Asker)).Id)
                      "the asker"

                  for text in
                      [ hook.Title; hook.Goal; place.Why; place.Done; place.Really; place.Shown ]
                      @ List.map snd place.Wants do
                      Expect.isFalse (text.Contains '{') text

                  Expect.isFalse ([ hook.Title; hook.Goal; place.Why ] |> List.exists _.Contains(place.Really)) "hidden"
                  Expect.contains (place.Wants |> List.map fst) place.Against "one of the two is against the goal"

                  let isThere =
                      match trouble.Thing with
                      | Some(_, (Rows.ThingAt.Place | Rows.ThingAt.First)) -> true
                      | _ -> false

                  Expect.equal place.Thing.IsSome isThere "the thing they have to get there"
          }

          test "a town gets different places that suit its land, and all its people have names of their own" {
              for seed in 1UL .. 40UL do
                  let rng = Rng.seeded seed
                  let places = Jobs.places rng (Set.singleton Rows.Setting.Coast) troubles Places.places

                  for place, trouble in places do
                      Expect.isTrue (Rows.suits trouble.Settings (Set.singleton Rows.Setting.Coast)) trouble.Title

                      Expect.isTrue
                          (place.Settings.IsEmpty || List.contains Rows.Setting.Coast place.Settings)
                          place.Name

                      Expect.isEmpty place.Needs place.Name

                  let jobs = Jobs.places rng everywhere troubles Places.places |> Jobs.roll rng [] 3
                  let names = jobs |> List.collect (fun job -> [ job.Asker; job.First; job.Second ])
                  Expect.hasLength jobs 3 "three jobs"
                  Expect.hasLength (List.distinct names) 9 "nine names"

                  for three in List.chunkBySize 3 names do
                      Expect.hasLength (three |> List.distinctBy Seq.head) 3 "no two alike in one job"

                  Expect.hasLength (jobs |> List.distinctBy _.Place.Name) 3 "three places"
          }

          test "a place whose name is in the story already is not used again" {
              let rng = Rng.seeded 3UL
              let places = Jobs.places rng everywhere [ troubles.Head ] Places.places
              Expect.hasLength places 1 "the one place"
              Expect.isEmpty (Jobs.roll rng [ "The " + troubles.Head.Place ] 1 places) "not twice in one story"
          }

          test "two jobs that are nearly the same are never in one story" {
              for one, other in Troubles.near do
                  let pair = troubles |> List.filter (fun trouble -> trouble.Place = one || trouble.Place = other)
                  Expect.hasLength pair 2 $"{one} and {other} have a trouble each"

                  for seed in 1UL .. 5UL do
                      let rng = Rng.seeded seed
                      let places = Jobs.places rng everywhere pair Places.places
                      let first = Jobs.roll rng [] 2 places |> List.exactlyOne
                      Expect.isEmpty (Jobs.roll rng [ Jobs.placeName first ] 2 places) $"{one}: nor from the next town"
          }

          test "a trouble is offered only where its place is, and a town of any land has six jobs" {
              for trouble in troubles do
                  let place = Places.places |> List.find (fun place -> place.Name = trouble.Place)

                  if not place.Settings.IsEmpty then
                      Expect.isTrue
                          (trouble.Settings |> List.forall (fun land -> List.contains land place.Settings))
                          place.Name

              for land in everywhere do
                  let rng = Rng.seeded 3UL
                  let jobs = Jobs.places rng (Set.singleton land) troubles Places.places |> Jobs.roll rng [] 6
                  Expect.hasLength jobs 6 $"{land}"
          } ]
