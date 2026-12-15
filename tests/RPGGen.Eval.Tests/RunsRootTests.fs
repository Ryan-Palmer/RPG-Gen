/// Eval runs live in the main checkout (#202), so removing a session's worktree keeps them.
module RPGGen.Eval.Tests.RunsRootTests

open System.IO
open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "RunsRoot"
        [ test "a worktree's .git file names the main checkout" {
              let main = RunsRoot.mainCheckout "gitdir: I:/Repos/RPGGen/.git/worktrees/dm-notebook-d17bfc\n"

              Expect.equal
                  (main |> Option.map Path.GetFullPath)
                  (Some(Path.GetFullPath "I:/Repos/RPGGen"))
                  "the folder above .git"
          }

          test "a .git file that is not a worktree's names nothing" {
              Expect.isNone (RunsRoot.mainCheckout "gitdir: I:/Repos/Other/.git/modules/voice\n") "a submodule"
              Expect.isNone (RunsRoot.mainCheckout "not a git file") "no gitdir line"
          }

          test "a run found only in the local folder is read from there" {
              let repo = Path.Combine(Path.GetTempPath(), $"runsroot-{System.Guid.NewGuid():N}")
              let local = Path.Combine(repo, "evals", "runs", "old-run")
              Directory.CreateDirectory local |> ignore

              try
                  Expect.equal (RunsRoot.find repo "old-run") local "a run made before #202"
              finally
                  Directory.Delete(repo, true)
          } ]
