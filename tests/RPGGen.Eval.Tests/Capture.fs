/// Test-only: run a command that prints and keep what it wrote. Console is global, so tests that use this go in a
/// `testSequenced` list, and the lock keeps two of them apart.
module RPGGen.Eval.Tests.Capture

open System
open System.IO

let private gate = obj ()

/// The command's result, its standard output and its standard error.
let output (command: unit -> 'result) =
    lock gate (fun () ->
        let out, error = Console.Out, Console.Error
        use outWriter = new StringWriter()
        use errorWriter = new StringWriter()
        Console.SetOut outWriter
        Console.SetError errorWriter

        try
            let result = command ()
            result, outWriter.ToString(), errorWriter.ToString()
        finally
            Console.SetOut out
            Console.SetError error)

/// This test run's temp folders, all under one root that `cleanUp` deletes when the run ends.
let private root = Path.Combine(Path.GetTempPath(), $"rpggen-eval-tests-{Guid.NewGuid():N}")

/// A new empty folder under this run's temp root.
let tempFolder (prefix: string) =
    let folder = Path.Combine(root, $"{prefix}-{Guid.NewGuid():N}")
    Directory.CreateDirectory folder |> ignore
    folder

/// Delete this run's temp root (Main calls it after the tests).
let cleanUp () =
    if Directory.Exists root then
        try
            Directory.Delete(root, true)
        with
        | :? IOException
        | :? UnauthorizedAccessException -> ()
