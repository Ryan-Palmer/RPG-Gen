module RPGGen.Eval.Tests.Main

open Expecto

[<EntryPoint>]
let main argv =
    let code = runTestsInAssemblyWithCLIArgs [] argv
    Capture.cleanUp ()
    code
