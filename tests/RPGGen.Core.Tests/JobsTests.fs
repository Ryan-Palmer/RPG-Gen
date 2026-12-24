/// Side jobs in Core (#272, docs/design/jobs.md), on the fixture story (Mira and Bram at Cliff Foot, Old Tam with them).
module RPGGen.Core.Tests.JobsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"

let private rollFor (seed: uint64) tasks = Jobs.rollAll (Rng.seeded seed) Jobs.rows [ "Old Tam" ] [ tam ] tasks

let private words (roll: JobRoll) : JobDraft.Job =
    { Kind = roll.Places.Head.Name
      PlaceName = "Gull Light"
      PlaceLook = "A white tower over a causeway."
      PersonName = "Joss Fenner"
      PersonLook = "The lamp keeper, with a rag in one hand."
      PersonWants = "To leave the light."
      Object =
        if Jobs.about roll.Task = Jobs.OnlyThem then
            None
        else
            Some
                { Name = "Honey Cake"
                  Look = "Tied with a baker's knot." }
      Beast = if roll.Task = JobTask.Hunt then Some "wolf" else None
      Why = "They have not spoken for years."
      Hidden = Some "Joss has packed a bag."
      Goal = "Go to Gull Light and see Joss Fenner."
      Title = "A Cake for the Keeper" }

let private made (roll: JobRoll) =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyOps context world (Jobs.parts world roll (words roll))

[<Tests>]
let tests =
    testList
        "Side jobs (#272)"
        [ test "every task has rows, and a roll keeps to its own" {
              for seed in 1UL .. 40UL do
                  let rolls = rollFor seed Jobs.tasks
                  Expect.equal (rolls |> List.map _.Task) Jobs.tasks "the tasks asked for, in order"

                  for roll in rolls do
                      let own = Jobs.rows.Wants |> List.filter (fst >> (=) roll.Task) |> List.collect snd
                      Expect.contains own roll.Want "a want of the task"
                      Expect.equal roll.Places.Length Jobs.placesOffered "places to choose from"
                      Expect.equal (List.distinct roll.Places).Length Jobs.placesOffered "all different"
                      Expect.equal roll.Thing.IsSome (roll.Want.Text.Contains "{thing}") "a thing for its slot"

                      match roll.Twist with
                      | Some twist -> Expect.contains (Jobs.twists roll.Task) twist "a twist that suits the task"
                      | None -> ()
          }

          test "no want comes twice in a town" {
              for seed in 1UL .. 40UL do
                  let wants =
                      rollFor seed [ JobTask.Guard; JobTask.Guard; JobTask.Guard ]
                      |> List.collect (fun roll -> [ roll.Want.Text; roll.Theirs ])

                  Expect.equal (List.distinct wants).Length wants.Length "all different"
          }

          test "no two people of a town can be given one name" {
              for seed in 1UL .. 40UL do
                  let rolls = rollFor seed [ JobTask.MakePeace; JobTask.Bring; JobTask.FindOut ]
                  let names = rolls |> List.collect (fun roll -> roll.Names @ roll.OtherNames)
                  Expect.equal names.Length (5 * Jobs.namesOffered) "a second person only where the job has one"
                  Expect.equal (List.distinct names).Length names.Length "all different"
          }

          test "about half the jobs have a twist, and things to find out come from all three tables" {
              let rolls = rollFor 1UL (List.replicate 40 JobTask.Hunt |> List.truncate 8)
              Expect.equal rolls.Length 8 "as many beasts as the table has"

              let found = [ for seed in 1UL .. 200UL -> (rollFor seed [ JobTask.FindOut ]).Head ]

              Expect.isTrue
                  (let twists = found |> List.filter _.Twist.IsSome |> List.length
                   twists > 70 && twists < 130)
                  "about half"

              let starting (words: string) =
                  found |> List.filter (fun roll -> roll.Want.Text.StartsWith words) |> List.length

              Expect.isGreaterThan (starting "to know what there is in what people say") 30 "rumours"
              Expect.isGreaterThan (starting "to know who is behind this") 30 "troubles"

              Expect.isGreaterThan
                  (found |> List.filter _.Want.Answer.IsNone |> List.length)
                  30
                  "people's own questions"
          }

          test "Core takes every part of every task, at the job's place" {
              for task in Jobs.tasks do
                  let roll = (rollFor 3UL [ task ]).Head

                  match made roll with
                  | made, _, [] ->
                      let place = LocationId "gull-light"
                      Expect.isTrue (made.Locations.ContainsKey place) $"{task}: the place"
                      Expect.equal made.Characters[CharacterId "joss-fenner"].Location place $"{task}: the person"
                      Expect.equal made.PartyLocation world.PartyLocation $"{task}: nobody has gone yet"
                  | _, _, rejected -> failtestf "%A: %A" task rejected
          }

          test "a thing to deliver is with the party, and a kept one with whoever keeps it" {
              let holder task twist =
                  let roll =
                      { (rollFor 3UL [ task ]).Head with
                          Twist = twist }

                  let made, _, _ = made roll
                  made.Items[ItemId "honey-cake"].Holder

              Expect.equal (holder JobTask.Deliver None) (HeldBy world.Party.Head) "deliver"

              Expect.equal (holder JobTask.Fetch (Some JobTwist.GoodReason)) (HeldBy(CharacterId "joss-fenner")) "kept"

              Expect.equal (holder JobTask.Fetch None) (InLocation(LocationId "gull-light")) "lying there"
          }

          test "the words are checked" {
              let roll =
                  { (rollFor 3UL [ JobTask.Deliver ]).Head with
                      Twist = Some JobTwist.LeftOut }

              let problems job = Jobs.problems [ "Old Tam" ] roll job
              let good = words roll
              Expect.isEmpty (problems good) "good words"
              Expect.hasLength (problems { good with Hidden = Some " " }) 1 "a twist with no words"
              Expect.hasLength (problems { good with PersonName = "Old Tam" }) 1 "a name in the story already"

              Expect.hasLength
                  (problems
                      { good with
                          Object = Some { Name = "Joss Fenner"; Look = "Tall." } })
                  1
                  "one name for two"

              Expect.hasLength
                  (problems
                      { good with
                          Object = Some { Name = ""; Look = "Tall." } })
                  1
                  "no name for the thing"

              Expect.hasLength (problems { good with Kind = "a palace" }) 1 "a kind that was not rolled"

              Expect.isEmpty (Jobs.problems [] { roll with Twist = None } { good with Hidden = None }) "nothing hidden"
          } ]
