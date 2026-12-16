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

/// A new empty folder under the temp folder.
let tempFolder (prefix: string) =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-{prefix}-{Guid.NewGuid():N}")
    Directory.CreateDirectory folder |> ignore
    folder
