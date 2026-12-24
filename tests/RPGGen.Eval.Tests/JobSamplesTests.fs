/// The sample jobs' sets (#272, docs/design/jobs-place.md section 6). No model.
module RPGGen.Eval.Tests.JobSamplesTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Eval

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let private sets =
    [ for name in [ "places-tune"; "places-blind"; "places-blind2" ] do
          if File.Exists(file name) then
              let set = JobSamples.load (file name)
              set, JobSamples.rolls set (SideQuestSet.load (file set.Situations)) ]

let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

[<Tests>]
let tests =
    testList
        "Sample jobs (#272)"
        [ test "no place and no town is in both sets, or twice in one" {
              let used = sets |> List.collect (fun (set, _) -> set.Towns |> List.collect _.Places)
              Expect.equal (List.distinct used).Length used.Length "places"

              let towns = sets |> List.collect (snd >> List.map (fun (town, _) -> town.Place.Name))
              Expect.equal (List.distinct towns).Length towns.Length "towns"
          }

          // The sets are spent. Rows that no longer suit their towns, or are too near another one there, are not dealt.
          test "every town gets at most its jobs, at places that suit its land" {
              for set, towns in sets do
                  for town, (_, jobs) in List.zip set.Towns towns do
                      Expect.isLessThanOrEqual jobs.Length set.Jobs town.Situation

                      for job in jobs do
                          Expect.isTrue (Rows.suits job.Place.Settings (Set.ofList town.Settings)) job.Place.Name
          }

          test "every job opens: its people and place are in the world, and the note knows what is so" {
              for _, towns in sets do
                  for situation, jobs in towns do
                      for roll in jobs do
                          let page = JobSamples.opening template situation roll
                          let world = Evolve.ofPages [ page ]
                          let hidden = Jobs.filled roll roll.Trouble.Really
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
