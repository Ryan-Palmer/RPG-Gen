/// The sample jobs' sets (#272, docs/design/jobs-place.md section 6), with the rows' own words. No model.
module RPGGen.Eval.Tests.JobSamplesTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Eval

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let private sets =
    [ for name in [ "places-tune"; "places-blind" ] do
          if File.Exists(file name) then
              let set = JobSamples.load (file name)
              set, JobSamples.rolls set (SideQuestSet.load (file set.Situations)) ]

let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
let private places towns = towns |> List.collect (fun (_, _, jobs: JobRoll list) -> jobs |> List.map _.Place)

[<Tests>]
let tests =
    testList
        "Sample jobs (#272)"
        [ test "no place and no town is in both sets, or twice in one" {
              let used = sets |> List.collect (snd >> places) |> List.map _.Name
              Expect.equal (List.distinct used).Length used.Length "places"

              let towns = sets |> List.collect (snd >> List.map (fun (town, _, _) -> town.Place.Name))
              Expect.equal (List.distinct towns).Length towns.Length "towns"
          }

          test "every town has its jobs, at places that suit its land" {
              for set, towns in sets do
                  for town, (_, _, jobs) in List.zip set.Towns towns do
                      Expect.hasLength jobs set.Jobs town.Situation

                      for job in jobs do
                          Expect.isTrue (Rows.suits job.Place.Settings (Set.ofList town.Settings)) job.Place.Name
          }

          test "every job opens: its people and place are in the world, and the note knows what is so" {
              for _, towns in sets do
                  for situation, _, jobs in towns do
                      for roll in jobs do
                          let words = Jobs.plain roll
                          let page = JobSamples.opening template situation roll words
                          let world = Evolve.ofPages [ page ]
                          let hidden = Jobs.filled roll words.PlaceName roll.Trouble.Really
                          Expect.hasLength (Map.toList world.Notebook.Agendas) 2 "two people there"

                          for KeyValue(who, line) in world.Notebook.Agendas do
                              Expect.stringContains line hidden "what is so"

                              Expect.notEqual
                                  world.Characters[who].Location
                                  world.PartyLocation
                                  "known only at the place"

                          Expect.equal world.Quests.Count 1 "the job is taken"
                          Expect.isFalse (page.Narration.Contains hidden) "not on the page"
          } ]
