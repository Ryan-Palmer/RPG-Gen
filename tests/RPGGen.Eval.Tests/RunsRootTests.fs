/// Eval runs live in the main checkout (#202), so removing a session's worktree keeps them.
module RPGGen.Eval.Tests.RunsRootTests

open System.IO
open Expecto
open RPGGen.Eval

/// A temp main checkout and a worktree whose `.git` file points into it; both are removed after `work`.
let private inWorktree (work: string -> string -> unit) =
    let top = Path.Combine(Path.GetTempPath(), $"runsroot-{System.Guid.NewGuid():N}")
    let main = Path.Combine(top, "main")
    let worktree = Path.Combine(top, "worktree")
    Directory.CreateDirectory(Path.Combine(main, ".git", "worktrees", "worktree")) |> ignore
    Directory.CreateDirectory worktree |> ignore
    File.WriteAllText(Path.Combine(worktree, ".git"), $"gitdir: {main}/.git/worktrees/worktree\n")

    try
        work main worktree
    finally
        Directory.Delete(top, true)

[<Tests>]
let tests =
    testList
        "RunsRoot"
        [ test "a worktree's .git file names the main checkout" {
              let main =
                  RPGGen.Engine.RepoRoot.mainCheckout "gitdir: I:/Repos/RPGGen/.git/worktrees/dm-notebook-d17bfc\n"

              Expect.equal
                  (main |> Option.map Path.GetFullPath)
                  (Some(Path.GetFullPath "I:/Repos/RPGGen"))
                  "the folder above .git"
          }

          test "a .git file that is not a worktree's names nothing" {
              Expect.isNone
                  (RPGGen.Engine.RepoRoot.mainCheckout "gitdir: I:/Repos/Other/.git/modules/voice\n")
                  "a submodule"

              Expect.isNone (RPGGen.Engine.RepoRoot.mainCheckout "not a git file") "no gitdir line"
          }

          test "a worktree's run found only in its local folder is read from there" {
              inWorktree (fun _ worktree ->
                  let local = Path.Combine(worktree, "evals", "runs", "20261210-120000-old-run")
                  Directory.CreateDirectory local |> ignore
                  Expect.notEqual (RunsRoot.folder worktree) (Path.Combine(worktree, "evals", "runs")) "shared folder"
                  Expect.equal (RunsRoot.find worktree "20261210-120000-old-run") local "a run made before #202"
                  Expect.equal (RunsRoot.resolve worktree "20261210-120000-old-run") local "latency resolves the same")
          }

          test "a worktree's run in the shared folder wins over a local one of the same name" {
              inWorktree (fun main worktree ->
                  let shared = Path.Combine(main, "evals", "runs", "20261215-120000-new")
                  Directory.CreateDirectory shared |> ignore
                  Directory.CreateDirectory(Path.Combine(worktree, "evals", "runs", "20261215-120000-new")) |> ignore
                  Expect.equal (RunsRoot.find worktree "20261215-120000-new") shared "the main checkout's run")
          }

          test "compare finds a run by its suffix in the local folder when the shared one has none (#202)" {
              inWorktree (fun main worktree ->
                  Directory.CreateDirectory(Path.Combine(main, "evals", "runs", "20261215-120000-other")) |> ignore
                  let local = Path.Combine(worktree, "evals", "runs", "20261210-120000-ownerq")
                  Directory.CreateDirectory local |> ignore
                  let searched = RunsRoot.searched worktree
                  Expect.equal (Compare.resolve searched "ownerq") local "by suffix"
                  Expect.equal (Compare.resolve searched "20261210-120000-ownerq") local "by name")
          }

          test "compare skips a shared folder that does not exist yet" {
              inWorktree (fun _ worktree ->
                  let local = Path.Combine(worktree, "evals", "runs", "20261210-120000-ownerq")
                  Directory.CreateDirectory local |> ignore
                  Expect.equal (Compare.resolve (RunsRoot.searched worktree) "ownerq") local "no shared folder")
          } ]
