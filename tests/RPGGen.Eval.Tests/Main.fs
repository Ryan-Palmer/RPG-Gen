module RPGGen.Eval.Tests.Main

open Expecto

[<EntryPoint>]
let main argv =
    RPGGen.Core.Cues.keepPatterns ()
    let code = runTestsInAssemblyWithCLIArgs [] argv
    Capture.cleanUp ()
    code
