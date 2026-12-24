/// The sample jobs' set (#272, docs/design/jobs.md section 8), with words written by hand. No model.
module RPGGen.Eval.Tests.JobSamplesTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let private set = JobSamples.load (file "samples")
let private situations = SideQuestSet.load (file "situations")
let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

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
                { Name = "Old Button"
                  Look = "Large and brown." }
      Beast = if roll.Task = JobTask.Hunt then Some "wolf" else None
      Why = "They have not spoken for years."
      Hidden = Some "Joss has packed a bag."
      Goal = "Go to Gull Light and see Joss Fenner."
      Title = "The Keeper's Lamp" }

let private town (town: JobSamples.Town) =
    let situation = situations |> List.find (fun known -> known.Key = town.Situation)
    let world = Evolve.fold Evolve.empty (SideQuestSet.opening situation)
    situation, JobSamples.rolls set.seed world town

[<Tests>]
let tests =
    testList
        "Sample jobs (#272)"
        [ test "ten towns with two jobs each, and every task is played or worded" {
              Expect.equal (set.towns |> List.map _.Situation) (situations |> List.map _.Key) "each town once"
              Expect.isTrue (set.towns |> List.forall (fun town -> town.Tasks.Length = 2)) "two each"

              Expect.equal (set.towns |> List.collect _.Tasks |> Set.ofList) (Set.ofList Jobs.tasks) "every task"
          }

          test "every job opens: its people and place are in the world, and the note knows what they want" {
              for each in set.towns do
                  let situation, rolls = town each

                  for roll in rolls do
                      let page = JobSamples.opening template situation roll (words roll)
                      let world = Evolve.ofPages [ page ]
                      let joss = CharacterId "joss-fenner"
                      Expect.equal world.Characters[joss].Location (LocationId "gull-light") "the person's place"
                      Expect.stringContains world.Notebook.Agendas[joss] "packed a bag" "what is hidden"
                      Expect.equal world.Quests.Count 1 "the job is taken"

                      let sheet = JobSamples.storySheet situation roll (words roll) [ page ]
                      Expect.stringContains sheet "Gull Light" "the reader's sheet"
          } ]
