/// The words of a side job (#272): the model is told nothing that is hidden, and one refused job costs only itself. No model.
module RPGGen.Engine.Tests.JobStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private rolls = Jobs.roll (Rng.seeded 3UL) Troubles.troubles [] 100 Places.places

[<Tests>]
let tests =
    testList
        "The words of a side job (#272)"
        [ test "the request holds what the one who asks says, and nothing that is hidden" {
              for roll in rolls do
                  let request = JobPrompts.user world [] roll
                  let text = Jobs.filled roll ("the " + roll.Place.Name)
                  let trouble = roll.Trouble

                  for told in [ trouble.Why; trouble.Goal ] do
                      Expect.stringContains request (text told) "told"

                  for hidden in [ trouble.Really; trouble.Shown; trouble.First.Wants; trouble.Second.Wants ] do
                      Expect.isFalse (request.Contains(text hidden)) hidden
          }

          testTask "a job that is refused twice does not cost the next one" {
              let two = List.truncate 2 rolls

              let write: JobStep.JobWriter =
                  fun roll _ _ ->
                      let words = Jobs.plain roll
                      Task.FromResult(Ok(if roll = two.Head then { words with Why = "" } else words))

              let! made = JobStep.word write world [] two CancellationToken.None

              match made with
              | [ (_, Error(refused: string)); (_, Ok(kept: JobWords)) ] ->
                  Expect.stringContains refused "reason is empty" "why"
                  Expect.equal kept (Jobs.plain two[1]) "the second job"
              | other -> failtestf "%A" other
          } ]
