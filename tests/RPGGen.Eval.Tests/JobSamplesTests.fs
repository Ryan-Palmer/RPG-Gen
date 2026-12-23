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
    let alone = Jobs.about roll.Task = Jobs.OnlyThem

    { Kind = roll.Places.Head.Name
      PlaceName = "Gull Light"
      PlaceLook = "A white tower over a causeway."
      PersonName = "Joss Fenner"
      PersonLook = "The lamp keeper, with a rag in one hand."
      PersonWants = "To leave the light."
      ObjectName = if alone then "" else "Old Button"
      ObjectLook = if alone then "" else "Large and brown."
      Beast = if roll.Task = JobTask.Hunt then "wolf" else Srd.noKey
      Why = "They have not spoken for years."
      Hidden = "Joss has packed a bag."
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

          test "the played jobs cover what the seed was picked for" {
              let played = set.towns |> List.map (town >> snd >> List.head)
              let twists = played |> List.choose _.Twist
              Expect.isTrue (twists.Length = 5 || twists.Length = 6) "five or six twists"
              Expect.isGreaterThanOrEqual (List.distinct twists).Length 5 "five kinds"
              Expect.isTrue (played |> List.exists _.How.IsUnseen) "one to do unseen"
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
